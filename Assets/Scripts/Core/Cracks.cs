using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>The cracks that spread over a block while it is mined, drawn pixel by pixel.</summary>
    public static class Cracks
    {
        const float Pixel = 1f / CarvedBlock.Size;
        // Just clear of the surface, or the two flicker through each other.
        const float Lift = 0.003f;

        static readonly IReadOnlyList<Vector2Int> order = Spread();

        /// <summary>How many pixels per face are cracked in the end.</summary>
        public static int Count => order.Count;

        /// <summary>Adds the first pixels of the cracks to all sides of a block, in the space from 0 to 1.</summary>
        /// <param name="shape">The voxels to draw on, or null for a full cube.</param>
        public static void Add(MeshData mesh, CarvedBlock shape, int pixels)
        {
            for (int d = 0; d < 6; d++)
            {
                Vector3 normal = ChunkMesher.Directions[d];
                Vector3 corner = ChunkMesher.FaceCorner(d, 0);
                Vector3 up = ChunkMesher.FaceCorner(d, 1) - corner, right = ChunkMesher.FaceCorner(d, 3) - corner;
                for (int i = 0; i < pixels; i++)
                {
                    Vector3 place = corner + (right * order[i].x + up * order[i].y) * Pixel;
                    int depth = shape == null ? 0 : DepthOf(shape, place + (right + up - normal) * (Pixel / 2f), ChunkMesher.Directions[d]);
                    if (depth < CarvedBlock.Size)
                        ChunkMesher.AddFace(mesh, d, place + normal * (Lift - depth * Pixel), Vector2.one * Pixel, default);
                }
            }
        }

        /// <summary>How many voxels in from a side the first solid one is.</summary>
        static int DepthOf(CarvedBlock shape, Vector3 start, Vector3Int normal)
        {
            Vector3Int voxel = Vector3Int.FloorToInt(start * CarvedBlock.Size);
            for (int depth = 0; depth < CarvedBlock.Size; depth++, voxel -= normal)
                if (shape.IsSolid(voxel.x, voxel.y, voxel.z)) return depth;
            return CarvedBlock.Size;
        }

        /// <summary>Lets a few cracks crawl from the middle to the edges, all at the same time.</summary>
        static List<Vector2Int> Spread()
        {
            var random = new System.Random(5);
            var result = new List<Vector2Int> { new Vector2Int(7, 8) };
            var seen = new HashSet<Vector2Int>(result);
            const int arms = 7;
            var tips = new Vector2[arms];
            var angles = new float[arms];
            for (int i = 0; i < arms; i++)
            {
                tips[i] = new Vector2(7.5f, 8f);
                angles[i] = (i + (float)random.NextDouble() * 0.6f) * Mathf.PI * 2f / arms;
            }

            for (int step = 0; step < 14; step++)
            for (int i = 0; i < arms; i++)
            {
                float bend = angles[i] + ((float)random.NextDouble() - 0.5f) * 2.2f;
                tips[i] += new Vector2(Mathf.Cos(bend), Mathf.Sin(bend));
                Vector2Int pixel = Vector2Int.FloorToInt(tips[i]);
                if (((pixel.x | pixel.y) & ~CarvedBlock.Mask) == 0 && seen.Add(pixel)) result.Add(pixel);
            }
            return result;
        }
    }
}
