using System;
using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>What there is to do at a spot in a village.</summary>
    public enum SpotUse { Square, Home, Stall, Field, Forge, Work }

    /// <summary>
    /// One village: where it is, how it shapes the ground, and what stands in it. Each region has its own kind, which lays
    /// out its plots and paths in <see cref="Plan"/> and builds on them in <see cref="Build"/>. Places in there are seen
    /// from the middle of the village and turned with it.
    /// </summary>
    public abstract class Village
    {
        /// <summary>The top of the land in one column, as it was before the village.</summary>
        public struct Land
        {
            /// <summary>Y of the highest solid block.</summary>
            public int Ground;
            /// <summary>Y of the water on top of it, or 0 on dry land.</summary>
            public int Water;
        }

        /// <summary>A place for villagers to go to. The block is the lowest one they stand in.</summary>
        public struct Spot
        {
            public Vector3Int Place;
            /// <summary>The way to look there.</summary>
            public Vector3Int Facing;
            public SpotUse Use;
            /// <summary>Which side of a river it is on, or 0 where that doesn't matter.</summary>
            internal int Side;
        }

        /// <summary>A place to build on.</summary>
        protected sealed class Plot
        {
            /// <summary>Its middle and its size to each side, seen from the middle of the village.</summary>
            public int X, Z, HalfX, HalfZ;
            public int Turn;
            /// <summary>What its ground is covered with. Air if it stays as it is.</summary>
            public ushort Floor;
            /// <summary>Builds on it, with a y of 0 right above the ground. Only there while building.</summary>
            public VillageKit Kit;
            public int Ground;

            public bool Contains(int x, int z) => Math.Abs(x - X) <= HalfX && Math.Abs(z - Z) <= HalfZ;

            /// <summary>
            /// The ground in front is just as high, because there is no room to climb right below the edge of a roof.
            /// </summary>
            public bool IsDoorstep(int x, int z)
            {
                if (Floor == Blocks.Air) return false;
                (x, z) = (x - X, z - Z);
                for (int i = Turn & 3; i < 4; i++) (x, z) = (z, -x);
                int front = (Turn & 1) == 1 ? HalfX : HalfZ;
                return Math.Abs(x) <= 1 && z < -front && z >= -front - Doorstep;
            }
        }

        /// <summary>How far from the middle the ground is level, and how far it takes from there to meet the land.</summary>
        public const int Radius = 31, Blend = 14;
        /// <summary>Nothing of a village is farther away than this from its middle.</summary>
        public const int Reach = Radius + Blend + 6;
        /// <summary>How deep the level ground in front of a plot is.</summary>
        const int Doorstep = 2;
        // Trees stay this far away from houses and paths.
        const int TreesFromPlots = 6, TreesFromPaths = 2, TreesFromMiddle = 10;
        const int Cleared = 16;

        readonly SeedNoise noise;
        readonly List<Plot> plots = new List<Plot>();
        readonly List<Vector2Int> paved = new List<Vector2Int>();
        readonly HashSet<Vector2Int> isPaved = new HashSet<Vector2Int>();
        readonly HashSet<Vector2Int> treeless = new HashSet<Vector2Int>();
        // Filled while building, and swapped in when it is complete, because other threads may be reading.
        List<Spot> found;
        volatile IReadOnlyList<Spot> spots = Array.Empty<Spot>();
        int rolls;
        Func<int, int, Land> landAt;
        // The canvas takes a lot of memory, so only the last few villages keep theirs.
        const int MostKept = 4;
        static readonly List<Village> kept = new List<Village>();
        volatile VillageCanvas finished;

        public Region Region { get; private set; }
        /// <summary>The middle of the village. Its y is that of the ground.</summary>
        public Vector3Int Center { get; private set; }
        /// <summary>How many quarter turns everything is turned by.</summary>
        public int Turn { get; private set; }
        /// <summary>Who lives here.</summary>
        public Folk Folk => (Folk)(int)(noise.Random01(Center.x, 0, Center.z, 133) * 3f);
        /// <summary>Where villagers go. Empty until the village was built once.</summary>
        public IReadOnlyList<Spot> Spots => spots;

        /// <summary>The spot on the square that is closest to another spot. All the others can be reached from there.</summary>
        public Vector3Int SquareNear(Spot goal)
        {
            Vector3Int place = goal.Place;
            Vector3Int nearest = Center;
            float distance = float.MaxValue;
            foreach (Spot spot in spots)
            {
                if (spot.Use != SpotUse.Square || spot.Side * goal.Side < 0 || (spot.Place - place).sqrMagnitude >= distance) continue;
                nearest = spot.Place;
                distance = (spot.Place - place).sqrMagnitude;
            }
            return nearest;
        }

        protected Village(int seed) => noise = new SeedNoise(seed);

        /// <summary>Makes the kind of village that belongs to a region.</summary>
        internal static Village Create(Region region, int seed, Vector3Int center, int turn, Func<int, int, Land> landAt)
        {
            Village village = region switch
            {
                Region.Blossom => new BlossomVillage(seed),
                Region.Autumn => new AutumnVillage(seed),
                Region.Peaks => new PeaksVillage(seed),
                Region.Canyon => new CanyonVillage(seed),
                _ => new MeadowVillage(seed),
            };
            village.Region = region;
            village.Center = center;
            village.Turn = turn;
            village.landAt = landAt;
            village.Plan();
            village.landAt = null;
            village.FindTreeless();
            return village;
        }

        // What each kind does

        /// <summary>Adds the plots and paths. Only asks for the land and builds nothing yet.</summary>
        protected abstract void Plan();

        protected abstract void Build();

        /// <summary>What most of the paths are made of, and what is mixed in.</summary>
        protected abstract (ushort Most, ushort Some, ushort Few) Paving { get; }

        // The ground

        /// <summary>The ground in a column once the village is there. The share goes from 1 inside the village to 0 where the land stays as it was.</summary>
        public int GroundAt(int x, int z, Land land, out float share)
        {
            share = 0f;
            int dx = x - Center.x, dz = z - Center.z;
            if (Math.Abs(dx) > Reach || Math.Abs(dz) > Reach) return land.Ground;
            // The edge isn't quite round.
            float distance = Mathf.Sqrt(dx * dx + dz * dz) + Mathf.Sin(dx * 0.21f) * 2.5f + Mathf.Cos(dz * 0.17f + 1f) * 2.5f;
            float away = Mathf.Clamp01((distance - Radius) / Blend);
            share = 1f - away * away * (3f - 2f * away);
            if (share <= 0f) return land.Ground;
            int level = Center.y + Mathf.RoundToInt(Mathf.Sin(dx * 0.09f + 1f) * 0.7f + Mathf.Cos(dz * 0.08f) * 0.7f);
            return Mathf.RoundToInt(Mathf.Lerp(land.Ground, LevelFor(land, level), share));
        }

        /// <summary>The height that the ground should have in the village.</summary>
        protected virtual int LevelFor(Land land, int level) => level;

        /// <summary>True if its ground is covered with snow.</summary>
        public virtual bool IsSnowy => false;

        /// <summary>True where a tree would stand in the way.</summary>
        public bool KeepsTreesAway(int x, int z) => treeless.Contains(new Vector2Int(x, z));

        void FindTreeless()
        {
            void Add(int x, int z, int halfX, int halfZ)
            {
                for (int dz = -halfZ; dz <= halfZ; dz++)
                for (int dx = -halfX; dx <= halfX; dx++) treeless.Add(ToWorld(x + dx, z + dz));
            }
            Add(0, 0, TreesFromMiddle, TreesFromMiddle);
            foreach (Plot plot in plots) Add(plot.X, plot.Z, plot.HalfX + TreesFromPlots, plot.HalfZ + TreesFromPlots);
            foreach (Vector2Int place in paved) Add(place.x, place.y, TreesFromPaths, TreesFromPaths);
        }

        protected Vector2Int ToWorld(int x, int z)
        {
            for (int i = 0; i < Turn; i++) (x, z) = (z, -x);
            return new Vector2Int(Center.x + x, Center.z + z);
        }

        /// <summary>The land as it was before the village.</summary>
        protected Land LandAt(int x, int z)
        {
            Vector2Int place = ToWorld(x, z);
            return landAt(place.x, place.y);
        }

        /// <summary>The land with the village, given by a place in the world.</summary>
        protected Land LandInWorld(int x, int z)
        {
            Land land = landAt(x, z);
            int ground = GroundAt(x, z, land, out _);
            return new Land { Ground = ground, Water = ground < land.Water ? land.Water : 0 };
        }

        /// <summary>The ground at a place, counted from the middle of the village.</summary>
        protected int Height(int x, int z)
        {
            return TryFindFloor(x, z, out Plot plot) ? plot.Ground : HeightOfLand(x, z);
        }

        /// <summary>Finds the plot that a place has its height from.</summary>
        bool TryFindFloor(int x, int z, out Plot plot)
        {
            plot = plots.Find(other => other.Floor != Blocks.Air && other.Contains(x, z)) ?? plots.Find(other => other.IsDoorstep(x, z));
            return plot != null;
        }

        int HeightOfLand(int x, int z)
        {
            Vector2Int place = ToWorld(x, z);
            return GroundAt(place.x, place.y, landAt(place.x, place.y), out _) - Center.y;
        }

        // Planning

        /// <param name="floor">What the ground gets covered with. Without it, the plot only keeps trees and paths away.</param>
        protected Plot AddPlot(int x, int z, int turn, int halfX, int halfZ, ushort floor)
        {
            if ((turn & 1) == 1) (halfX, halfZ) = (halfZ, halfX);
            var plot = new Plot { X = x, Z = z, Turn = turn, HalfX = halfX, HalfZ = halfZ, Floor = floor };
            plots.Add(plot);
            return plot;
        }

        /// <summary>A path that winds a little from one place to another.</summary>
        protected void AddPath(int fromX, int fromZ, int toX, int toZ, int width = 2)
        {
            int length = Math.Max(Math.Abs(toX - fromX), Math.Abs(toZ - fromZ));
            bool alongZ = Math.Abs(toZ - fromZ) > Math.Abs(toX - fromX);
            float shift = Roll() * 6f;
            for (int step = 0; step <= length * 2; step++)
            {
                float t = step / (length * 2f), sway = Mathf.Sin(t * Mathf.PI) * Mathf.Sin(t * 7f + shift) * 1.6f;
                int x = Mathf.RoundToInt(Mathf.Lerp(fromX, toX, t) + (alongZ ? sway : 0f));
                int z = Mathf.RoundToInt(Mathf.Lerp(fromZ, toZ, t) + (alongZ ? 0f : sway));
                for (int dz = 0; dz < width; dz++)
                for (int dx = 0; dx < width; dx++) Pave(x + dx, z + dz);
            }
        }

        protected void AddSquare(int radius)
        {
            for (int z = -radius; z <= radius; z++)
            for (int x = -radius; x <= radius; x++)
                if (x * x + z * z <= radius * radius + 1) Pave(x, z);
        }

        void Pave(int x, int z)
        {
            foreach (Plot plot in plots)
                if (plot.Contains(x, z)) return;
            var place = new Vector2Int(x, z);
            if (isPaved.Add(place)) paved.Add(place);
        }

        /// <summary>A fixed random number from 0 up to 1, another one each time.</summary>
        protected float Roll() => noise.Random01(Center.x, rolls++, Center.z, 131);

        // Building

        protected VillageKit Root { get; private set; }

        /// <summary>A kit that stands on the ground at a place.</summary>
        protected VillageKit KitAt(int x, int z, int turn = 0) => Root.At(x, Height(x, z) + 1, z, turn);

        protected void AddLamp(int x, int z) => KitAt(x, z).LampPost(0, 0, 0);

        /// <summary>The side of the river that the next spots are on.</summary>
        protected int side;

        protected void AddSpot(VillageKit kit, int x, int y, int z, SpotUse use) => 
            found.Add(new Spot { Place = kit.Place(x, y, z), Facing = kit.Place(0, 0, -1) - kit.Place(0, 0, 0), Use = use, Side = side });

        /// <summary>A spot on the ground.</summary>
        protected void AddSpot(int x, int z, SpotUse use) => AddSpot(Root, x, Height(x, z) + 1, z, use);

        /// <summary>
        /// Puts the village into a chunk. Builds all of it the first time, for which it needs to know the land. Any thread
        /// may call this.
        /// </summary>
        public void Stamp(Chunk chunk, Vector2Int coord, Func<int, int, Land> land) =>
            Canvas(land).Stamp(chunk, coord, place => FillChest(chunk.GetContainer(place.x, place.y, place.z), coord, place));

        /// <summary>Builds the village if that hasn't happened yet, so its spots are known.</summary>
        public void Prepare(Func<int, int, Land> land)
        {
            if (spots.Count == 0) Canvas(land);
        }

        VillageCanvas Canvas(Func<int, int, Land> land)
        {
            VillageCanvas canvas = finished;
            if (canvas != null) return canvas;
            lock (this)
            {
                if (finished != null) return finished;
                landAt = land;
                canvas = new VillageCanvas();
                int rolled = rolls;
                found = new List<Spot>();
                Root = new VillageKit(canvas, Center, Turn);
                foreach (Plot plot in plots) Prepare(canvas, plot);
                LayPaths(canvas);
                Build();
                for (int i = 0; i < found.Count; i++)
                {
                    // Some have a step or a rug on them.
                    Spot spot = found[i];
                    if (canvas.IsSolid(spot.Place)) spot.Place += Vector3Int.up;
                    found[i] = spot;
                }
                // The next time has to come out the same.
                rolls = rolled;
                landAt = null;
                Root = null;
                if (spots.Count == 0) spots = found;
                finished = canvas;
            }
            lock (kept)
            {
                kept.Add(this);
                if (kept.Count > MostKept)
                {
                    kept[0].finished = null;
                    kept.RemoveAt(0);
                }
            }
            return canvas;
        }

        /// <summary>Levels the ground of a plot and clears what is above it.</summary>
        void Prepare(VillageCanvas canvas, Plot plot)
        {
            var heights = new List<int>();
            for (int z = plot.Z - plot.HalfZ; z <= plot.Z + plot.HalfZ; z++)
            for (int x = plot.X - plot.HalfX; x <= plot.X + plot.HalfX; x++) heights.Add(HeightOfLand(x, z));
            heights.Sort();
            plot.Ground = heights[heights.Count * 6 / 10];
            plot.Kit = Root.At(plot.X, plot.Ground + 1, plot.Z, plot.Turn);
            if (plot.Floor == Blocks.Air) return;
            for (int z = plot.Z - plot.HalfZ - Doorstep; z <= plot.Z + plot.HalfZ + Doorstep; z++)
            for (int x = plot.X - plot.HalfX - Doorstep; x <= plot.X + plot.HalfX + Doorstep; x++)
            {
                if (!TryFindFloor(x, z, out Plot other) || other != plot) continue;
                for (int y = Math.Min(HeightOfLand(x, z), plot.Ground - 1); y < plot.Ground; y++) canvas.Set(Root.Place(x, y, z), Blocks.Dirt);
                canvas.Set(Root.Place(x, plot.Ground, z), plot.Floor);
                for (int up = 1; up <= Cleared; up++) canvas.Set(Root.Place(x, plot.Ground + up, z), Blocks.Air);
            }
        }

        void LayPaths(VillageCanvas canvas)
        {
            (ushort most, ushort some, ushort few) = Paving;
            foreach (Vector2Int place in paved)
            {
                float roll = Roll();
                Land land = LandAt(place.x, place.y);
                int y = Height(place.x, place.y);
                if (y + Center.y < land.Water) continue;
                canvas.Set(Root.Place(place.x, y, place.y), roll < 0.8f ? most : roll < 0.93f ? some : few);
                for (int up = 1; up <= 3; up++) canvas.Set(Root.Place(place.x, y + up, place.y), Blocks.Air);
            }
            // Half a step wherever a path goes up by one.
            foreach (Vector2Int place in paved)
            {
                int y = Height(place.x, place.y);
                if (canvas.Get(Root.Place(place.x, y, place.y)) == Blocks.Air) continue;
                foreach (Vector2Int side in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down })
                {
                    Vector2Int next = place + side;
                    bool leads = isPaved.Contains(next) || TryFindFloor(next.x, next.y, out _);
                    if (!leads || Height(next.x, next.y) != y + 1) continue;
                    Root.At(place.x, y + 1, place.y).Box(0, 0, 0, 16, 8, 16, StepsOf);
                    break;
                }
            }
        }

        /// <summary>What the steps on paths are made of.</summary>
        protected virtual ushort StepsOf => Blocks.Cobblestone;

        /// <summary>A few things that people here have at home.</summary>
        void FillChest(Inventory chest, Vector2Int coord, Vector3Int place)
        {
            int x = coord.x * Chunk.Size + place.x, z = coord.y * Chunk.Size + place.z, roll = 0;
            float Luck() => noise.Random01(x, place.y * 32 + roll++, z, 132);
            void Add(float chance, ushort id, int fewest, int most)
            {
                bool there = Luck() < chance;
                int slot = (int)(Luck() * chest.Size), count = fewest + (int)(Luck() * (most - fewest + 1));
                while (!chest[slot].IsEmpty) slot = (slot + 1) % chest.Size;
                if (there) chest.Set(slot, new ItemStack(id, count));
            }
            Add(0.7f, Blocks.Torch, 2, 6);
            Add(0.5f, Blocks.Planks, 4, 12);
            Add(0.5f, Blocks.GlassPane, 2, 6);
            Add(0.35f, Blocks.CoalOre, 2, 6);
            Add(0.2f, Blocks.IronIngot, 1, 3);
            Add(0.6f, Wares, 4, 12);
        }

        /// <summary>The block that this kind of village is known for.</summary>
        protected abstract ushort Wares { get; }

        // Parts that several kinds of villages have

        /// <summary>A floor with walls around it and a post at each corner. The half sizes count to the walls.</summary>
        protected static void AddWalls(VillageKit kit, int halfX, int halfZ, int height, ushort wall, ushort foot, ushort post, int footHeight = 1)
        {
            kit.Fill(-halfX, -1, -halfZ, halfX, -1, halfZ, Blocks.Planks);
            foreach (Vector2Int place in VillageKit.Ring(halfX, halfZ))
            for (int y = 0; y < height; y++)
            {
                bool corner = Math.Abs(place.x) == halfX && Math.Abs(place.y) == halfZ;
                kit.Set(place.x, y, place.y, corner ? post : y < footHeight ? foot : wall);
            }
            kit.Fill(-halfX + 1, 0, -halfZ + 1, halfX - 1, height - 1, halfZ - 1, Blocks.Air);
        }

        /// <summary>What is in a house: a bed, a chest, a crafting table and a torch.</summary>
        protected static void Furnish(VillageKit kit, int halfX, int halfZ)
        {
            kit.Set(-halfX + 1, 1, halfZ - 1, Blocks.Torch);
            kit.Set(halfX - 1, 0, halfZ - 1, Blocks.Chest);
            kit.Set(halfX - 2, 0, halfZ - 1, Blocks.CraftingTable);
            int x = (-halfX + 1) * 16, z = (halfZ - 2) * 16;
            kit.Box(x, 0, z, x + 16, 6, z + 32, Blocks.Planks);
            kit.Box(x + 1, 6, z, x + 15, 9, z + 30, Blocks.RedCloth);
            kit.Box(x + 2, 9, z + 22, x + 14, 11, z + 30, Blocks.WhiteCloth);
        }

        /// <summary>Spots for a house with its door in the middle of the front: one inside and one outside.</summary>
        protected void AddHomeSpots(VillageKit kit, int halfZ, int door = 0)
        {
            AddSpot(kit, door, 0, -halfZ + 1, SpotUse.Home);
            AddSpot(kit, door, 0, -halfZ - 2, SpotUse.Work);
        }

        protected static void AddWell(VillageKit kit, ushort stone, ushort roof)
        {
            foreach (Vector2Int place in VillageKit.Ring(1, 1))
            {
                kit.Set(place.x, 0, place.y, stone);
                kit.Box(place.x * 16, 14, place.y * 16, place.x * 16 + 16, 16, place.y * 16 + 16, Blocks.Air);
            }
            kit.Set(0, -1, 0, Blocks.Water);
            kit.Set(0, 0, 0, Blocks.Water);
            kit.Box(-10, 14, 6, -6, 44, 10, Blocks.Log);
            kit.Box(22, 14, 6, 26, 44, 10, Blocks.Log);
            kit.Box(-16, 34, 7, 32, 37, 9, Blocks.Log);
            kit.Box(7, 23, 7, 8, 34, 8, Blocks.DarkPlanks);
            kit.Box(4, 17, 4, 12, 24, 12, Blocks.Planks);
            kit.Box(5, 21, 5, 11, 24, 11, Blocks.Air);
            kit.Roof(new VillageKit.RoofPlan { X0 = -22, Z0 = -18, X1 = 38, Z1 = 34, Y = 40, Rise = d => 2 + d * 3 / 4, Thickness = 7, Cover = roof, Step = 3 });
        }

        protected void AddStall(Plot plot, ushort cloth, ushort otherCloth, params ushort[] goods)
        {
            VillageKit kit = plot.Kit;
            for (int x = -2; x <= 2; x += 4)
            {
                kit.Box(x * 16 + 6, 0, -10, x * 16 + 10, 34, -6, Blocks.Log);
                kit.Box(x * 16 + 6, 0, 22, x * 16 + 10, 42, 26, Blocks.Log);
            }
            kit.Shape(-36, 28, -22, 52, 48, 34, (x, y, z) =>
            {
                int height = 34 + (z + 22) / 5, along = x + 36;
                ushort stripe = along / 8 % 2 == 0 ? cloth : otherCloth;
                if (y >= height && y < height + 2) return stripe;
                // The cloth hangs down over the front.
                int hem = along % 8 > 1 && along % 8 < 6 ? 6 : 4;
                return z < -20 && y >= height - hem && y < height ? stripe : VillageKit.Keep;
            });
            kit.Box(-32, 0, -10, 48, 12, 2, Blocks.Planks);
            kit.Box(-34, 12, -12, 50, 14, 4, Blocks.DarkPlanks);
            for (int i = 0; i < 5; i++)
            {
                int left = (i - 2) * 16;
                ushort ware = goods[i % goods.Length];
                kit.Box(left + 2, 14, -10, left + 14, 17, 2, Blocks.Planks);
                kit.Shape(left + 3, 17, -9, left + 13, 20, 1, (x, y, z) => y < ((x - left) / 3 + (z + 9) / 3) % 2 + 19 ? ware : VillageKit.Keep);
            }
            AddSpot(kit, 0, 0, 1, SpotUse.Stall);
            AddSpot(kit, 0, 0, -3, SpotUse.Work);
        }

        /// <summary>A fence around tilled soil with a strip of water through the middle.</summary>
        protected void AddField(Plot plot, int halfX, int halfZ, int grown)
        {
            VillageKit kit = plot.Kit;
            foreach (Vector2Int place in VillageKit.Ring(halfX, halfZ)) kit.Set(place.x, -1, place.y, Blocks.Log);
            for (int z = -halfZ + 1; z < halfZ; z++)
            for (int x = -halfX + 1; x < halfX; x++)
            {
                kit.Set(x, -1, z, x == 0 ? Blocks.Water : Blocks.TilledSoil);
                if (x != 0) kit.Plant(x, 0, z, Blocks.GoldenTallGrass, Math.Abs(z * 3 + x) % 5 == 0 ? grown - 1 : grown);
            }
            kit.Fence(VillageKit.Ring(halfX, halfZ, (x, z) => z == -halfZ && Math.Abs(x) <= 1), 0, Blocks.Log);
            AddSpot(kit, -1, 0, -halfZ - 1, SpotUse.Field);
            AddSpot(kit, halfX / 2, 0, 0, SpotUse.Field);
            AddSpot(kit, -halfX / 2, 0, 1, SpotUse.Field);
        }
    }
}
