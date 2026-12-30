using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Reusable buffers for one chunk's geometry.</summary>
    public sealed class MeshData
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<Vector2> Uvs = new List<Vector2>();
        public readonly List<int> Triangles = new List<int>();

        public void Clear()
        {
            Vertices.Clear();
            Normals.Clear();
            Uvs.Clear();
            Triangles.Clear();
        }
    }

    /// <summary>Turns chunk blocks into triangles, skipping faces hidden by a neighbouring block.</summary>
    public static class ChunkMesher
    {
        /// <summary>The atlas is a square grid with this many tiles per side.</summary>
        public const int AtlasTiles = 32;

        static readonly Vector3Int[] Directions =
        {
            Vector3Int.up, Vector3Int.down,
            new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0),
            new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1),
        };

        // Corners per direction, as seen from outside: bottom-left, top-left, top-right, bottom-right.
        static readonly Vector3[][] Corners =
        {
            new[] { new Vector3(0, 1, 0), new Vector3(0, 1, 1), new Vector3(1, 1, 1), new Vector3(1, 1, 0) },
            new[] { new Vector3(0, 0, 1), new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 0, 1) },
            new[] { new Vector3(1, 0, 0), new Vector3(1, 1, 0), new Vector3(1, 1, 1), new Vector3(1, 0, 1) },
            new[] { new Vector3(0, 0, 1), new Vector3(0, 1, 1), new Vector3(0, 1, 0), new Vector3(0, 0, 0) },
            new[] { new Vector3(1, 0, 1), new Vector3(1, 1, 1), new Vector3(0, 1, 1), new Vector3(0, 0, 1) },
            new[] { new Vector3(0, 0, 0), new Vector3(0, 1, 0), new Vector3(1, 1, 0), new Vector3(1, 0, 0) },
        };

        /// <summary>Fills <paramref name="mesh"/> with geometry local to the chunk's corner.</summary>
        public static void Build(VoxelWorld world, BlockLooks looks, Vector2Int coord, MeshData mesh)
        {
            mesh.Clear();
            Chunk chunk = world.GetChunk(coord);
            int originX = coord.x * Chunk.Size;
            int originZ = coord.y * Chunk.Size;

            for (int y = 0; y < Chunk.Height; y++)
            for (int z = 0; z < Chunk.Size; z++)
            for (int x = 0; x < Chunk.Size; x++)
            {
                ushort id = chunk[x, y, z];
                if (!Blocks.Get(id).Solid) continue;
                BlockLook look = looks.Resolve(id, chunk.GetLook(x, y, z));

                for (int d = 0; d < 6; d++)
                {
                    Vector3Int dir = Directions[d];
                    int nx = x + dir.x, ny = y + dir.y, nz = z + dir.z;
                    bool inside = ((nx | nz) & ~Chunk.Mask) == 0 && ny >= 0 && ny < Chunk.Height;
                    ushort neighbour = inside ? chunk[nx, ny, nz] : world.GetBlock(originX + nx, ny, originZ + nz);
                    if (Blocks.Get(neighbour).Solid) continue;

                    int tile = d == 0 ? look.Top : d == 1 ? look.Bottom : look.Side;
                    AddFace(mesh, new Vector3(x, y, z), d, tile);
                }
            }
        }

        /// <summary>Where a tile sits in the atlas, in UV space.</summary>
        public static Rect TileRect(int tile)
        {
            const float size = 1f / AtlasTiles;
            // Pull in from the tile's edge a hair, or rounding picks up pixels from the tile next door.
            const float inset = size * 0.004f;
            return new Rect(tile % AtlasTiles * size + inset, tile / AtlasTiles * size + inset, size - inset * 2f, size - inset * 2f);
        }

        static void AddFace(MeshData mesh, Vector3 offset, int direction, int tile)
        {
            int first = mesh.Vertices.Count;
            Vector3 normal = Directions[direction];
            foreach (Vector3 corner in Corners[direction])
            {
                mesh.Vertices.Add(offset + corner);
                mesh.Normals.Add(normal);
            }

            Rect uv = TileRect(tile);
            mesh.Uvs.Add(new Vector2(uv.xMin, uv.yMin));
            mesh.Uvs.Add(new Vector2(uv.xMin, uv.yMax));
            mesh.Uvs.Add(new Vector2(uv.xMax, uv.yMax));
            mesh.Uvs.Add(new Vector2(uv.xMax, uv.yMin));

            mesh.Triangles.Add(first);
            mesh.Triangles.Add(first + 1);
            mesh.Triangles.Add(first + 2);
            mesh.Triangles.Add(first);
            mesh.Triangles.Add(first + 2);
            mesh.Triangles.Add(first + 3);
        }
    }
}
