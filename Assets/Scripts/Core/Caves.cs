using System;
using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// Decides where the ground is hollow: winding tunnels, wide caverns, ravines, and rooms with a lake of lava. Near
    /// the bottom of the world everything open is full of lava.
    /// </summary>
    public sealed class Caves
    {
        /// <summary>What a place underground holds.</summary>
        public enum Place : byte { Rock, Open, Lava }

        /// <summary>Everything open from here down is lava.</summary>
        public const int LavaLevel = 12;
        /// <summary>No lava lake is higher than this, so mineshafts never run into one.</summary>
        public const int HighestLake = 90;
        // Tunnels stop above this, so there is always a floor over the bedrock.
        internal const int Lowest = 5;
        // The noise is worked out at every fourth block and blended in between.
        const int Step = 4;
        const int Across = Chunk.Size / Step + 1;
        const int Levels = Chunk.Height / Step + 1;
        // How close the noise must be to its middle for a tunnel, where they are at their narrowest and widest.
        const float Narrow = 0.03f, Wide = 0.075f;
        const int LakeCell = 72;
        // How thick the rock around a lake is. Tunnels can't cut through it, or the lava would stand next to air.
        const float Shell = 3f;

        struct Lake
        {
            public int X, Y, Z;
            public float Radius, Height;
            /// <summary>Y of the highest lava.</summary>
            public int Surface;
        }

        /// <summary>
        /// The noise at one point. Where A and B are both near 0 is a tunnel, so tunnels follow the line where
        /// two curved surfaces cross. Width goes from 0 to 1.
        /// </summary>
        struct Sample
        {
            public float A, B, Width, Cavern;

            public static Sample Lerp(in Sample a, in Sample b, float t) => new Sample
            {
                A = a.A + (b.A - a.A) * t, B = a.B + (b.B - a.B) * t,
                Width = a.Width + (b.Width - a.Width) * t, Cavern = a.Cavern + (b.Cavern - a.Cavern) * t,
            };
        }

        readonly SeedNoise noise;
        // Null in worlds from before there were any.
        readonly Ravines ravines;
        readonly Sample[] samples = new Sample[Across * Across * Levels];
        readonly Place[] places = new Place[Chunk.Size * Chunk.Size * Chunk.Height];
        readonly List<Lake> lakes = new List<Lake>();

        public Caves(int seed, Ravines ravines = null)
        {
            this.ravines = ravines;
            noise = new SeedNoise(seed);
        }

        /// <summary>Works out a whole chunk up to some height, for <see cref="this[int,int,int]"/>.</summary>
        public void Fill(int originX, int originZ, int top)
        {
            int levels = Mathf.Min(top / Step + 2, Levels);
            for (int y = 0; y < levels; y++)
            for (int z = 0; z < Across; z++)
            for (int x = 0; x < Across; x++)
                samples[(y * Across + z) * Across + x] = SampleAt(originX + x * Step, y * Step, originZ + z * Step);

            Array.Clear(places, 0, places.Length);
            for (int y = 0; y < levels - 1; y++)
            for (int z = 0; z < Across - 1; z++)
            for (int x = 0; x < Across - 1; x++)
                FillCell(x, y, z);
            if (ravines != null) FillRavines(originX, originZ);

            FindLakes(originX, originZ, Chunk.Size);
            foreach (Lake lake in lakes)
            {
                int reach = Mathf.CeilToInt(lake.Radius + Shell), up = Mathf.CeilToInt(lake.Height + Shell);
                for (int y = lake.Y - up; y <= lake.Y + up; y++)
                for (int z = Mathf.Max(lake.Z - reach - originZ, 0); z <= Mathf.Min(lake.Z + reach - originZ, Chunk.Mask); z++)
                for (int x = Mathf.Max(lake.X - reach - originX, 0); x <= Mathf.Min(lake.X + reach - originX, Chunk.Mask); x++)
                    places[Index(x, y, z)] = InLake(lake, originX + x, y, originZ + z, places[Index(x, y, z)]);
            }
        }

        /// <summary>What is at a place in the chunk that was filled last. X and z count from its corner.</summary>
        public Place this[int x, int y, int z] => places[Index(x, y, z)];

        /// <summary>True if a place anywhere in the world is hollow, apart from lakes.</summary>
        public bool IsOpen(int x, int y, int z)
        {
            int x0 = x & -Step, y0 = y & -Step, z0 = z & -Step;
            float tx = (x - x0) / (float)Step, ty = (y - y0) / (float)Step, tz = (z - z0) / (float)Step;
            Sample Row(int dy, int dz) =>
                Sample.Lerp(SampleAt(x0, y0 + dy, z0 + dz), SampleAt(x0 + Step, y0 + dy, z0 + dz), tx);
            return y >= Lowest && (IsHollow(Sample.Lerp(
                Sample.Lerp(Row(0, 0), Row(0, Step), tz), Sample.Lerp(Row(Step, 0), Row(Step, Step), tz), ty))
                || ravines != null && ravines.IsHollow(x, y, z));
        }

        static int Index(int x, int y, int z) => (y * Chunk.Size + z) * Chunk.Size + x;

        Sample SampleAt(int x, int y, int z) => new Sample
        {
            // Squeezed in height, so tunnels are flat enough to walk along.
            A = (noise.Smooth(x / 46f, y / 27f, z / 46f, 100) - 0.5f) * 0.8f + (noise.Smooth(x / 15f, y / 11f, z / 15f, 101) - 0.5f) * 0.2f,
            B = (noise.Smooth(x / 46f, y / 27f, z / 46f, 102) - 0.5f) * 0.8f + (noise.Smooth(x / 15f, y / 11f, z / 15f, 103) - 0.5f) * 0.2f,
            Width = noise.Smooth(x / 60f, y / 40f, z / 60f, 104),
            Cavern = noise.Smooth(x / 38f, y / 20f, z / 38f, 105) * 0.85f + noise.Smooth(x / 12f, y / 9f, z / 12f, 106) * 0.15f
                // Caverns get rarer and smaller towards the surface.
                - Mathf.Max(0f, y - 70f) * 0.0025f,
        };

        static bool IsHollow(in Sample at)
        {
            if (at.Cavern > 0.8f) return true;
            float width = Mathf.Lerp(Narrow, Wide, at.Width);
            return at.A * at.A + at.B * at.B < width * width;
        }

        /// <summary>Blends the noise between eight points.</summary>
        void FillCell(int cellX, int cellY, int cellZ)
        {
            int first = (cellY * Across + cellZ) * Across + cellX;
            // Most of the ground is solid, which shows at its corners already.
            float cavern = 0f, lowA = 1f, highA = -1f, lowB = 1f, highB = -1f;
            for (int i = 0; i < 8; i++)
            {
                ref Sample corner = ref samples[first + (i & 1) + (i >> 1 & 1) * Across + (i >> 2) * Across * Across];
                cavern = Mathf.Max(cavern, corner.Cavern);
                lowA = Mathf.Min(lowA, corner.A);
                highA = Mathf.Max(highA, corner.A);
                lowB = Mathf.Min(lowB, corner.B);
                highB = Mathf.Max(highB, corner.B);
            }
            if (cavern <= 0.8f && (lowA > Wide || highA < -Wide || lowB > Wide || highB < -Wide)) return;

            for (int z = 0; z < Step; z++)
            for (int x = 0; x < Step; x++)
            {
                float tx = x / (float)Step, tz = z / (float)Step;
                Sample Blend(int at) => Sample.Lerp(Sample.Lerp(samples[at], samples[at + 1], tx),
                    Sample.Lerp(samples[at + Across], samples[at + Across + 1], tx), tz);
                Sample low = Blend(first), high = Blend(first + Across * Across);
                for (int i = 0; i < Step; i++)
                {
                    int y = cellY * Step + i;
                    if (y < Lowest || !IsHollow(Sample.Lerp(low, high, i / (float)Step))) continue;
                    places[Index(cellX * Step + x, y, cellZ * Step + z)] = y <= LavaLevel ? Place.Lava : Place.Open;
                }
            }
        }

        /// <summary>Lakes come after this, so the rock around them also holds their lava back from a ravine.</summary>
        void FillRavines(int originX, int originZ)
        {
            for (int z = 0; z < Chunk.Size; z++)
            for (int x = 0; x < Chunk.Size; x++)
                foreach (Ravines.Slice slice in ravines.At(originX + x, originZ + z))
                    for (int y = slice.Floor; y <= Mathf.Min(slice.Highest, Chunk.Height - 1); y++)
                        if (ravines.IsHollow(slice, y)) places[Index(x, y, z)] = y <= LavaLevel ? Place.Lava : Place.Open;
        }

        // Lakes

        /// <summary>Lists the lava lakes that reach into a square.</summary>
        void FindLakes(int fromX, int fromZ, int size)
        {
            lakes.Clear();
            const int reach = 21;
            for (int cz = CellOf(fromZ - reach); cz <= CellOf(fromZ + size + reach); cz++)
            for (int cx = CellOf(fromX - reach); cx <= CellOf(fromX + size + reach); cx++)
            {
                float roll = noise.Random01(cx, 0, cz, 107);
                if (roll > 0.8f) continue;
                var lake = new Lake
                {
                    X = Mathf.FloorToInt((cx + 0.3f + noise.Random01(cx, 1, cz, 107) * 0.4f) * LakeCell),
                    Z = Mathf.FloorToInt((cz + 0.3f + noise.Random01(cx, 2, cz, 107) * 0.4f) * LakeCell),
                    Y = 30 + (int)(noise.Random01(cx, 3, cz, 107) * 58f),
                    Radius = 11f + noise.Random01(cx, 4, cz, 107) * 7f,
                    Height = 7f + noise.Random01(cx, 5, cz, 107) * 3f,
                };
                lake.Surface = lake.Y - 3;
                lakes.Add(lake);
            }
        }

        static int CellOf(int position) => Mathf.FloorToInt(position / (float)LakeCell);

        /// <summary>What a lake makes of a place near it.</summary>
        Place InLake(in Lake lake, int x, int y, int z, Place before)
        {
            float dx = x - lake.X, dy = y - lake.Y, dz = z - lake.Z;
            float away = dx * dx + dz * dz, outer = lake.Radius + Shell, tall = lake.Height + Shell;
            if (away / (outer * outer) + dy * dy / (tall * tall) > 1f) return before;
            bool inside = away / (lake.Radius * lake.Radius) + dy * dy / (lake.Height * lake.Height)
                + noise.Smooth(x / 6f, y / 5f, z / 6f, 108) * 0.35f < 1f;
            if (inside) return y <= lake.Surface ? Place.Lava : Place.Open;
            return y <= lake.Surface ? Place.Rock : before;
        }
    }
}
