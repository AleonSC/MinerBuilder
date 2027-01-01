using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Draws thin bars along the edges of a shape.</summary>
    public static class VoxelOutline
    {
        /// <summary>Adds the edges of a group of voxels.</summary>
        /// <param name="origin">The block that positions in the mesh are measured from.</param>
        public static void Add(MeshData mesh, List<Vector3Int> voxels, Vector3Int origin, float thickness)
        {
            if (voxels.Count == 0) return;
            Vector3Int low = voxels[0], high = voxels[0];
            foreach (Vector3Int voxel in voxels)
            {
                // Written out, because this runs for every voxel of a big drag.
                int x = voxel.x, y = voxel.y, z = voxel.z;
                if (x < low.x) low.x = x; else if (x > high.x) high.x = x;
                if (y < low.y) low.y = y; else if (y > high.y) high.y = y;
                if (z < low.z) low.z = z; else if (z > high.z) high.z = z;
            }
            Vector3Int size = high - low + Vector3Int.one;
            Vector3 corner = (Vector3)(low - origin * CarvedBlock.Size) / CarvedBlock.Size;
            if (voxels.Count == size.x * size.y * size.z)
            {
                AddBox(mesh, corner, (Vector3)size / CarvedBlock.Size, thickness);
                return;
            }

            // One empty cell on every side, so nothing below has to check for the border.
            Vector3Int step = new Vector3Int(1, size.x + 2, (size.x + 2) * (size.y + 2));
            var filled = new bool[step.z * (size.z + 2)];
            foreach (Vector3Int voxel in voxels)
            {
                Vector3Int cell = voxel - low + Vector3Int.one;
                filled[cell.x + cell.y * step.y + cell.z * step.z] = true;
            }

            for (int axis = 0; axis < 3; axis++)
            {
                int u = (axis + 1) % 3, v = (axis + 2) % 3;
                int length = size[axis], along = step[axis], right = step[u], up = step[v];
                for (int i = 0; i <= size[u]; i++)
                for (int j = 0; j <= size[v]; j++)
                {
                    int start = -1;
                    int cell = i * right + j * up;
                    // Goes one past the end, where there is never an edge, to finish the last bar.
                    for (int k = 0; k <= length; k++)
                    {
                        cell += along;
                        bool a = filled[cell], b = filled[cell + right], c = filled[cell + up], d = filled[cell + right + up];
                        // No edge where the surface goes straight on, or there is none.
                        bool edge = a == b ? c != d : a != c || b != d;
                        if (edge && start < 0) start = k;
                        if (edge || start < 0) continue;
                        Vector3 from = default;
                        from[axis] = start;
                        from[u] = i;
                        from[v] = j;
                        AddBar(mesh, corner + from / CarvedBlock.Size, axis, (k - start) / (float)CarvedBlock.Size, thickness);
                        start = -1;
                    }
                }
            }
        }

        /// <summary>Adds the twelve edges of a box.</summary>
        public static void AddBox(MeshData mesh, Vector3 corner, Vector3 size, float thickness)
        {
            for (int i = 0; i < 12; i++)
            {
                int axis = i / 4;
                Vector3 from = corner;
                from[(axis + 1) % 3] += (i & 1) * size[(axis + 1) % 3];
                from[(axis + 2) % 3] += (i >> 1 & 1) * size[(axis + 2) % 3];
                AddBar(mesh, from, axis, size[axis], thickness);
            }
        }

        static void AddBar(MeshData mesh, Vector3 from, int axis, float length, float thickness)
        {
            Vector3 size = Vector3.one * thickness;
            size[axis] += length;
            Vector3 corner = from - Vector3.one * (thickness / 2f);
            for (int d = 0; d < 6; d++)
            {
                Vector3 start = ChunkMesher.FaceCorner(d, 0);
                float height = Mathf.Abs(Vector3.Dot(ChunkMesher.FaceCorner(d, 1) - start, size));
                float width = Mathf.Abs(Vector3.Dot(ChunkMesher.FaceCorner(d, 3) - start, size));
                ChunkMesher.AddFace(mesh, d, corner + Vector3.Scale(start, size), new Vector2(width, height), default);
            }
        }
    }
}
