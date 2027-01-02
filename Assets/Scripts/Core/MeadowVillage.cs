using System;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Thatched cottages around a well, with fields and a windmill.</summary>
    public sealed class MeadowVillage : Village
    {
        Plot well, westCottage, tallCottage, eastCottage, smallCottage, mill, stall, bigField, smallField;

        public MeadowVillage(int seed) : base(seed) { }

        protected override (ushort, ushort, ushort) Paving => (Blocks.Cobblestone, Blocks.Dirt, Blocks.Cobblestone);
        protected override ushort Wares => Blocks.Thatch;

        protected override void Plan()
        {
            well = AddPlot(0, 0, 0, 2, 2, Blocks.Cobblestone);
            westCottage = AddPlot(-15, 5, 3, 5, 4, Blocks.Grass);
            tallCottage = AddPlot(0, 15, 0, 6, 5, Blocks.Grass);
            eastCottage = AddPlot(15, 4, 1, 5, 4, Blocks.Grass);
            mill = AddPlot(19, 20, 0, 6, 6, Blocks.Grass);
            smallCottage = AddPlot(-13, -11, 3, 4, 4, Blocks.Grass);
            stall = AddPlot(8, -6, 1, 3, 2, Blocks.Cobblestone);
            bigField = AddPlot(-20, 20, 0, 6, 5, Blocks.Grass);
            smallField = AddPlot(19, -12, 0, 5, 4, Blocks.Grass);
            AddSquare(5);
            AddPath(0, 0, -10, 5);
            AddPath(0, 0, 0, 10);
            AddPath(0, 0, 11, 4);
            AddPath(0, 0, -9, -11);
            AddPath(2, 8, 18, 13);
            AddPath(0, -2, 1, -26);
            AddPath(-3, 12, -19, 14);
            AddPath(8, -5, 18, -7);
        }

        protected override void Build()
        {
            AddWell(well.Kit, Blocks.Cobblestone, Blocks.Thatch);
            AddCottage(westCottage, 4, 3, Blocks.RedLeaves, Blocks.TealCloth);
            AddCottage(tallCottage, 5, 3, Blocks.BlossomLeaves, Blocks.RedCloth, tall: true);
            AddCottage(eastCottage, 4, 3, Blocks.OrangeLeaves, Blocks.RedCloth);
            AddCottage(smallCottage, 3, 3, Blocks.BlossomLeaves, Blocks.TealCloth);
            AddWindmill(mill.Kit);
            AddStall(stall, Blocks.RedCloth, Blocks.WhiteCloth, Blocks.RedLeaves, Blocks.GoldenGrass, Blocks.OrangeLeaves, Blocks.Leaves, Blocks.Snow);
            AddField(bigField, 6, 4, 5);
            AddField(smallField, 5, 3, 4);
            AddScarecrow(bigField.Kit.At(4, 0, 2));
            AddLamp(-6, -4);
            AddLamp(6, 3);
            AddLamp(3, -14);
            AddSpot(-4, -1, SpotUse.Square);
            AddSpot(3, 3, SpotUse.Square);
            AddSpot(-2, -4, SpotUse.Square);
            AddSpot(1, -20, SpotUse.Square);
        }

        void AddCottage(Plot plot, int halfX, int halfZ, ushort flower, ushort shutter, bool tall = false)
        {
            VillageKit kit = plot.Kit;
            int height = tall ? 6 : 3;
            AddWalls(kit, halfX, halfZ, height, Blocks.Plaster, Blocks.Cobblestone, Blocks.Log);
            AddBeams(kit, halfX, halfZ, height);
            if (tall)
            {
                kit.Box(-halfX * 16 - 2, 48, -halfZ * 16 - 2, halfX * 16 + 18, 52, -halfZ * 16, Blocks.Log);
                kit.Box(-halfX * 16 - 2, 48, halfZ * 16 + 16, halfX * 16 + 18, 52, halfZ * 16 + 18, Blocks.Log);
                kit.Fill(-halfX + 1, 3, -halfZ + 1, halfX - 1, 3, halfZ - 1, Blocks.Planks);
            }
            kit.Roof(new VillageKit.RoofPlan
            {
                X0 = -halfX * 16 - 10, Z0 = -halfZ * 16 - 10, X1 = halfX * 16 + 26, Z1 = halfZ * 16 + 26, Y = height * 16 - 8,
                Rise = d => 4 + d * 5 / 4, Thickness = 12, Cover = Blocks.Thatch, Step = 4, Wall = Blocks.Plaster, Inset = 10,
            });
            kit.Door(0, 0, -halfZ, Blocks.DarkPlanks);
            for (int side = -1; side <= 1; side += 2)
            {
                int x = side * (halfX > 3 ? halfX - 2 : halfX - 1);
                for (int y = 1; y < height; y += 3)
                {
                    kit.Window(x, y, -halfZ);
                    kit.Trim(x, y, -halfZ, false, -1, shutter, flower);
                    kit.Window(side * halfX, y, 0);
                    kit.Trim(side * halfX, y, 0, true, side, shutter, y == 1 ? flower : Blocks.Air);
                }
            }
            if (tall) kit.Window(0, 4, -halfZ);
            kit.Window(0, 1, halfZ);
            kit.Chimney(halfX - 1, 1, height + halfZ + 2, Blocks.Cobblestone);
            Furnish(kit, halfX, halfZ);
            kit.HangingLamp(1, 1, -halfZ - 1, -2);
            AddHomeSpots(kit, halfZ);
        }

        /// <summary>Thin beams around the bottom and the top of the walls.</summary>
        static void AddBeams(VillageKit kit, int halfX, int halfZ, int height)
        {
            int a = halfX * 16, b = halfZ * 16;
            foreach (int y in new[] { 16, height * 16 - 4 })
            {
                // The lower one stops at the door.
                if (y == 16)
                {
                    kit.Box(-a, y, -b - 2, -3, y + 4, -b, Blocks.Log);
                    kit.Box(19, y, -b - 2, a + 16, y + 4, -b, Blocks.Log);
                }
                else kit.Box(-a, y, -b - 2, a + 16, y + 4, -b, Blocks.Log);
                kit.Box(-a, y, b + 16, a + 16, y + 4, b + 18, Blocks.Log);
                kit.Box(-a - 2, y, -b, -a, y + 4, b + 16, Blocks.Log);
                kit.Box(a + 16, y, -b, a + 18, y + 4, b + 16, Blocks.Log);
            }
        }

        static void AddScarecrow(VillageKit kit)
        {
            kit.Box(7, 0, 7, 9, 26, 9, Blocks.Log);
            kit.Box(-4, 17, 7, 20, 19, 9, Blocks.Log);
            kit.Box(4, 10, 5, 12, 20, 11, Blocks.RedCloth);
            kit.Box(4, 21, 4, 12, 28, 12, Blocks.Thatch);
            kit.Box(1, 28, 1, 15, 29, 15, Blocks.Planks);
            kit.Box(4, 29, 4, 12, 32, 12, Blocks.Planks);
            kit.Box(5, 24, 3, 7, 26, 4, Blocks.DarkPlanks);
            kit.Box(9, 24, 3, 11, 26, 4, Blocks.DarkPlanks);
        }

        void AddWindmill(VillageKit kit)
        {
            const int top = 11 * 16;
            // Eight sides, getting narrower further up.
            bool IsInside(float x, float z, float radius) => Math.Abs(x) < radius && Math.Abs(z) < radius && Math.Abs(x) + Math.Abs(z) < radius * 1.42f;
            kit.Shape(-64, 0, -64, 80, top, 80, (x, y, z) =>
            {
                float radius = Mathf.Round(62f - y * 20f / top), dx = x - 7.5f, dz = z - 7.5f;
                if (!IsInside(dx, dz, radius)) return VillageKit.Keep;
                if (IsInside(dx, dz, radius - 12f)) return Blocks.Air;
                return y < 40 ? Blocks.Cobblestone : y % 64 > 58 ? Blocks.Log : Blocks.Plaster;
            });
            kit.Shape(-72, top - 2, -72, 88, top + 70, 88, (x, y, z) =>
                IsInside(x - 7.5f, z - 7.5f, 52f - (y - top + 2) / 5 * 4.1f) ? Blocks.Thatch : VillageKit.Keep);

            // The wall is thick at the bottom, so the way in goes through two blocks.
            kit.Box(0, 0, -64, 16, 34, -40, Blocks.Air);
            kit.Box(-4, 0, -58, 0, 38, -46, Blocks.Log);
            kit.Box(16, 0, -58, 20, 38, -46, Blocks.Log);
            kit.Box(0, 34, -58, 16, 38, -46, Blocks.Log);
            foreach (int y in new[] { 70, 120 })
            {
                kit.Box(0, y, -64, 16, y + 18, -30, Blocks.Air);
                kit.Box(-2, y - 2, -56, 18, y, -40, Blocks.Planks);
                kit.Box(7, y, -52, 9, y + 18, -50, Blocks.Planks);
                kit.Box(0, y + 8, -52, 16, y + 10, -50, Blocks.Planks);
            }

            const int hub = top - 12;
            kit.Box(3, hub - 5, -74, 13, hub + 5, -36, Blocks.Log);
            float cos = Mathf.Cos(0.32f), sin = Mathf.Sin(0.32f);
            kit.Shape(-100, hub - 108, -72, 116, hub + 108, -67, (x, y, z) =>
            {
                float across = x - 7.5f, up = y - hub + 0.5f;
                float along = across * cos + up * sin, beside = up * cos - across * sin;
                for (int sail = 0; sail < 4; sail++)
                {
                    if (along > 0f && along < 102f && Math.Abs(beside) < 2.2f) return Blocks.Log;
                    if (z < -69 && along > 22f && along < 100f && beside > 2f && beside < 20f)
                    {
                        if ((int)along % 13 < 2 || beside > 18f) return Blocks.Planks;
                        if (z == -70) return Blocks.WhiteCloth;
                    }
                    (along, beside) = (beside, -along);
                }
                return VillageKit.Keep;
            });
            kit.Set(-1, 0, 1, Blocks.Chest);
            kit.StandingLamp(1, 0, 1);
            AddSpot(kit, 0, 0, -5, SpotUse.Work);
        }
    }
}
