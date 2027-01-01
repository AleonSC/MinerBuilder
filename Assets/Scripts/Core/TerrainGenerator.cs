using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Hills, beaches in the low spots, ore veins and trees. Same seed, same world.</summary>
    public sealed class TerrainGenerator
    {
        /// <summary>
        /// Ground added below everything when worlds grew from 64 to 384 blocks tall. Old saves move up by this
        /// much to fit, so changing it breaks them.
        /// </summary>
        public const int AddedDepth = 116;

        const int LowestGround = AddedDepth + 12;
        const int SandLevel = LowestGround + 7;
        const int IronLevel = LowestGround + 8;
        const int TreeReach = 2;

        readonly int seed;

        public TerrainGenerator(int seed)
        {
            this.seed = seed;
        }

        public void Generate(Chunk chunk, Vector2Int coord)
        {
            int originX = coord.x * Chunk.Size;
            int originZ = coord.y * Chunk.Size;

            for (int z = 0; z < Chunk.Size; z++)
            for (int x = 0; x < Chunk.Size; x++)
            {
                int wx = originX + x, wz = originZ + z;
                int ground = GroundHeight(wx, wz);
                // From the top, so the chunk makes room for the whole column at once.
                for (int y = ground; y >= 0; y--)
                    chunk[x, y, z] = GroundBlock(wx, y, wz, ground);
            }

            // Trees rooted just outside this chunk can still hang leaves into it.
            for (int z = -TreeReach; z < Chunk.Size + TreeReach; z++)
            for (int x = -TreeReach; x < Chunk.Size + TreeReach; x++)
            {
                int wx = originX + x, wz = originZ + z;
                if (HasTree(wx, wz)) PlaceTree(chunk, x, GroundHeight(wx, wz) + 1, z, wx, wz);
            }
        }

        /// <summary>Y of the top ground block in a column.</summary>
        public int GroundHeight(int x, int z)
        {
            float hills = Noise(x / 48f, z / 48f, 1) * 18f;
            float bumps = Noise(x / 14f, z / 14f, 2) * 5f;
            return LowestGround + Mathf.FloorToInt(hills + bumps);
        }

        ushort GroundBlock(int x, int y, int z, int ground)
        {
            if (y == 0) return Blocks.Bedrock;
            if (y > ground - 4)
            {
                if (ground <= SandLevel) return Blocks.Sand;
                return y == ground ? Blocks.Grass : Blocks.Dirt;
            }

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

        bool HasTree(int x, int z)
        {
            // At most one tree per 6x6 cell keeps trunks from touching.
            const int cell = 6;
            int cx = Mathf.FloorToInt(x / (float)cell), cz = Mathf.FloorToInt(z / (float)cell);
            if (Random01(cx, 0, cz, 7) > 0.35f) return false;
            int tx = cx * cell + 1 + (int)(Random01(cx, 1, cz, 7) * 4f);
            int tz = cz * cell + 1 + (int)(Random01(cx, 2, cz, 7) * 4f);
            return x == tx && z == tz && GroundHeight(x, z) > SandLevel;
        }

        void PlaceTree(Chunk chunk, int x, int y, int z, int wx, int wz)
        {
            int trunk = 4 + (int)(Random01(wx, 0, wz, 8) * 3f);
            int top = y + trunk;

            for (int ly = top - 2; ly <= top + 1; ly++)
            {
                int radius = ly < top ? 2 : 1;
                for (int dz = -radius; dz <= radius; dz++)
                for (int dx = -radius; dx <= radius; dx++)
                {
                    bool corner = Mathf.Abs(dx) == radius && Mathf.Abs(dz) == radius;
                    if (corner && (ly > top || Random01(wx + dx, ly - AddedDepth, wz + dz, 9) < 0.5f)) continue;
                    SetIfInside(chunk, x + dx, ly, z + dz, Blocks.Leaves, onlyAir: true);
                }
            }

            for (int i = 0; i < trunk; i++)
                SetIfInside(chunk, x, y + i, z, Blocks.Log, onlyAir: false);
        }

        static void SetIfInside(Chunk chunk, int x, int y, int z, ushort id, bool onlyAir)
        {
            if (x < 0 || z < 0 || x >= Chunk.Size || z >= Chunk.Size || y >= Chunk.Height) return;
            if (onlyAir && chunk[x, y, z] != Blocks.Air) return;
            chunk[x, y, z] = id;
        }

        /// <summary>Smooth noise from 0 to 1.</summary>
        float Noise(float x, float z, int salt)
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
        float Random01(int x, int y, int z, int salt)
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
