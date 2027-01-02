using System;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Steep lodges around a campfire, with a saw mill and a lookout.</summary>
    public sealed class AutumnVillage : Village
    {
        Plot fire, westLodge, bigLodge, eastLodge, smallLodge, tower, sawMill, stall;

        public AutumnVillage(int seed) : base(seed) { }

        protected override (ushort, ushort, ushort) Paving => (Blocks.Dirt, Blocks.Cobblestone, Blocks.Dirt);
        protected override ushort Wares => Blocks.Shingles;

        protected override void Plan()
        {
            fire = AddPlot(0, 0, 0, 1, 1, Blocks.Dirt);
            westLodge = AddPlot(-13, 7, 3, 5, 5, Blocks.GoldenGrass);
            bigLodge = AddPlot(2, 15, 0, 6, 6, Blocks.GoldenGrass);
            eastLodge = AddPlot(15, 5, 1, 5, 5, Blocks.GoldenGrass);
            smallLodge = AddPlot(-14, -9, 3, 4, 4, Blocks.GoldenGrass);
            tower = AddPlot(-10, 20, 0, 3, 3, Blocks.GoldenGrass);
            sawMill = AddPlot(14, -9, 1, 4, 3, Blocks.GoldenGrass);
            stall = AddPlot(-7, -18, 3, 3, 2, Blocks.Cobblestone);
            AddSquare(4);
            AddPath(0, 0, -7, 7);
            AddPath(0, 0, 2, 8);
            AddPath(0, 0, 9, 5);
            AddPath(0, 0, -9, -9);
            AddPath(0, 0, 10, -9);
            AddPath(0, 0, 0, -26);
            AddPath(0, 8, -9, 16);
            AddPath(0, -18, -5, -18);
        }

        protected override void Build()
        {
            AddCampfire(fire.Kit);
            KitAt(3, 0, 1).Bench(0, 0, 0);
            KitAt(-3, 0, 1).Bench(0, 0, 0);
            KitAt(0, 3).Bench(0, 0, 0);
            AddLodge(westLodge, 4, 4, Blocks.RedCloth);
            AddLodge(bigLodge, 5, 5, Blocks.RedCloth);
            AddLodge(eastLodge, 4, 4, Blocks.TealCloth);
            AddLodge(smallLodge, 3, 3, Blocks.TealCloth);
            AddTower(tower.Kit, 9);
            AddSawMill(sawMill.Kit);
            AddStall(stall, Blocks.RedCloth, Blocks.WhiteCloth, Blocks.Log, Blocks.OrangeLeaves, Blocks.Shingles, Blocks.RedLeaves, Blocks.GoldenGrass);
            KitAt(8, -14).LogPile(0, 0, -1, 4);
            AddLamp(-5, -5);
            AddLamp(6, 8);
            AddLamp(-3, -14);
            AddSpot(2, -3, SpotUse.Square);
            AddSpot(-2, -3, SpotUse.Square);
            AddSpot(4, 2, SpotUse.Square);
            AddSpot(0, -20, SpotUse.Square);
        }

        static void AddCampfire(VillageKit kit)
        {
            for (int i = 0; i < 12; i++)
            {
                int x = (int)(7f + Mathf.Cos(i * Mathf.PI / 6f) * 13f), z = (int)(7f + Mathf.Sin(i * Mathf.PI / 6f) * 13f);
                kit.Box(x - 2, 0, z - 2, x + 3, 4, z + 3, Blocks.Cobblestone);
            }
            kit.Box(-2, 0, 5, 18, 4, 10, Blocks.Log);
            kit.Box(5, 3, -2, 10, 7, 18, Blocks.Log);
            kit.Box(4, 6, 4, 12, 13, 12, Blocks.Lantern);
            kit.Box(6, 13, 6, 10, 18, 10, Blocks.Lantern);
        }

        /// <summary>A house that is all roof, down to the ground.</summary>
        void AddLodge(Plot plot, int halfX, int halfZ, ushort door)
        {
            VillageKit kit = plot.Kit;
            kit.Fill(-halfX, -1, -halfZ, halfX, -1, halfZ, Blocks.Planks);
            // The ridge goes from front to back, so that part is turned.
            kit.At(0, 0, 0, 1).Roof(new VillageKit.RoofPlan
            {
                X0 = -halfZ * 16 - 12, Z0 = -halfX * 16 - 8, X1 = halfZ * 16 + 28, Z1 = halfX * 16 + 24, Y = 0,
                Rise = d => 4 + d * 7 / 4, Thickness = 13, Cover = Blocks.Shingles, Step = 4, Wall = Blocks.Planks, Inset = 12,
            });
            int front = -halfZ * 16, back = halfZ * 16;
            kit.Box(-halfX * 16 + 20, 48, front - 2, halfX * 16 - 4, 52, front, Blocks.Log);
            kit.Box(-halfX * 16 + 20, 48, back + 16, halfX * 16 - 4, 52, back + 18, Blocks.Log);
            kit.Door(0, 0, -halfZ, door);
            kit.Window(-2, 1, -halfZ);
            kit.Window(2, 1, -halfZ);
            kit.Window(0, 3, -halfZ);
            if (halfX > 4)
            {
                kit.Window(-1, 3, -halfZ);
                kit.Window(1, 3, -halfZ);
            }

            // Two crossed boards at the top of the front.
            int tip = 4 + (halfX * 16 + 16) * 7 / 4;
            kit.Shape(-40, tip - 20, front - 15, 56, tip + 26, front - 11, (x, y, z) =>
            {
                float across = Math.Abs(x - 7.5f), up = y - tip;
                return up > -18f && up < 22f && Math.Abs(across - Math.Abs(up) * 0.55f) < 2.4f ? Blocks.Log : VillageKit.Keep;
            });
            kit.HangingLamp(1, 1, -halfZ - 1, -2);
            kit.Set(-1, 1, halfZ - 1, Blocks.Torch);
            kit.Set(1, 0, halfZ - 1, Blocks.Chest);
            kit.Box(18, 30, back - 20, 30, tip + 14, back - 8, Blocks.Cobblestone);
            AddHomeSpots(kit, halfZ);
        }

        static void AddTower(VillageKit kit, int height)
        {
            for (int x = -2; x <= 2; x += 4)
            for (int z = -2; z <= 2; z += 4) kit.Fill(x, 0, z, x, height + 2, z, Blocks.Log);
            kit.Box(-36, height * 16 - 6, -36, 52, height * 16, 52, Blocks.Planks);
            // Crossed braces on all four sides.
            for (int y = 2; y < height - 2; y += 4)
            for (int side = 0; side < 4; side++)
            {
                int low = y * 16;
                kit.At(0, 0, 0, side).Shape(-16, low, -28, 32, low + 48, -24, (a, b, c) =>
                {
                    int along = a + 16, up = b - low;
                    return Math.Abs(along - up) < 3 || Math.Abs(48 - along - up) < 3 ? Blocks.Log : VillageKit.Keep;
                });
            }
            kit.Fence(VillageKit.Ring(2, 2, (x, z) => Math.Abs(x) == 2 && Math.Abs(z) == 2), height, Blocks.Log);
            kit.Roof(new VillageKit.RoofPlan
            {
                X0 = -46, Z0 = -46, X1 = 62, Z1 = 62, Y = (height + 2) * 16 + 8, Rise = d => 4 + d * 3 / 4, Thickness = 8, Cover = Blocks.Shingles, Step = 4, Hipped = true,
            });
            kit.Ladder(0, -47, 0, height * 16);
            kit.HangingLamp(0, height + 2, 0, -2);
        }

        void AddSawMill(VillageKit kit)
        {
            for (int x = -3; x <= 3; x += 6)
            for (int z = -2; z <= 2; z += 4) kit.Fill(x, 0, z, x, 2, z, Blocks.Log);
            kit.Roof(new VillageKit.RoofPlan
            {
                X0 = -60, Z0 = -44, X1 = 76, Z1 = 60, Y = 44, Rise = d => 4 + d * 5 / 8, Thickness = 9, Cover = Blocks.Shingles, Step = 4,
            });
            kit.LogPile(-2, 0, 0, 4);
            kit.Set(2, 0, -1, Blocks.CraftingTable);
            AddSpot(kit, 0, 0, -2, SpotUse.Forge);
            AddSpot(kit, -1, 0, -4, SpotUse.Work);
        }
    }
}
