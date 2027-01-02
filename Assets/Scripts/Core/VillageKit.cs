using System;
using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// Builds things out of blocks and voxels, as seen from one place and turned one of four ways. The front is towards
    /// low z. Blocks count from that place, and voxels from its lowest corner, 16 to a block.
    /// </summary>
    public sealed class VillageKit
    {
        const int Size = CarvedBlock.Size;

        readonly VillageCanvas canvas;
        readonly Vector3Int origin;
        readonly int turn;

        public VillageKit(VillageCanvas canvas, Vector3Int origin, int turn)
        {
            this.canvas = canvas;
            this.origin = origin;
            this.turn = turn & 3;
        }

        /// <summary>Another kit at a place seen from this one, turned further.</summary>
        public VillageKit At(int x, int y, int z, int turned = 0) => new VillageKit(canvas, Place(x, y, z), turn + turned);

        /// <summary>Where a place seen from here is in the world.</summary>
        public Vector3Int Place(int x, int y, int z)
        {
            for (int i = 0; i < turn; i++) (x, z) = (z, -x);
            return origin + new Vector3Int(x, y, z);
        }

        // Blocks

        public void Set(int x, int y, int z, ushort id) => canvas.Set(Place(x, y, z), id);

        public void Plant(int x, int y, int z, ushort id, int stage) => canvas.SetPlant(Place(x, y, z), id, stage);

        /// <summary>Fills a box of blocks, both corners included.</summary>
        public void Fill(int x0, int y0, int z0, int x1, int y1, int z1, ushort id)
        {
            for (int y = y0; y <= y1; y++)
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++) Set(x, y, z, id);
        }

        /// <summary>The blocks around a rectangle.</summary>
        public static List<Vector2Int> Ring(int halfX, int halfZ, Func<int, int, bool> gap = null)
        {
            var ring = new List<Vector2Int>();
            for (int x = -halfX; x <= halfX; x++)
            for (int z = -halfZ; z <= halfZ; z++)
                if ((Math.Abs(x) == halfX || Math.Abs(z) == halfZ) && !(gap != null && gap(x, z))) ring.Add(new Vector2Int(x, z));
            return ring;
        }

        // Voxels

        /// <summary>Fills a box of voxels, without the last ones. Air takes them away.</summary>
        public void Box(int x0, int y0, int z0, int x1, int y1, int z1, ushort id) => Shape(x0, y0, z0, x1, y1, z1, (x, y, z) => id);

        /// <summary>Leaves a voxel as it is when a shape gives this for it.</summary>
        public const ushort Keep = ushort.MaxValue;

        /// <summary>Asks for every voxel in a box what goes there.</summary>
        public void Shape(int x0, int y0, int z0, int x1, int y1, int z1, Func<int, int, int, ushort> kindAt)
        {
            for (int blockY = y0 >> 4; blockY <= (y1 - 1) >> 4; blockY++)
            for (int blockZ = z0 >> 4; blockZ <= (z1 - 1) >> 4; blockZ++)
            for (int blockX = x0 >> 4; blockX <= (x1 - 1) >> 4; blockX++)
            {
                int x = blockX * Size, y = blockY * Size, z = blockZ * Size;
                byte[] voxels = null;
                // Turning a block moves its corner, and the way to the next voxel along x and along z.
                Vector2Int corner = Turned(0, 0), alongX = Turned(1, 0) - corner, alongZ = Turned(0, 1) - corner;
                for (int k = Math.Max(z0 - z, 0); k < Math.Min(z1 - z, Size); k++)
                for (int i = Math.Max(x0 - x, 0); i < Math.Min(x1 - x, Size); i++)
                {
                    Vector2Int at = corner + alongX * i + alongZ * k;
                    for (int j = Math.Max(y0 - y, 0); j < Math.Min(y1 - y, Size); j++)
                    {
                        ushort kind = kindAt(x + i, y + j, z + k);
                        if (kind == Keep) continue;
                        voxels ??= canvas.Carve(Place(blockX, blockY, blockZ));
                        voxels[(j << 8) | (at.y << 4) | at.x] = (byte)kind;
                    }
                }
            }
        }

        Vector2Int Turned(int x, int z)
        {
            for (int i = 0; i < turn; i++) (x, z) = (z, CarvedBlock.Mask - x);
            return new Vector2Int(x, z);
        }

        // Parts of buildings

        /// <summary>A roof over a rectangle of voxels.</summary>
        public struct RoofPlan
        {
            public int X0, Z0, X1, Z1;
            /// <summary>The height of the eaves.</summary>
            public int Y;
            /// <summary>How high it is at each distance from the edge.</summary>
            public Func<int, int> Rise;
            public int Thickness;
            public ushort Cover;
            /// <summary>How wide the steps are that it goes up in.</summary>
            public int Step;
            /// <summary>All four sides slope. Otherwise the ridge goes along x.</summary>
            public bool Hipped;
            /// <summary>How far the corners bend up.</summary>
            public int Lift;
            /// <summary>What closes the two ends under the ridge, and how far in from the edge. Air leaves them open.</summary>
            public ushort Wall;
            public int Inset;
            public bool Snow;
        }

        public void Roof(RoofPlan plan)
        {
            int width = plan.X1 - plan.X0, depth = plan.Z1 - plan.Z0, top = 0;
            var heights = new int[width * depth];
            for (int z = 0; z < depth; z++)
            for (int x = 0; x < width; x++)
            {
                int toSide = Math.Min(z, depth - 1 - z), toEnd = Math.Min(x, width - 1 - x);
                int inside = plan.Hipped ? Math.Min(toSide, toEnd) : toSide;
                int height = plan.Rise(inside / plan.Step * plan.Step);
                if (plan.Lift > 0) height += Math.Max(0, plan.Lift - Math.Max(toSide, toEnd) / 5) * Math.Max(0, 20 - inside) / 20;
                heights[z * width + x] = plan.Y + height;
                top = Math.Max(top, plan.Y + height);
            }

            bool gabled = plan.Wall != Blocks.Air && !plan.Hipped;
            Shape(plan.X0, plan.Y - Size, plan.Z0, plan.X1, top + 2, plan.Z1, (x, y, z) =>
            {
                int i = x - plan.X0, k = z - plan.Z0, height = heights[k * width + i];
                if (y < height && y >= height - plan.Thickness) return plan.Cover;
                int toEnd = Math.Min(i, width - 1 - i), toSide = Math.Min(k, depth - 1 - k);
                // Snow lies on top, with a ragged edge.
                if (plan.Snow && y >= height && y < height + 2 && Math.Min(toEnd, toSide) >= 3 + (x * 7 / 5 + z + 1000) / 5 % 3) return Blocks.Snow;
                bool inWall = gabled && y >= plan.Y && y < height - plan.Thickness && toEnd >= plan.Inset && toEnd < plan.Inset + Size && toSide >= plan.Inset;
                return inWall ? plan.Wall : Keep;
            });
        }

        /// <summary>Two blocks to walk through with a frame on the outside and the door open beside them.</summary>
        public void Door(int x, int y, int z, ushort leaf, ushort frame = Blocks.Log)
        {
            Fill(x, y, z, x, y + 1, z, Blocks.Air);
            int a = x * Size, b = y * Size, c = z * Size;
            // All of this is next to the way in and not inside of it, so everyone can walk through.
            Box(a - 3, b, c - 1, a, b + 35, c, frame);
            Box(a + 16, b, c - 1, a + 19, b + 35, c, frame);
            Box(a, b + 32, c - 1, a + 16, b + 35, c, frame);
            Box(a - 2, b, c - 14, a, b + 31, c - 1, leaf);
        }

        public void Window(int x, int y, int z) => Set(x, y, z, Blocks.GlassPane);

        /// <summary>Shutters and a box of flowers outside a window. Air leaves one of them out.</summary>
        /// <param name="sideways">The wall goes along z instead of x.</param>
        /// <param name="outside">1 if outside is towards higher x or z, and -1 if not.</param>
        public void Trim(int x, int y, int z, bool sideways, int outside, ushort shutter, ushort flower)
        {
            int a = x * Size, b = y * Size, c = z * Size;
            void Add(int from, int to, int low, int high, int near, int far, ushort id)
            {
                int first = outside < 0 ? -far : Size + near, last = outside < 0 ? -near : Size + far;
                if (sideways) Box(a + first, b + low, c + from, a + last, b + high, c + to, id);
                else Box(a + from, b + low, c + first, a + to, b + high, c + last, id);
            }
            if (shutter != Blocks.Air)
            {
                Add(-8, 0, 0, 16, 0, 2, shutter);
                Add(16, 24, 0, 16, 0, 2, shutter);
            }
            if (flower == Blocks.Air) return;
            Add(0, 16, -5, 0, 0, 5, Blocks.Planks);
            Add(1, 15, 0, 3, 1, 4, Blocks.Leaves);
            Add(2, 4, 3, 5, 1, 3, flower);
            Add(7, 9, 3, 5, 2, 4, flower);
            Add(12, 14, 3, 5, 1, 3, flower);
        }

        /// <summary>Posts on these blocks, with rails between those next to each other.</summary>
        public void Fence(List<Vector2Int> places, int y, ushort id)
        {
            var all = new HashSet<Vector2Int>(places);
            foreach (Vector2Int place in places)
            {
                int a = place.x * Size, b = y * Size, c = place.y * Size;
                Box(a + 6, b, c + 6, a + 10, b + 15, c + 10, id);
                for (int rail = 5; rail <= 10; rail += 5)
                {
                    if (all.Contains(place + Vector2Int.right)) Box(a + 10, b + rail, c + 7, a + 22, b + rail + 3, c + 9, id);
                    if (all.Contains(place + Vector2Int.up)) Box(a + 7, b + rail, c + 10, a + 9, b + rail + 3, c + 22, id);
                }
            }
        }

        public void LampPost(int x, int y, int z)
        {
            int a = x * Size, b = y * Size, c = z * Size;
            Box(a + 6, b, c + 6, a + 10, b + 44, c + 10, Blocks.Log);
            Box(a + 6, b + 40, c - 6, a + 10, b + 43, c + 6, Blocks.Log);
            HangingLamp(x, y + 2, z - 1, 4);
        }

        /// <param name="lower">How many voxels further down it hangs.</param>
        public void HangingLamp(int x, int y, int z, int lower = 0)
        {
            int a = x * Size, b = y * Size + 12 - lower, c = z * Size + 2;
            Box(a + 7, b, c + 7, a + 9, b + 2 + lower, c + 9, Blocks.DarkPlanks);
            Box(a + 4, b - 1, c + 4, a + 12, b, c + 12, Blocks.DarkPlanks);
            Box(a + 5, b - 8, c + 5, a + 11, b - 1, c + 11, Blocks.Lantern);
            Box(a + 4, b - 9, c + 4, a + 12, b - 8, c + 12, Blocks.DarkPlanks);
        }

        public void StandingLamp(int x, int y, int z)
        {
            int a = x * Size, b = y * Size, c = z * Size;
            Box(a + 4, b, c + 4, a + 12, b + 2, c + 12, Blocks.DarkPlanks);
            Box(a + 5, b + 2, c + 5, a + 11, b + 10, c + 11, Blocks.Lantern);
            Box(a + 4, b + 10, c + 4, a + 12, b + 11, c + 12, Blocks.DarkPlanks);
        }

        public void LogPile(int x, int y, int z, int length)
        {
            for (int row = 0; row < 3; row++)
            for (int i = 0; i < 3 - row; i++)
            {
                int middleY = y * Size + 8 + row * 13, middleZ = z * Size + 8 + i * Size + row * 8, left = x * Size, right = (x + length) * Size;
                Shape(left, middleY - 8, middleZ - 8, right, middleY + 8, middleZ + 8, (a, b, c) =>
                {
                    float up = b + 0.5f - middleY, side = c + 0.5f - middleZ, away = up * up + side * side;
                    return away > 54f ? Keep : away < 34f && (a == left || a == right - 1) ? Blocks.Planks : Blocks.Log;
                });
            }
        }

        public void Barrel(int x, int y, int z)
        {
            int a = x * Size, b = y * Size, c = z * Size;
            Shape(a, b, c, a + 16, b + 15, c + 16, (i, j, k) =>
            {
                float radius = j - b < 2 || j - b > 12 ? 5.4f : 6.4f, dx = i - a - 7.5f, dz = k - c - 7.5f;
                if (dx * dx + dz * dz > radius * radius) return Keep;
                return j - b == 3 || j - b == 11 ? Blocks.DarkPlanks : Blocks.Planks;
            });
        }

        public void Bench(int x, int y, int z)
        {
            int a = x * Size - 12, b = y * Size, c = z * Size + 3;
            Shape(a, b, c, a + 40, b + 8, c + 10, (i, j, k) =>
            {
                float up = j - b - 3.5f, side = k - c - 4.5f;
                return up * up + side * side >= 21f ? Keep : j - b > 6 ? Blocks.Planks : Blocks.Log;
            });
        }

        public void Ladder(int x, int z, int y0, int y1)
        {
            int a = x * Size;
            Box(a + 2, y0, z, a + 4, y1, z + 2, Blocks.Log);
            Box(a + 12, y0, z, a + 14, y1, z + 2, Blocks.Log);
            for (int y = y0 + 3; y < y1; y += 6) Box(a + 2, y, z, a + 14, y + 2, z + 2, Blocks.Log);
        }

        public void Pot(int x, int y, int z, ushort flower)
        {
            int a = x * Size, b = y * Size, c = z * Size;
            Box(a + 4, b, c + 4, a + 12, b + 7, c + 12, Blocks.RedRock);
            Box(a + 3, b + 7, c + 3, a + 13, b + 9, c + 13, Blocks.RedRock);
            Box(a + 3, b + 9, c + 3, a + 13, b + 16, c + 13, Blocks.Leaves);
            Box(a + 5, b + 16, c + 5, a + 11, b + 18, c + 11, flower);
        }

        public void Chimney(int x, int z, int top, ushort id)
        {
            int a = x * Size, b = top * Size, c = z * Size;
            Box(a + 2, 0, c + 2, a + 14, b, c + 14, id);
            Box(a + 1, b, c + 1, a + 15, b + 3, c + 15, id);
            Box(a + 5, b - 6, c + 5, a + 11, b + 3, c + 11, Blocks.Air);
        }
    }
}
