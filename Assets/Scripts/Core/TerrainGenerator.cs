using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Makes untouched chunks from a seed. Same seed, same world.</summary>
    public abstract class TerrainGenerator
    {
        /// <summary>The terrain new worlds get. Worlds remember theirs, because only changed chunks are saved.</summary>
        public const byte Latest = 2;
        /// <summary>The terrain of worlds from before they remembered it.</summary>
        public const byte Classic = 1;

        /// <summary>
        /// Ground added below everything when worlds grew from 64 to 384 blocks tall. Old saves move up by this
        /// much to fit, so changing it breaks them.
        /// </summary>
        public const int AddedDepth = 116;

        const int IronLevel = AddedDepth + 20;

        readonly int seed;

        protected TerrainGenerator(int seed)
        {
            this.seed = seed;
        }

        public static TerrainGenerator Create(byte terrain, int seed) =>
            terrain == Classic ? (TerrainGenerator)new ClassicTerrain(seed) : new Landscape(seed);

        public abstract void Generate(Chunk chunk, Vector2Int coord);

        /// <summary>Stone or ore.</summary>
        protected ushort Underground(int x, int y, int z)
        {
            // Ore comes in 2x2x2 cells, with some blocks missing so veins look ragged.
            // Counted from the old bottom, so old worlds keep their ore where it was.
            int oreY = y - AddedDepth;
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
        protected float Noise(float x, float z, int salt)
        {
            int x0 = Mathf.FloorToInt(x), z0 = Mathf.FloorToInt(z);
            float tx = x - x0, tz = z - z0;
            tx = tx * tx * (3f - 2f * tx);
            tz = tz * tz * (3f - 2f * tz);
            float near = Mathf.Lerp(Random01(x0, 0, z0, salt), Random01(x0 + 1, 0, z0, salt), tx);
            float far = Mathf.Lerp(Random01(x0, 0, z0 + 1, salt), Random01(x0 + 1, 0, z0 + 1, salt), tx);
            return Mathf.Lerp(near, far, tz);
        }

        /// <summary>A fixed random number from 0 up to 1 for each position.</summary>
        protected float Random01(int x, int y, int z, int salt)
        {
            unchecked
            {
                uint h = (uint)(seed + salt * 1013);
                h = (h ^ (uint)x) * 0x9E3779B1u; h ^= h >> 15;
                h = (h ^ (uint)y) * 0x85EBCA77u; h ^= h >> 13;
                h = (h ^ (uint)z) * 0xC2B2AE3Du; h ^= h >> 16;
                h *= 0x27D4EB2Fu; h ^= h >> 15;
                return (h >> 8) / 16777216f;
            }
        }
    }
}
