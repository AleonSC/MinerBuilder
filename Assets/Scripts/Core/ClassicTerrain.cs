using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// The first terrain: the same hills everywhere, with beaches in the low spots. Worlds that were started
    /// with it keep it, so don't change what it makes.
    /// </summary>
    public sealed class ClassicTerrain : TerrainGenerator
    {
        const int LowestGround = AddedDepth + 12;
        const int SandLevel = LowestGround + 7;
        const int TreeReach = 2;

        public ClassicTerrain(int seed) : base(seed) { }

        public override void Generate(Chunk chunk, Vector2Int coord)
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

            return Underground(x, y, z);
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
    }
}
