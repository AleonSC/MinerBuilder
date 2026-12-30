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

        /// <summary>Up, down, right, left, forward, back. Opposites differ only in the last bit.</summary>
        internal static readonly Vector3Int[] Directions =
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

        internal static Vector3 FaceCorner(int direction, int corner) => Corners[direction][corner];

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

                int hidden = 0;
                for (int d = 0; d < 6; d++)
                {
                    Vector3Int dir = Directions[d];
                    int nx = x + dir.x, ny = y + dir.y, nz = z + dir.z;
                    bool inside = ((nx | nz) & ~Chunk.Mask) == 0 && ny >= 0 && ny < Chunk.Height;
                    ushort neighbour = inside ? chunk[nx, ny, nz] : world.GetBlock(originX + nx, ny, originZ + nz);
                    bool covered = neighbour == Blocks.Carved
                        ? world.GetCarved(new Vector3Int(originX + nx, ny, originZ + nz)).CoversSide(d ^ 1)
                        : Blocks.Get(neighbour).Solid;
                    if (covered) hidden |= 1 << d;
                }

                var offset = new Vector3(x, y, z);
                if (id == Blocks.Carved)
                {
                    AddCarved(mesh, looks, chunk.GetCarved(x, y, z), offset, hidden);
                    continue;
                }

                BlockLook look = looks.Resolve(id, chunk.GetLook(x, y, z));
                for (int d = 0; d < 6; d++)
                    if ((hidden & (1 << d)) == 0)
                        AddFace(mesh, d, offset + Corners[d][0], Vector2.one, UvRect(Tile(look, d), 0f, 0f, 1f, 1f));
            }
        }

        static void AddCarved(MeshData mesh, BlockLooks looks, CarvedBlock carved, Vector3 offset, int hidden)
        {
            const float voxel = 1f / CarvedBlock.Size;
            foreach (CarvedBlock.Quad quad in carved.Quads)
            {
                int d = quad.Direction;
                if (quad.Outer && (hidden & (1 << d)) != 0) continue;

                Vector3 normal = Directions[d];
                Vector3 corner = Corners[d][0];
                Vector3 up = Corners[d][1] - corner, right = Corners[d][3] - corner;
                // The corner sits on the outside of the block. Push it in to this quad's layer.
                int depth = d % 2 == 0 ? CarvedBlock.Mask - quad.Layer : quad.Layer;
                Vector3 position = offset + corner + (right * quad.U + up * quad.V - normal * depth) * voxel;
                Rect uv = UvRect(Tile(looks.Resolve(quad.Id, quad.Look), d),
                    quad.U * voxel, quad.V * voxel, quad.Width * voxel, quad.Height * voxel);
                AddFace(mesh, d, position, new Vector2(quad.Width, quad.Height) * voxel, uv);
            }
        }

        static int Tile(BlockLook look, int direction) => direction == 0 ? look.Top : direction == 1 ? look.Bottom : look.Side;

        /// <summary>Where a tile sits in the atlas, in UV space.</summary>
        public static Rect TileRect(int tile) => UvRect(tile, 0f, 0f, 1f, 1f);

        /// <summary>Part of a tile, with the part given from 0 to 1.</summary>
        static Rect UvRect(int tile, float x, float y, float width, float height)
        {
            const float size = 1f / AtlasTiles;
            // Pull in from the edge a hair, or rounding picks up the pixels next door.
            const float inset = size * 0.004f;
            return new Rect((tile % AtlasTiles + x) * size + inset, (tile / AtlasTiles + y) * size + inset,
                width * size - inset * 2f, height * size - inset * 2f);
        }

        static void AddFace(MeshData mesh, int direction, Vector3 bottomLeft, Vector2 size, Rect uv)
        {
            int first = mesh.Vertices.Count;
            Vector3 up = (Corners[direction][1] - Corners[direction][0]) * size.y;
            Vector3 right = (Corners[direction][3] - Corners[direction][0]) * size.x;
            mesh.Vertices.Add(bottomLeft);
            mesh.Vertices.Add(bottomLeft + up);
            mesh.Vertices.Add(bottomLeft + up + right);
            mesh.Vertices.Add(bottomLeft + right);
            for (int i = 0; i < 4; i++) mesh.Normals.Add(Directions[direction]);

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
