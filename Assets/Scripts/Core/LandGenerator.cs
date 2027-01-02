using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Makes untouched chunks from a seed. Same seed, same world.</summary>
    public abstract class LandGenerator
    {
        /// <summary>Made by <see cref="TerrainGenerator"/> from the world's list of biomes.</summary>
        public const byte Biomes = 1;
        /// <summary>Made by <see cref="Landscape"/>, with solid ground.</summary>
        public const byte Regions = 2;
        /// <summary>The same land with caves, mineshafts and lava in it.</summary>
        public const byte HollowRegions = 3;
        /// <summary>The same again with bigger mines, and some far below without stairs.</summary>
        public const byte SprawlingMines = 4;
        /// <summary>The same again with tall grass standing on it from the start.</summary>
        public const byte TallGrass = 5;
        /// <summary>The same again with ravines.</summary>
        public const byte SplitGround = 6;
        /// <summary>The same again with a village in each region that has room for one.</summary>
        public const byte Villages = 7;
        /// <summary>The same again with chiselled wood holding up the mines.</summary>
        public const byte ChiselledMines = 8;
        /// <summary>What new worlds get. Worlds remember theirs, because only changed chunks are saved.</summary>
        public const byte Latest = ChiselledMines;

        const int IronLevel = TerrainGenerator.AddedDepth + 20;

        readonly SeedNoise noise;

        protected LandGenerator(int seed)
        {
            noise = new SeedNoise(seed);
        }

        public static LandGenerator Create(byte land, int seed, IReadOnlyList<Biome> biomes) =>
            land == Biomes ? (LandGenerator)new TerrainGenerator(seed, biomes) : new Landscape(seed, land);

        public abstract void Generate(Chunk chunk, Vector2Int coord);

        /// <summary>What the region or biome of a column is called, for the player to read.</summary>
        public abstract string PlaceName(int x, int z);

        /// <summary>Stone or ore.</summary>
        protected ushort Underground(int x, int y, int z)
        {
            // Ore comes in 2x2x2 cells, with some blocks missing so veins look ragged.
            // Counted from the old bottom, so old worlds keep their ore where it was.
            int oreY = y - TerrainGenerator.AddedDepth;
            if (Random01(x, oreY, z, 5) < 0.75f)
            {
                float roll = Random01(x >> 1, oreY >> 1, z >> 1, 6);
                if (roll < 0.02f && y < IronLevel) return Blocks.IronOre;
                if (roll > 0.965f) return Blocks.CoalOre;
            }
            return Blocks.Stone;
        }

        protected static void SetIfInside(Chunk chunk, int x, int y, int z, ushort id, bool onlyAir)
        {
            if (x < 0 || z < 0 || x >= Chunk.Size || z >= Chunk.Size || y >= Chunk.Height) return;
            if (onlyAir && chunk[x, y, z] != Blocks.Air) return;
            chunk[x, y, z] = id;
        }

        /// <summary>Smooth noise from 0 to 1.</summary>
        protected float Noise(float x, float z, int salt) => noise.Smooth(x, z, salt);

        /// <summary>A fixed random number from 0 up to 1 for each position.</summary>
        protected float Random01(int x, int y, int z, int salt) => noise.Random01(x, y, z, salt);
    }
}
