using System;
using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Builds the ground, ore veins and trees of each biome. Same seed and biomes, same world.</summary>
    public sealed class TerrainGenerator
    {
        /// <summary>
        /// Ground added below everything when worlds grew from 64 to 384 blocks tall. Old saves move up by this
        /// much to fit, so changing it breaks them.
        /// </summary>
        public const int AddedDepth = 116;

        const int IronLevel = AddedDepth + 20;
        const int TreeReach = 2;

        readonly SeedNoise noise;
        readonly BiomeMap map;

        public TerrainGenerator(int seed, IReadOnlyList<Biome> biomes)
        {
            noise = new SeedNoise(seed);
            map = new BiomeMap(seed, biomes);
        }

        public void Generate(Chunk chunk, Vector2Int coord)
        {
            int originX = coord.x * Chunk.Size;
            int originZ = coord.y * Chunk.Size;

            for (int z = 0; z < Chunk.Size; z++)
            for (int x = 0; x < Chunk.Size; x++)
            {
                int wx = originX + x, wz = originZ + z;
                int ground = GroundHeight(wx, wz, out Biome biome);
                // From the top, so the chunk makes room for the whole column at once.
                for (int y = ground; y >= 0; y--)
                    chunk[x, y, z] = GroundBlock(wx, y, wz, ground, biome);
            }

            // Trees rooted just outside this chunk can still hang leaves into it.
            for (int z = -TreeReach; z < Chunk.Size + TreeReach; z++)
            for (int x = -TreeReach; x < Chunk.Size + TreeReach; x++)
            {
                int wx = originX + x, wz = originZ + z;
                if (HasTree(wx, wz, out int ground, out Biome biome)) PlaceTree(chunk, x, ground + 1, z, wx, wz, biome);
            }
        }

        /// <summary>Y of the top ground block in a column, and the biome there.</summary>
        public int GroundHeight(int x, int z, out Biome biome)
        {
            biome = map.At(x, z, out Relief relief);
            float hills = noise.Smooth(x / 48f, z / 48f, 1) * relief.Hills;
            float bumps = noise.Smooth(x / 14f, z / 14f, 2) * relief.Bumps;
            float raised = hills + bumps;
            // A float sum could round up to the next block, and then old worlds would no longer match their saved chunks.
            return Mathf.Clamp((int)Math.Floor((double)relief.Base + raised), 1, Chunk.Height - 1);
        }

        ushort GroundBlock(int x, int y, int z, int ground, Biome biome)
        {
            if (y == 0) return Blocks.Bedrock;
            if (y > ground - 4)
            {
                if (ground <= biome.ShoreLevel) return biome.Shore;
                return y == ground ? biome.Surface : biome.Soil;
            }

            // Ore comes in 2x2x2 cells, with some blocks missing so veins look ragged.
            // Counted from the old bottom, so old worlds keep their ore where it was.
            int oreY = y - AddedDepth;
            if (noise.Random01(x, oreY, z, 5) < 0.75f)
            {
                float roll = noise.Random01(x >> 1, oreY >> 1, z >> 1, 6);
                if (roll < 0.02f && y < IronLevel) return Blocks.IronOre;
                if (roll > 0.965f) return Blocks.CoalOre;
            }
            return Blocks.Stone;
        }

        bool HasTree(int x, int z, out int ground, out Biome biome)
        {
            ground = 0;
            biome = null;
            // At most one tree per 6x6 cell keeps trunks from touching.
            const int cell = 6;
            int cx = Mathf.FloorToInt(x / (float)cell), cz = Mathf.FloorToInt(z / (float)cell);
            int tx = cx * cell + 1 + (int)(noise.Random01(cx, 1, cz, 7) * 4f);
            int tz = cz * cell + 1 + (int)(noise.Random01(cx, 2, cz, 7) * 4f);
            if (x != tx || z != tz) return false;
            ground = GroundHeight(x, z, out biome);
            return ground > biome.ShoreLevel && noise.Random01(cx, 0, cz, 7) < biome.TreeChance;
        }

        void PlaceTree(Chunk chunk, int x, int y, int z, int wx, int wz, Biome biome)
        {
            int trunk = 4 + (int)(noise.Random01(wx, 0, wz, 8) * 3f);
            int top = y + trunk;

            for (int ly = top - 2; ly <= top + 1; ly++)
            {
                int radius = ly < top ? 2 : 1;
                for (int dz = -radius; dz <= radius; dz++)
                for (int dx = -radius; dx <= radius; dx++)
                {
                    bool corner = Mathf.Abs(dx) == radius && Mathf.Abs(dz) == radius;
                    if (corner && (ly > top || noise.Random01(wx + dx, ly - AddedDepth, wz + dz, 9) < 0.5f)) continue;
                    SetIfInside(chunk, x + dx, ly, z + dz, biome.Leaves, onlyAir: true);
                }
            }

            for (int i = 0; i < trunk; i++)
                SetIfInside(chunk, x, y + i, z, biome.Trunk, onlyAir: false);
        }

        static void SetIfInside(Chunk chunk, int x, int y, int z, ushort id, bool onlyAir)
        {
            if (x < 0 || z < 0 || x >= Chunk.Size || z >= Chunk.Size || y >= Chunk.Height) return;
            if (onlyAir && chunk[x, y, z] != Blocks.Air) return;
            chunk[x, y, z] = id;
        }
    }
}
