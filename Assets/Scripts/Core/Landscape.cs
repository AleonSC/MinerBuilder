using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>A large area with its own ground, trees and colours.</summary>
    public enum Region { Meadow, Blossom, Autumn, Peaks, Canyon }

    /// <summary>
    /// Large regions, each a few minutes' walk across: flower meadows, blossom valleys, autumn forests,
    /// snowy peaks and red canyons. Every world starts in a meadow with the other four around it.
    /// </summary>
    public sealed class Landscape : TerrainGenerator
    {
        public const int RegionSize = 384;
        const int RegionCount = 5;
        // How much further the next region may be while it still shapes the hills here.
        const float Blend = 90f;
        // How far a tree's leaves and fallen petals get from its trunk.
        const int TreeReach = 7;
        // Cliffs are found by comparing neighbours, which takes one more column.
        const int Margin = TreeReach + 1;
        const int MapSize = Chunk.Size + Margin * 2;
        const int TreeCell = 7;
        const int CanyonFloor = 18;

        // Rock layers of the canyon from the bottom up, repeating.
        static readonly ushort[] Layers =
        {
            Blocks.RedRock, Blocks.RedRock, Blocks.OrangeRock, Blocks.RedRock, Blocks.PaleRock, Blocks.OrangeRock, Blocks.OrangeRock,
            Blocks.RedRock, Blocks.RedRock, Blocks.RedRock, Blocks.PaleRock, Blocks.RedRock, Blocks.OrangeRock,
        };

        struct Column
        {
            public int Ground;
            public Region Region;
        }

        struct Tree
        {
            /// <summary>The lowest trunk block. X and z count from the chunk's corner.</summary>
            public int X, Y, Z;
            public int WorldX, WorldZ;
            public Region Region;
        }

        readonly Region[] order = { Region.Meadow, Region.Blossom, Region.Autumn, Region.Peaks, Region.Canyon };
        readonly Column[] map = new Column[MapSize * MapSize];
        readonly List<Tree> trees = new List<Tree>();
        readonly float[] distances = new float[9];
        readonly float[] weights = new float[RegionCount];

        public Landscape(int seed) : base(seed)
        {
            // The meadow stays first, so that is where the player starts.
            for (int i = RegionCount - 1; i > 1; i--)
            {
                int other = 1 + (int)(Random01(i, 0, 0, 20) * i);
                (order[i], order[other]) = (order[other], order[i]);
            }
        }

        /// <summary>The region a column belongs to.</summary>
        public Region RegionAt(int x, int z) => ColumnAt(x, z).Region;

        public override void Generate(Chunk chunk, Vector2Int coord)
        {
            int originX = coord.x * Chunk.Size;
            int originZ = coord.y * Chunk.Size;
            for (int z = 0; z < MapSize; z++)
            for (int x = 0; x < MapSize; x++)
                map[z * MapSize + x] = ColumnAt(originX + x - Margin, originZ + z - Margin);

            FindTrees(originX, originZ);
            for (int z = 0; z < Chunk.Size; z++)
            for (int x = 0; x < Chunk.Size; x++)
                FillColumn(chunk, x, z, originX + x, originZ + z);
            foreach (Tree tree in trees) PlaceTree(chunk, tree);
        }

        // Ground

        ref Column Map(int x, int z) => ref map[(z + Margin) * MapSize + x + Margin];

        Column ColumnAt(int x, int z)
        {
            // Bending the grid makes the borders wind.
            float px = (x + (Hills(x, z, 110f, 21) - 0.5f) * 190f) / RegionSize;
            float pz = (z + (Hills(x, z, 110f, 24) - 0.5f) * 190f) / RegionSize;
            int cellX = Mathf.RoundToInt(px), cellZ = Mathf.RoundToInt(pz);

            float nearest = float.MaxValue, nearestRagged = float.MaxValue;
            var column = new Column();
            for (int i = 0; i < 9; i++)
            {
                int cx = cellX + i % 3 - 1, cz = cellZ + i / 3 - 1;
                float dx = px - cx, dz = pz - cz;
                // The start keeps its place, so the player is always well inside it.
                if (cx != 0 || cz != 0)
                {
                    dx -= (Random01(cx, 0, cz, 27) - 0.5f) * 0.5f;
                    dz -= (Random01(cx, 1, cz, 27) - 0.5f) * 0.5f;
                }
                float distance = Mathf.Sqrt(dx * dx + dz * dz) * RegionSize;
                distances[i] = distance;
                nearest = Mathf.Min(nearest, distance);

                // Mixes the ground of two regions where they meet.
                float ragged = distance + Random01(x, i, z, 28) * 14f;
                if (ragged >= nearestRagged) continue;
                nearestRagged = ragged;
                column.Region = RegionOf(cx, cz);
            }

            for (int i = 0; i < RegionCount; i++) weights[i] = 0f;
            for (int i = 0; i < 9; i++)
            {
                float weight = 1f - (distances[i] - nearest) / Blend;
                if (weight > 0f) weights[(int)RegionOf(cellX + i % 3 - 1, cellZ + i / 3 - 1)] += weight * weight;
            }

            float height = 0f, total = 0f;
            for (int i = 0; i < RegionCount; i++)
            {
                if (weights[i] == 0f) continue;
                height += weights[i] * Height((Region)i, x, z);
                total += weights[i];
            }
            column.Ground = Mathf.Clamp(Mathf.FloorToInt(height / total), 4, Chunk.Height - 4);
            return column;
        }

        // Numbered this way, a cell and the four next to it are always five different regions.
        Region RegionOf(int cellX, int cellZ)
        {
            int index = (cellX + cellZ * 2) % RegionCount;
            return order[index < 0 ? index + RegionCount : index];
        }

        float Height(Region region, int x, int z)
        {
            switch (region)
            {
                case Region.Blossom:
                {
                    // A winding valley between round hills.
                    float side = Mathf.Abs(Hills(x, z, 130f, 30) * 2f - 1f);
                    return 19f + Smooth(0.02f, 0.5f, side) * 20f + Noise(x / 24f, z / 24f, 33) * 4f;
                }
                case Region.Autumn:
                    return 20f + Hills(x, z, 75f, 34) * 16f;
                case Region.Peaks:
                {
                    // Sharp where the noise crosses its middle, which makes long ridges.
                    float ridge = 1f - Mathf.Abs(Hills(x, z, 120f, 37) * 2f - 1f);
                    float crags = Noise(x / 11f, z / 11f, 40) * 5f;
                    return 20f + Mathf.Pow(ridge, 2.2f) * 34f + crags * ridge;
                }
                case Region.Canyon:
                {
                    // Two steps up from a flat floor make mesas with a ledge.
                    float rise = Hills(x, z, 80f, 41);
                    return CanyonFloor - 2f + Noise(x / 20f, z / 20f, 44) * 3f
                        + Smooth(0.44f, 0.47f, rise) * 12f + Smooth(0.56f, 0.59f, rise) * 11f;
                }
                default:
                    return 21f + Hills(x, z, 100f, 45) * 13f;
            }
        }

        void FillColumn(Chunk chunk, int x, int z, int wx, int wz)
        {
            Column column = Map(x, z);
            int ground = column.Ground;
            ushort top = Blocks.Grass, below = Blocks.Dirt;
            int soil = 4;
            switch (column.Region)
            {
                case Region.Meadow:
                    top = MeadowGround(wx, wz);
                    break;
                case Region.Blossom:
                    if (HasPetals(x, z, wx, wz)) top = Blocks.PetalGrass;
                    break;
                case Region.Autumn:
                    top = Blocks.GoldenGrass;
                    break;
                case Region.Peaks:
                    if (IsCliff(x, z)) soil = 0;
                    else if (ground > 36 + Noise(wx / 9f, wz / 9f, 50) * 7f) top = below = Blocks.Snow;
                    break;
                case Region.Canyon:
                    top = below = Blocks.Sand;
                    if (ground > CanyonFloor + 2 || IsCliff(x, z)) soil = 0;
                    break;
            }

            int bend = column.Region == Region.Canyon ? (int)(Noise(wx / 40f, wz / 40f, 51) * 4f) : 0;
            chunk[x, 0, z] = Blocks.Bedrock;
            for (int y = 1; y <= ground; y++)
            {
                if (y > ground - soil) chunk[x, y, z] = y == ground ? top : below;
                else if (column.Region == Region.Canyon && y > CanyonFloor - 6) chunk[x, y, z] = Layers[(y + bend) % Layers.Length];
                else chunk[x, y, z] = Underground(wx, y, wz);
            }
        }

        ushort MeadowGround(int x, int z)
        {
            float roll = Random01(x, 0, z, 52);
            if (roll < 0.85f && Hills(x, z, 50f, 61) > 0.57f) return Blocks.LavenderGrass;
            if (roll < 0.6f && Hills(x, z, 34f, 64) > 0.5f) return Blocks.DaisyGrass;
            return Blocks.Grass;
        }

        bool HasPetals(int x, int z, int wx, int wz)
        {
            foreach (Tree tree in trees)
            {
                if (tree.Region != Region.Blossom) continue;
                float dx = tree.X - x, dz = tree.Z - z;
                float near = 1f - Mathf.Sqrt(dx * dx + dz * dz) / TreeReach;
                if (Random01(wx, 0, wz, 55) < near * 1.5f) return true;
            }
            return false;
        }

        bool IsCliff(int x, int z)
        {
            int low = Map(x, z).Ground - 3;
            return Map(x - 1, z).Ground <= low || Map(x + 1, z).Ground <= low || Map(x, z - 1).Ground <= low || Map(x, z + 1).Ground <= low;
        }

        // Trees

        /// <summary>Lists every tree that can reach into the chunk, always in the same order for neighbouring chunks.</summary>
        void FindTrees(int originX, int originZ)
        {
            trees.Clear();
            int firstX = CellOf(originX - TreeReach), lastX = CellOf(originX + Chunk.Size - 1 + TreeReach);
            int firstZ = CellOf(originZ - TreeReach), lastZ = CellOf(originZ + Chunk.Size - 1 + TreeReach);
            for (int cz = firstZ; cz <= lastZ; cz++)
            for (int cx = firstX; cx <= lastX; cx++)
            {
                // One tree at most in each cell, away from its edge, keeps trunks from touching.
                int wx = cx * TreeCell + 1 + (int)(Random01(cx, 1, cz, 56) * (TreeCell - 2));
                int wz = cz * TreeCell + 1 + (int)(Random01(cx, 2, cz, 56) * (TreeCell - 2));
                int x = wx - originX, z = wz - originZ;
                if (x < -TreeReach || z < -TreeReach || x >= Chunk.Size + TreeReach || z >= Chunk.Size + TreeReach) continue;
                // The player starts at 0, 0 and should see the sky.
                if (wx * wx + wz * wz < 100) continue;

                Column column = Map(x, z);
                if (Random01(cx, 0, cz, 56) >= TreeChance(column, wx, wz) || IsCliff(x, z)) continue;
                trees.Add(new Tree { X = x, Y = column.Ground + 1, Z = z, WorldX = wx, WorldZ = wz, Region = column.Region });
            }
        }

        static int CellOf(int position) => Mathf.FloorToInt(position / (float)TreeCell);

        float TreeChance(Column column, int x, int z)
        {
            // Trees stand in groups with open ground between them.
            float group = Smooth(0.35f, 0.6f, Hills(x, z, 60f, 67));
            switch (column.Region)
            {
                case Region.Meadow: return 0.02f + group * 0.12f;
                case Region.Blossom: return 0.1f + group * 0.45f;
                case Region.Autumn: return 0.12f + group * 0.75f;
                case Region.Peaks: return column.Ground > 43 ? 0f : 0.05f + group * 0.6f;
                default: return 0f;
            }
        }

        void PlaceTree(Chunk chunk, Tree tree)
        {
            float size = Random01(tree.WorldX, 0, tree.WorldZ, 58);
            switch (tree.Region)
            {
                case Region.Meadow when size > 0.6f:
                    PlaceWideTree(chunk, tree, 8, Blocks.Leaves, 4.2f, 3.2f);
                    break;
                case Region.Meadow:
                    PlaceTrunk(chunk, tree, 5);
                    PlaceCrown(chunk, tree, 0, 5, 0, 3f, 2.6f, Blocks.Leaves);
                    break;
                case Region.Blossom:
                    PlaceWideTree(chunk, tree, 5 + (int)(size * 3f), Blocks.BlossomLeaves, 3.6f, 2f);
                    break;
                case Region.Autumn:
                {
                    int trunk = 5 + (int)(size * 4f);
                    ushort leaves = Random01(tree.WorldX, 1, tree.WorldZ, 58) < 0.35f ? Blocks.RedLeaves : Blocks.OrangeLeaves;
                    PlaceTrunk(chunk, tree, trunk);
                    PlaceCrown(chunk, tree, 0, trunk, 0, 2.9f, 3.6f, leaves);
                    break;
                }
                case Region.Peaks:
                    PlacePine(chunk, tree, 9 + (int)(size * 5f));
                    break;
            }
        }

        /// <summary>A tree with a main crown and three smaller ones around it.</summary>
        void PlaceWideTree(Chunk chunk, Tree tree, int trunk, ushort leaves, float radius, float height)
        {
            PlaceTrunk(chunk, tree, trunk);
            PlaceCrown(chunk, tree, 0, trunk, 0, radius, height, leaves);
            float turn = Random01(tree.WorldX, 2, tree.WorldZ, 58) * Mathf.PI * 2f;
            for (int i = 0; i < 3; i++)
            {
                float angle = turn + i * Mathf.PI * 2f / 3f;
                int dx = Mathf.RoundToInt(Mathf.Cos(angle) * 3f), dz = Mathf.RoundToInt(Mathf.Sin(angle) * 3f);
                PlaceCrown(chunk, tree, dx, trunk - 1 - i % 2, dz, radius * 0.75f, height * 0.75f, leaves);
            }
        }

        void PlacePine(Chunk chunk, Tree tree, int height)
        {
            // Pines further up the mountain have snow on them.
            float snow = Smooth(28f, 42f, tree.Y) * 0.6f;
            for (int up = 2; up <= height; up++)
            {
                float radius = 3.4f * (1f - (up - 2f) / (height - 1f)) + (up % 2 == 0 ? 0.6f : -0.3f);
                int reach = Mathf.CeilToInt(radius);
                for (int dz = -reach; dz <= reach; dz++)
                for (int dx = -reach; dx <= reach; dx++)
                {
                    if (dx * dx + dz * dz > radius * radius) continue;
                    ushort leaves = Random01(tree.WorldX + dx, tree.Y + up, tree.WorldZ + dz, 59) < snow ? Blocks.Snow : Blocks.PineLeaves;
                    SetIfInside(chunk, tree.X + dx, tree.Y + up, tree.Z + dz, leaves, onlyAir: true);
                }
            }
            PlaceTrunk(chunk, tree, height - 1);
        }

        static void PlaceTrunk(Chunk chunk, Tree tree, int height)
        {
            for (int up = 0; up < height; up++)
                SetIfInside(chunk, tree.X, tree.Y + up, tree.Z, Blocks.Log, onlyAir: false);
        }

        /// <summary>A round clump of leaves with a ragged edge, its middle given from the foot of the tree.</summary>
        void PlaceCrown(Chunk chunk, Tree tree, int x, int up, int z, float radius, float height, ushort leaves)
        {
            int reach = Mathf.CeilToInt(radius), rise = Mathf.CeilToInt(height);
            for (int dy = -rise; dy <= rise; dy++)
            for (int dz = -reach; dz <= reach; dz++)
            for (int dx = -reach; dx <= reach; dx++)
            {
                float edge = (dx * dx + dz * dz) / (radius * radius) + dy * dy / (height * height);
                if (edge > 1f - Random01(tree.WorldX + x + dx, tree.Y + up + dy, tree.WorldZ + z + dz, 60) * 0.35f) continue;
                SetIfInside(chunk, tree.X + x + dx, tree.Y + up + dy, tree.Z + z + dz, leaves, onlyAir: true);
            }
        }

        // Numbers

        /// <summary>Noise with two finer layers on top, from 0 to 1. Also uses the next two salts.</summary>
        float Hills(float x, float z, float scale, int salt)
        {
            x /= scale;
            z /= scale;
            // Each layer is turned a little, or the noise's square grid would show in the land.
            float x2 = x * 1.6f + z * 1.2f, z2 = z * 1.6f - x * 1.2f;
            float x3 = x2 * 1.6f + z2 * 1.2f, z3 = z2 * 1.6f - x2 * 1.2f;
            return Noise(x, z, salt) * 0.56f + Noise(x2, z2, salt + 1) * 0.29f + Noise(x3, z3, salt + 2) * 0.15f;
        }

        static float Smooth(float from, float to, float value)
        {
            float t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }
    }
}
