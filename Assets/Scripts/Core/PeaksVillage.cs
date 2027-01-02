using System;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Stone houses around a big hall, with a forge, a beacon and a lookout.</summary>
    public sealed class PeaksVillage : Village
    {
        /// <summary>From here up the ground of the village is snow.</summary>
        public const int SnowLine = TerrainGenerator.AddedDepth + 46;

        Plot hall, westHouse, eastHouse, smallHouse, smithy, beacon, lookout, stall;

        public PeaksVillage(int seed) : base(seed) { }

        protected override (ushort, ushort, ushort) Paving => (Blocks.Cobblestone, Blocks.Stone, IsSnowy ? Blocks.Snow : Blocks.Cobblestone);
        protected override ushort Wares => Blocks.SlateTiles;

        public override bool IsSnowy => Center.y >= SnowLine;

        protected override void Plan()
        {
            ushort floor = IsSnowy ? Blocks.Snow : Blocks.Grass;
            hall = AddPlot(0, 15, 0, 8, 6, Blocks.Cobblestone);
            westHouse = AddPlot(-16, 5, 3, 5, 4, floor);
            eastHouse = AddPlot(16, 5, 1, 5, 4, floor);
            smithy = AddPlot(13, -9, 1, 4, 4, floor);
            smallHouse = AddPlot(-14, -9, 3, 4, 4, floor);
            beacon = AddPlot(0, 0, 0, 2, 2, Blocks.Cobblestone);
            lookout = AddPlot(17, 18, 0, 4, 4, floor);
            stall = AddPlot(-7, -18, 3, 3, 2, Blocks.Cobblestone);
            AddSquare(5);
            AddPath(0, 0, 0, 9);
            AddPath(0, 0, -10, 5);
            AddPath(0, 0, 11, 5);
            AddPath(0, 0, 8, -9);
            AddPath(0, 0, -9, -9);
            AddPath(0, 0, 0, -26);
            AddPath(3, 6, 16, 13);
            AddPath(0, -18, -5, -18);
        }

        protected override void Build()
        {
            AddHall(hall);
            AddHouse(westHouse, 4);
            AddHouse(eastHouse, 4);
            AddHouse(smallHouse, 3);
            AddSmithy(smithy.Kit);
            AddBeacon(beacon.Kit);
            AddLookout(lookout.Kit);
            AddStall(stall, Blocks.TealCloth, Blocks.WhiteCloth, Blocks.Iron, Blocks.CoalOre, Blocks.SlateTiles, Blocks.IronOre, Blocks.PineLeaves);
            AddLamp(-5, -5);
            AddLamp(6, 7);
            AddLamp(-6, 9);
            AddLamp(3, -14);
            AddSpot(-4, 1, SpotUse.Square);
            AddSpot(4, -2, SpotUse.Square);
            AddSpot(1, -4, SpotUse.Square);
            AddSpot(0, -20, SpotUse.Square);
        }

        void AddHouse(Plot plot, int halfX)
        {
            const int halfZ = 3, height = 3;
            VillageKit kit = plot.Kit;
            AddWalls(kit, halfX, halfZ, height, Blocks.Stone, Blocks.Cobblestone, Blocks.Log, 2);
            AddRoof(kit, halfX, halfZ, height, d => 4 + d);
            kit.Door(0, 0, -halfZ, Blocks.DarkPlanks);
            for (int side = -1; side <= 1; side += 2)
            {
                kit.Window(side * 2, 1, -halfZ);
                kit.Window(side * halfX, 1, 0);
                kit.HangingLamp(side, 1, -halfZ - 1, -2);
            }
            kit.Chimney(halfX - 1, 1, height + halfZ + 2, Blocks.Cobblestone);
            Furnish(kit, halfX, halfZ);
            AddHomeSpots(kit, halfZ);
        }

        void AddHall(Plot plot)
        {
            const int halfX = 7, halfZ = 4, height = 5;
            VillageKit kit = plot.Kit;
            AddWalls(kit, halfX, halfZ, height, Blocks.Cobblestone, Blocks.Cobblestone, Blocks.Stone);
            AddRoof(kit, halfX, halfZ, height, d => 4 + d * 5 / 4);
            kit.Door(0, 0, -halfZ, Blocks.DarkPlanks);
            for (int side = -1; side <= 1; side += 2)
            {
                foreach (int x in new[] { 3, 5 })
                    for (int y = 1; y <= 3; y += 2) kit.Window(side * x, y, -halfZ);
                kit.Window(side * halfX, 1, 0);
                kit.Window(side * halfX, 3, 0);
                // Banners beside the door.
                int left = side * 2 * 16;
                kit.Box(left + 2, 10, -halfZ * 16 - 3, left + 14, 60, -halfZ * 16, Blocks.RedCloth);
                kit.Box(left + 6, 34, -halfZ * 16 - 4, left + 10, 46, -halfZ * 16 - 3, Blocks.WhiteCloth);
                kit.HangingLamp(side, 2, -halfZ - 1, -2);
                // A long table with a bench on each side of the way through.
                kit.Box(side * 56 - 24, 10, -20, side * 56 + 40, 13, 4, Blocks.Planks);
                foreach (int x in new[] { -20, 32 }) kit.Box(side * 56 + x, 0, -12, side * 56 + x + 4, 10, -4, Blocks.Log);
                kit.Box(side * 56 - 24, 0, 12, side * 56 + 40, 7, 18, Blocks.DarkPlanks);
                kit.Chimney(side * (halfX - 1), 1, height + (side < 0 ? 8 : 9), Blocks.Cobblestone);
                foreach (int z in new[] { -halfZ, halfZ }) AddButtress(kit, side * halfX, z);
            }
            kit.HangingLamp(0, 4, 0);
            Furnish(kit, halfX, halfZ);
            AddHomeSpots(kit, halfZ);
        }

        static void AddButtress(VillageKit kit, int x, int z)
        {
            int a = x * 16, c = z * 16;
            kit.Box(a - 2, 0, c - 2, a + 18, 30, c, Blocks.Cobblestone);
            kit.Box(a - 2, 0, c + 16, a + 18, 30, c + 18, Blocks.Cobblestone);
            kit.Box(a - 2, 0, c, a, 30, c + 16, Blocks.Cobblestone);
            kit.Box(a + 16, 0, c, a + 18, 30, c + 16, Blocks.Cobblestone);
        }

        void AddRoof(VillageKit kit, int halfX, int halfZ, int height, Func<int, int> rise)
        {
            kit.Roof(new VillageKit.RoofPlan
            {
                X0 = -halfX * 16 - 12, Z0 = -halfZ * 16 - 12, X1 = halfX * 16 + 28, Z1 = halfZ * 16 + 28, Y = height * 16 - 6,
                Rise = rise, Thickness = 12, Cover = Blocks.SlateTiles, Step = 4, Wall = Blocks.Planks, Inset = 12, Snow = true,
            });
        }

        void AddSmithy(VillageKit kit)
        {
            kit.Fill(-3, -1, -2, 3, -1, 2, Blocks.Cobblestone);
            kit.Fill(-3, 0, -2, -3, 2, -2, Blocks.Log);
            kit.Fill(3, 0, -2, 3, 2, -2, Blocks.Log);
            kit.Fill(-3, 0, 2, 3, 2, 2, Blocks.Cobblestone);
            kit.Fill(-3, 0, 0, -3, 2, 1, Blocks.Cobblestone);
            kit.Fill(-1, 0, 1, 0, 0, 1, Blocks.Furnace);
            kit.Fill(-1, 1, 1, 0, 1, 1, Blocks.Brick);
            kit.Chimney(0, 2, 7, Blocks.Brick);
            kit.Set(2, 0, 1, Blocks.Chest);
            kit.Roof(new VillageKit.RoofPlan
            {
                X0 = -60, Z0 = -44, X1 = 76, Z1 = 60, Y = 42, Rise = d => 4 + d * 3 / 4, Thickness = 10, Cover = Blocks.SlateTiles, Step = 4, Snow = true,
            });
            // The anvil.
            kit.Box(18, 0, -28, 30, 4, -20, Blocks.Iron);
            kit.Box(21, 4, -26, 27, 8, -22, Blocks.Iron);
            kit.Box(16, 8, -28, 32, 12, -20, Blocks.Iron);
            kit.Barrel(-2, 0, -2);
            AddSpot(kit, 1, 0, -1, SpotUse.Forge);
            AddSpot(kit, 0, 0, -4, SpotUse.Work);
        }

        static void AddBeacon(VillageKit kit)
        {
            kit.Box(-16, 0, -16, 32, 8, 32, Blocks.Cobblestone);
            kit.Box(-8, 8, -8, 24, 16, 24, Blocks.Stone);
            kit.Box(2, 16, 2, 14, 44, 14, Blocks.Cobblestone);
            kit.Box(-6, 44, -6, 22, 50, 22, Blocks.Stone);
            kit.Box(-3, 48, -3, 19, 52, 19, Blocks.Lantern);
            kit.Box(2, 52, 2, 14, 58, 14, Blocks.Lantern);
            kit.Box(5, 58, 5, 11, 64, 11, Blocks.Lantern);
        }

        static void AddLookout(VillageKit kit)
        {
            kit.Fill(-2, -1, -2, 2, -1, 2, Blocks.Cobblestone);
            foreach (Vector2Int place in VillageKit.Ring(2, 2))
            {
                bool corner = Math.Abs(place.x) == 2 && Math.Abs(place.y) == 2;
                kit.Fill(place.x, 0, place.y, place.x, 10, place.y, corner ? Blocks.Stone : Blocks.Cobblestone);
                if (corner) kit.Fill(place.x, 11, place.y, place.x, 12, place.y, Blocks.Log);
            }
            kit.Box(-40, 168, -40, 56, 176, -32, Blocks.Stone);
            kit.Box(-40, 168, 48, 56, 176, 56, Blocks.Stone);
            kit.Box(-40, 168, -32, -32, 176, 48, Blocks.Stone);
            kit.Box(48, 168, -32, 56, 176, 48, Blocks.Stone);
            kit.Fill(-1, 10, -1, 1, 10, 1, Blocks.Planks);
            kit.Fence(VillageKit.Ring(2, 2, (x, z) => Math.Abs(x) == 2 && Math.Abs(z) == 2), 11, Blocks.Log);
            kit.Roof(new VillageKit.RoofPlan
            {
                X0 = -48, Z0 = -48, X1 = 64, Z1 = 64, Y = 212, Rise = d => 4 + d * 5 / 4, Thickness = 10, Cover = Blocks.SlateTiles, Step = 4, Hipped = true, Snow = true,
            });
            kit.Door(0, 0, -2, Blocks.DarkPlanks);
            kit.Window(0, 4, -2);
            kit.Window(0, 7, -2);
            kit.Window(2, 5, 0);
            kit.StandingLamp(1, 0, 1);
            kit.HangingLamp(0, 13, 0, -2);
        }
    }
}
