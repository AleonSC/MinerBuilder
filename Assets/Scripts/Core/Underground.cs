using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Works out how dark it is below the ground, and where there is lava.</summary>
    public static class Underground
    {
        // How much ground there has to be above before it gets darker, and where it is darkest.
        const float DarkStart = 6f, DarkEnd = 22f;
        const int LookAround = 10;
        /// <summary>Lava in a square this big counts as one place.</summary>
        const int GlowCell = 10;

        /// <summary>
        /// How dark it is, from 0 in the open to 1 deep below. Light also comes in from the side, so it is still
        /// bright under an arch or at the foot of a cliff.
        /// </summary>
        public static float Darkness(VoxelWorld world, Vector3 eyes)
        {
            Vector3Int cell = Vector3Int.FloorToInt(eyes);
            float least = DarkEnd;
            for (int i = 0; i < 9; i++)
            {
                int x = cell.x + (i % 3 - 1) * LookAround, z = cell.z + (i / 3 - 1) * LookAround;
                if (world.IsLoaded(VoxelWorld.ChunkOf(x, z))) least = Mathf.Min(least, world.SurfaceY(x, z) - eyes.y);
            }
            return Mathf.InverseLerp(DarkStart, DarkEnd, least);
        }

        /// <summary>Lists places just above the lava in a mesh, for its sound. They count from the chunk's corner like the mesh.</summary>
        public static void FindGlow(MeshData lava, List<Vector3> into)
        {
            into.Clear();
            var cells = new Dictionary<Vector3Int, (Vector3 Sum, int Count)>();
            // Every face has four corners. The first and the third are opposite each other.
            for (int i = 0; i < lava.Vertices.Count; i += 4)
            {
                if (lava.Normals[i] != Vector3.up) continue;
                Vector3 middle = (lava.Vertices[i] + lava.Vertices[i + 2]) / 2f;
                Vector3Int cell = Vector3Int.FloorToInt(middle / GlowCell);
                cells.TryGetValue(cell, out (Vector3 Sum, int Count) before);
                cells[cell] = (before.Sum + middle, before.Count + 1);
            }
            foreach ((Vector3 sum, int count) in cells.Values) into.Add(sum / count + Vector3.up);
        }
    }
}
