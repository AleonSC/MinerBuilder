using System;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Clay homes stacked on top of each other, with a market and a round store.</summary>
    public sealed class CanyonVillage : Village
    {
        Plot stacked, westHome, eastHome, smallHome, well, market, otherMarket, store;

        public CanyonVillage(int seed) : base(seed) { }

        protected override (ushort, ushort, ushort) Paving => (Blocks.PaleRock, Blocks.Sand, Blocks.Cobblestone);
        protected override ushort StepsOf => Blocks.PaleRock;
        protected override ushort Wares => Blocks.OrangeRock;

        protected override void Plan()
        {
            stacked = AddPlot(0, 15, 0, 9, 6, Blocks.Sand);
            westHome = AddPlot(-16, 5, 3, 4, 5, Blocks.Sand);
            eastHome = AddPlot(16, 4, 1, 4, 5, Blocks.Sand);
            smallHome = AddPlot(-13, -9, 3, 4, 4, Blocks.Sand);
            well = AddPlot(0, 0, 0, 2, 2, Blocks.PaleRock);
            market = AddPlot(8, -7, 1, 3, 2, Blocks.PaleRock);
            otherMarket = AddPlot(-3, -8, 0, 3, 2, Blocks.PaleRock);
            store = AddPlot(-17, 18, 0, 4, 4, Blocks.Sand);
            AddSquare(6);
            AddPath(0, 0, 0, 10, 3);
            AddPath(0, 0, -11, 5);
            AddPath(0, 0, 11, 4);
            AddPath(0, 0, -8, -9);
            AddPath(3, 0, 3, -26);
            AddPath(-2, 9, -16, 13);
        }

        protected override void Build()
        {
            const ushort pale = Blocks.PaleRock, orange = Blocks.OrangeRock, red = Blocks.RedRock, teal = Blocks.TealCloth;
            VillageKit kit = stacked.Kit;
            AddHome(kit, -8, -3, 8, 5, 0, 4, pale, red, -4);
            AddHome(kit, -7, 0, 2, 5, 4, 4, orange, pale, -3);
            AddHome(kit, 4, 1, 8, 5, 4, 3, pale, teal, 6);
            AddHome(kit, -6, 2, -2, 5, 8, 4, pale, red, -4);
            kit.Fill(3, 0, -3, 3, 1, -3, Blocks.Air);
            AddAwning(kit, 1, 5, 2, -3, 30, Blocks.RedCloth);
            kit.Ladder(0, -52, 0, 64);
            kit.Ladder(1, -4, 64, 128);
            kit.Pot(7, 4, -2, Blocks.RedLeaves);
            kit.Pot(-8, 4, -2, Blocks.BlossomLeaves);
            kit.Pot(3, 4, 3, Blocks.BlossomLeaves);
            kit.Pot(1, 8, 3, Blocks.RedLeaves);
            Furnish(kit.At(2, 0, 2), 6, 3);
            kit.StandingLamp(-7, 0, 4);
            AddHomeSpots(kit, 3, -4);
            // In front of the cloth that hangs over the door.
            AddSpot(kit, 3, 0, -2, SpotUse.Home);
            AddSpot(kit, 3, 0, -6, SpotUse.Work);

            kit = westHome.Kit;
            AddHome(kit, -4, -3, 4, 3, 0, 4, orange, pale, 0);
            AddHome(kit, -4, 0, 1, 3, 4, 3, pale, red, -2);
            kit.Ladder(3, -52, 0, 64);
            kit.Pot(3, 4, -2, Blocks.RedLeaves);
            AddAwning(kit, -2, 2, 2, -3, 22, teal);
            Furnish(kit, 4, 3);
            AddHomeSpots(kit, 3);

            kit = eastHome.Kit;
            AddHome(kit, -4, -3, 4, 3, 0, 4, pale, red, 1);
            AddHome(kit, 0, -1, 4, 3, 4, 3, orange, pale, 2);
            kit.Ladder(-3, -52, 0, 64);
            kit.Pot(-3, 4, 2, Blocks.BlossomLeaves);
            Furnish(kit, 4, 3);
            AddHomeSpots(kit, 3, 1);

            kit = smallHome.Kit;
            AddHome(kit, -3, -3, 3, 3, 0, 4, pale, teal, 0);
            kit.Ladder(2, -52, 0, 64);
            kit.Pot(-2, 4, 2, Blocks.RedLeaves);
            Furnish(kit, 3, 3);
            AddHomeSpots(kit, 3);

            AddStore(store.Kit);
            AddWell(well.Kit, pale, Blocks.RedCloth);
            AddStall(market, Blocks.RedCloth, Blocks.WhiteCloth, Blocks.RedRock, Blocks.Leaves, Blocks.OrangeLeaves, Blocks.Iron, Blocks.Sand);
            AddStall(otherMarket, teal, Blocks.WhiteCloth, Blocks.IronOre, Blocks.Brick, Blocks.CoalOre, Blocks.Iron, Blocks.Stone);
            AddLamp(-6, -4);
            AddLamp(7, 6);
            AddLamp(5, -14);
            AddSpot(-4, 2, SpotUse.Square);
            AddSpot(4, -2, SpotUse.Square);
            AddSpot(3, 4, SpotUse.Square);
            AddSpot(4, -20, SpotUse.Square);
        }

        /// <summary>A block of a house with a flat roof and a low wall around it. Its front is at the lowest z.</summary>
        static void AddHome(VillageKit kit, int x0, int z0, int x1, int z1, int y0, int height, ushort wall, ushort band, int door)
        {
            kit.Fill(x0, y0, z0, x1, y0 + height - 1, z1, wall);
            kit.Fill(x0 + 1, y0, z0 + 1, x1 - 1, y0 + height - 2, z1 - 1, Blocks.Air);
            int a = x0 * 16, b = z0 * 16, c = x1 * 16 + 16, d = z1 * 16 + 16, top = (y0 + height) * 16, floor = y0 * 16;
            kit.Box(a, top, b, c, top + 7, b + 5, wall);
            kit.Box(a, top, d - 5, c, top + 7, d, wall);
            kit.Box(a, top, b, a + 5, top + 7, d, wall);
            kit.Box(c - 5, top, b, c, top + 7, d, wall);
            // A painted band, and the ends of the beams that hold the roof.
            kit.Box(a - 1, top - 20, b - 1, c + 1, top - 16, b, band);
            kit.Box(c, top - 20, b, c + 1, top - 16, d, band);
            kit.Box(a - 1, top - 20, b, a, top - 16, d, band);
            for (int x = x0; x <= x1; x++) kit.Box(x * 16 + 6, top - 10, b - 7, x * 16 + 10, top - 6, b, Blocks.Log);
            for (int z = z0; z <= z1; z++) kit.Box(c, top - 10, z * 16 + 6, c + 7, top - 6, z * 16 + 10, Blocks.Log);

            kit.Fill(door, y0, z0, door, y0 + 1, z0, Blocks.Air);
            kit.Box(door * 16 - 1, floor + 32, b - 1, door * 16 + 17, floor + 36, b, Blocks.Log);
            for (int x = x0 + 1; x < x1; x += 2)
                if (Math.Abs(x - door) > 0) kit.Window(x, y0 + 1, z0);
            for (int z = z0 + 1; z < z1; z += 2)
            {
                kit.Window(x1, y0 + 1, z);
                kit.Window(x0, y0 + 1, z);
            }
        }

        /// <summary>Cloth held out over the front of a house.</summary>
        static void AddAwning(VillageKit kit, int x0, int x1, int y, int z, int length, ushort cloth)
        {
            int left = x0 * 16, right = x1 * 16 + 16, front = z * 16, top = y * 16 + 8;
            kit.Shape(left, top - length * 2 / 5 - 1, front - length, right, top + 2, front, (a, b, c) =>
            {
                int height = top - (front - c) * 2 / 5;
                return b < height || b >= height + 2 ? VillageKit.Keep : (a - left) / 6 % 2 == 0 ? cloth : Blocks.WhiteCloth;
            });
            foreach (int x in new[] { left, right - 3 }) kit.Box(x, 0, front - length, x + 3, top - length * 2 / 5, front - length + 3, Blocks.Log);
        }

        /// <summary>A round tower with a dome.</summary>
        void AddStore(VillageKit kit)
        {
            kit.Shape(-56, 0, -56, 72, 176, 72, (x, y, z) =>
            {
                float dx = x - 7.5f, dz = z - 7.5f, away = Mathf.Sqrt(dx * dx + dz * dz);
                float radius = y < 130 ? 52f - y / 16 : Mathf.Sqrt(Math.Max(0f, 44f * 44f - (y - 130f) * (y - 130f)));
                if (away > radius) return VillageKit.Keep;
                if (away < radius - 9f && y < 120) return Blocks.Air;
                if (y > 129) return Blocks.TealCloth;
                return y > 124 || y > 60 && y < 66 ? Blocks.RedRock : Blocks.PaleRock;
            });
            kit.Box(0, 0, -60, 16, 32, -30, Blocks.Air);
            kit.Box(-2, 32, -50, 18, 36, -44, Blocks.Log);
            foreach (int y in new[] { 76, 100 }) kit.Box(3, y, -60, 13, y + 12, -30, Blocks.Air);
            kit.Box(6, 172, 6, 10, 186, 10, Blocks.Log);
            kit.Set(-1, 0, 1, Blocks.Chest);
            kit.StandingLamp(1, 0, 1);
            AddSpot(kit, 0, 0, 0, SpotUse.Home);
            AddSpot(kit, 0, 0, -5, SpotUse.Work);
        }
    }
}
