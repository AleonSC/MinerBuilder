using System;
using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Houses on stilts on both sides of a river, with a bridge across. The river runs along z.</summary>
    public sealed class BlossomVillage : Village
    {
        /// <summary>How far to each side the river has to be found.</summary>
        public const int River = 20;
        const int DeckHeight = 3;
        /// <summary>The widest a river may be.</summary>
        const int Widest = 22;

        sealed class House
        {
            public Plot Plot;
            public int HalfX, HalfZ, Storeys;
        }

        readonly List<House> houses = new List<House>();
        int water, west, east;

        public BlossomVillage(int seed) : base(seed) { }

        protected override (ushort, ushort, ushort) Paving => (Blocks.Cobblestone, Blocks.PetalGrass, Blocks.Cobblestone);
        protected override ushort Wares => Blocks.BlossomLeaves;

        /// <summary>Hills get cut away, but nothing is filled up, so the river and its banks stay as they are.</summary>
        protected override int LevelFor(Land land, int level) => Math.Min(Math.Min(level, Center.y), land.Ground);

        /// <summary>
        /// Follows a river from the middle to one side and finds the first dry columns on both of its sides. Returns false
        /// where it ends or gets too wide.
        /// </summary>
        public static bool FindBanks(Func<int, int, bool> isWet, int along, ref int middle, out int west, out int east)
        {
            west = east = middle;
            if (!isWet(middle, along)) return false;
            while (isWet(west, along) && middle - west < Widest) west--;
            while (isWet(east, along) && east - middle < Widest) east++;
            middle = (west + east) / 2;
            return east - west <= Widest;
        }

        (int West, int East) BanksAt(int z)
        {
            TryBanksAt(z, out int left, out int right);
            return (left, right);
        }

        bool TryBanksAt(int z, out int left, out int right)
        {
            int middle = 0;
            left = right = 0;
            for (int step = 0; step <= Math.Abs(z); step++)
                if (!FindBanks((x, along) => LandAt(x, along).Water > 0, z < 0 ? -step : step, ref middle, out left, out right)) return false;
            return true;
        }

        protected override void Plan()
        {
            water = LandAt(0, 0).Water - Center.y;
            (west, east) = BanksAt(1);
            AddHouse(BanksAt(13).West - 1, 13, 3, 3, 3, 2);
            AddHouse(BanksAt(12).East + 2, 12, 1, 3, 2, 1);
            AddHouse(BanksAt(-11).West - 2, -11, 3, 3, 2, 1);
            AddHouse(BanksAt(-10).East + 4, -10, 1, 3, 3, 3);
            // One more in the middle of the river, if that goes on far enough.
            if (TryBanksAt(26, out int left, out int right)) AddHouse((left + right) / 2, 26, 0, 3, 3, 1);

            AddPath(west - 1, 1, west - 10, 1);
            AddPath(east, 1, east + 10, 1);
            AddPath(west - 8, 1, west - 9, 12);
            AddPath(west - 8, 1, west - 10, -11);
            AddPath(east + 9, 1, east + 9, 12);
            AddPath(east + 9, 1, east + 11, -10);
            AddPath(east + 10, 1, east + 22, 1);
        }

        void AddHouse(int x, int z, int turn, int halfX, int halfZ, int storeys) =>
            houses.Add(new House { Plot = AddPlot(x, z, turn, halfX + 2, halfZ + 2, Blocks.Air), HalfX = halfX, HalfZ = halfZ, Storeys = storeys });

        protected override void Build()
        {
            for (int i = 0; i < houses.Count; i++)
            {
                Plot plot = houses[i].Plot;
                // Decks are as high above the water as the ground around them.
                plot.Kit = Root.At(plot.X, water + DeckHeight, plot.Z, plot.Turn);
                AddHouse(houses[i], plot.Kit);
            }
            AddBridge();
            AddBoat();
            AddLamp(west - 4, 4);
            AddLamp(east + 4, 4);
            AddLamp(west - 4, -3);
            side = -1;
            AddSpot(west - 5, 1, SpotUse.Square);
            AddSpot(west - 8, 5, SpotUse.Square);
            side = 1;
            AddSpot(east + 5, 1, SpotUse.Square);
            AddSpot(east + 9, -3, SpotUse.Square);
            side = 0;
            AddSpot(Root, (west + east) / 2, water + DeckHeight + 1, 1, SpotUse.Field);
        }

        void AddHouse(House house, VillageKit kit)
        {
            int deckX = house.HalfX + 2, deckZ = house.HalfZ + 2;
            for (int z = -deckZ; z <= deckZ; z++)
            for (int x = -deckX; x <= deckX; x++)
            {
                kit.Fill(x, -1, z, x, 14, z, Blocks.Air);
                kit.Box(x * 16, -7, z * 16, x * 16 + 16, 0, z * 16 + 16, Blocks.Planks);
            }
            foreach (int z in new[] { -deckZ, 0, deckZ })
            {
                kit.Box(-deckX * 16, -12, z * 16 + 4, deckX * 16 + 16, -7, z * 16 + 12, Blocks.Log);
                foreach (int x in new[] { -deckX, 0, deckX }) AddStilt(kit, x, z);
            }

            int halfX = house.HalfX, halfZ = house.HalfZ;
            for (int storey = 0; storey < house.Storeys; storey++, halfX--, halfZ--)
                AddStorey(kit.At(0, storey * 5, 0), halfX, halfZ, storey == 0, storey == house.Storeys - 1);
            // The front mostly looks at the river, so there is another way in at the back. Both are wide enough to get past the open door.
            kit.Fence(VillageKit.Ring(deckX, deckZ, (x, z) => Math.Abs(z) == deckZ && Math.Abs(x) <= 2), 0, Blocks.RedCloth);
            kit.StandingLamp(-house.HalfX + 1, 0, house.HalfZ - 1);
            kit.Set(house.HalfX - 1, 0, house.HalfZ - 1, Blocks.Chest);
            AddSteps(kit, deckZ);
            AddSteps(kit.At(0, 0, 0, 2), deckZ);
            // Nobody gets to the one in the middle of the river.
            if (house.Plot.Turn == 0) return;
            side = house.Plot.Turn == 1 ? 1 : -1;
            AddSpot(kit, 0, 0, 0, SpotUse.Home);
            AddSpot(kit, 2, 0, -house.HalfZ - 1, SpotUse.Work);
            if (house.Storeys == 2) AddSpot(kit.At(0, 0, 0, 2), 0, 0, -house.HalfZ - 1, SpotUse.Stall);
        }

        /// <summary>A post from the deck down into the ground or the bed of the river.</summary>
        void AddStilt(VillageKit kit, int x, int z)
        {
            Vector3Int place = kit.Place(x, 0, z);
            Land land = LandInWorld(place.x, place.z);
            for (int y = -2; place.y + y > land.Ground; y--) kit.Set(x, y, z, Blocks.Log);
        }

        /// <summary>Steps from the front of a deck down to the ground, if that is lower.</summary>
        void AddSteps(VillageKit kit, int deckZ)
        {
            for (int step = 1; step <= 4; step++)
            {
                Vector3Int place = kit.Place(0, 0, -deckZ - step);
                Land land = LandInWorld(place.x, place.z);
                // Counted from the deck, the top of the ground.
                int ground = Math.Max(land.Ground, land.Water) + 1 - place.y;
                if (ground >= 1 - step || land.Water > 0) return;
                for (int half = 0; half < 2; half++)
                {
                    int top = -16 * (step - 1) - 8 * (half + 1), front = (-deckZ - step) * 16 + 8 * (1 - half);
                    kit.Box(-16, top - 8, front, 32, top, front + 8, Blocks.Planks);
                }
            }
        }

        void AddStorey(VillageKit kit, int halfX, int halfZ, bool first, bool last)
        {
            foreach (Vector2Int place in VillageKit.Ring(halfX, halfZ))
            {
                bool corner = Math.Abs(place.x) == halfX && Math.Abs(place.y) == halfZ;
                for (int y = 0; y < 3; y++) kit.Set(place.x, y, place.y, corner ? Blocks.Log : y == 0 ? Blocks.DarkPlanks : Blocks.Plaster);
                bool door = first && place.x == 0 && place.y == -halfZ;
                bool alongX = Math.Abs(place.y) == halfZ;
                if (!corner && !door && ((alongX ? halfX : halfZ) < 3 || (alongX ? place.x : place.y) % 2 == 0)) kit.Window(place.x, 1, place.y);
            }
            // A red beam all around, a little in front of the wall.
            int a = halfX * 16, b = halfZ * 16;
            kit.Box(-a - 2, 34, -b - 2, a + 18, 38, -b, Blocks.RedCloth);
            kit.Box(-a - 2, 34, b + 16, a + 18, 38, b + 18, Blocks.RedCloth);
            kit.Box(-a - 2, 34, -b, -a, 38, b + 16, Blocks.RedCloth);
            kit.Box(a + 16, 34, -b, a + 18, 38, b + 16, Blocks.RedCloth);
            if (first)
            {
                kit.Door(0, 0, -halfZ, Blocks.DarkPlanks);
                kit.HangingLamp(-1, 1, -halfZ - 1);
                kit.HangingLamp(1, 1, -halfZ - 1);
            }
            int over = last ? 24 : 20;
            kit.Roof(new VillageKit.RoofPlan
            {
                X0 = -a - over, Z0 = -b - over, X1 = a + 16 + over, Z1 = b + 16 + over, Y = 42,
                Rise = d => 3 + d * 3 / 10 + d * d / 130, Thickness = 7, Cover = Blocks.SlateTiles, Step = 3, Hipped = true, Lift = 8,
            });
        }

        void AddBridge()
        {
            // It starts one block above the water, where the banks are about as high.
            int first = (west - 1) * 16, last = (east + 2) * 16;
            float middle = (first + last) / 2f, half = (last - first) / 2f;
            VillageKit kit = Root.At(0, water + 2, 1);
            foreach (int x in new[] { west - 1, west - 2, east + 1, east + 2 })
            for (int z = -1; z <= 1; z++)
            {
                Root.Set(x, water + 1, z + 1, Blocks.Cobblestone);
                Root.Fill(x, water + 2, z + 1, x, water + 4, z + 1, Blocks.Air);
            }
            int HeightAt(int x)
            {
                float t = (x - middle) / half;
                return (int)(22f * (1f - t * t)) / 2 * 2;
            }
            kit.Shape(first, -5, -16, last, 40, 32, (x, y, z) =>
            {
                int height = HeightAt(x), up = y - height;
                if (up >= -5 && up < 0) return z < -14 || z >= 30 ? Blocks.DarkPlanks : Blocks.Planks;
                if (z >= -13 && z < 29 || up < 0) return VillageKit.Keep;
                return (x - first) % 24 < 3 && up < 14 || up >= 11 && up < 14 || up >= 5 && up < 7 ? Blocks.RedCloth : VillageKit.Keep;
            });
        }

        void AddBoat()
        {
            (int left, int right) = BanksAt(-4);
            if (right - left < 6) return;
            int middleX = (left + right) * 8 + 8, middleZ = -4 * 16;
            Root.At(0, water + 1, 0).Shape(middleX - 12, 0, middleZ - 30, middleX + 13, 9, middleZ + 31, (x, y, z) =>
            {
                float across = Math.Abs(x - middleX), along = Math.Abs(z - middleZ) / 30f;
                float width = 11f * (1f - along * along * along * along) * (0.9f + y / 26f);
                if (across > width || y > 3 + (int)(along * along * 5f)) return VillageKit.Keep;
                if (across > width - 2f || y < 1 || along > 0.93f) return Blocks.DarkPlanks;
                return y == 2 && along > 0.25f && along < 0.42f ? Blocks.Planks : VillageKit.Keep;
            });
        }
    }
}
