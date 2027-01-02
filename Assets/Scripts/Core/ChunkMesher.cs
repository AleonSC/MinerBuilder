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
        /// <summary>How bright each corner is. See <see cref="Lighting.ColorOf"/>.</summary>
        public readonly List<Color32> Colors = new List<Color32>();
        public readonly List<int> Triangles = new List<int>();

        /// <summary>The light that everything added from now on gets.</summary>
        public Color32 Light = Lighting.Daylight;

        public void Clear()
        {
            Light = Lighting.Daylight;
            Colors.Clear();
            Vertices.Clear();
            Normals.Clear();
            Uvs.Clear();
            Triangles.Clear();
        }

        /// <summary>Adds a copy of a model that is one block big around its middle, turned by some degrees.</summary>
        public void Append(MeshData model, Vector3 middle, float size, float turn = 0f)
        {
            int first = Vertices.Count;
            float sin = Mathf.Sin(turn * Mathf.Deg2Rad), cos = Mathf.Cos(turn * Mathf.Deg2Rad);
            Vector3 Turn(Vector3 v) => new Vector3(v.x * cos + v.z * sin, v.y, v.z * cos - v.x * sin);
            foreach (Vector3 vertex in model.Vertices) Vertices.Add(middle + Turn(vertex) * size);
            foreach (Vector3 normal in model.Normals) Normals.Add(Turn(normal));
            for (int i = 0; i < model.Vertices.Count; i++) Colors.Add(Light);
            Uvs.AddRange(model.Uvs);
            foreach (int corner in model.Triangles) Triangles.Add(first + corner);
        }

        public void CopyTo(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(Vertices);
            mesh.SetNormals(Normals);
            mesh.SetUVs(0, Uvs);
            mesh.SetColors(Colors);
            mesh.SetTriangles(Triangles, 0);
        }
    }

    /// <summary>Turns chunk blocks into triangles, skipping faces hidden by a neighbouring block.</summary>
    public static class ChunkMesher
    {
        /// <summary>The atlas is a square grid with this many tiles per side.</summary>
        public const int AtlasTiles = 32;

        /// <summary>How full a block of water or lava is at the surface.</summary>
        public const float WaterHeight = Water.Still / (float)Water.Full;

        /// <summary>Below this is nothing that can be seen from the surface, apart from looking down a hole.</summary>
        public const int DeepTop = TerrainGenerator.AddedDepth;

        /// <summary>Up, down, right, left, forward, back. Opposites differ only in the last bit.</summary>
        public static readonly Vector3Int[] Directions =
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

        /// <summary>How far it is to the next block in each direction, counted like <see cref="Chunk.At"/>.</summary>
        static readonly int[] Steps = { 256, -256, 1, -1, 16, -16 };

        internal static Vector3 FaceCorner(int direction, int corner) => Corners[direction][corner];

        /// <summary>
        /// Fills <paramref name="mesh"/> with geometry local to the chunk's corner. Water and lava go into meshes of
        /// their own, because one is see-through and the other glows. What is
        /// below <see cref="DeepTop"/> goes into <paramref name="deep"/>, if there is one.
        /// </summary>
        public static void Build(VoxelWorld world, BlockLooks looks, Vector2Int coord, MeshData mesh, MeshData water = null, MeshData lava = null, MeshData deep = null)
        {
            mesh.Clear();
            if (water != null) BuildWater(world, looks, coord, water);
            lava?.Clear();
            deep?.Clear();
            MeshData surface = mesh;
            Chunk chunk = world.GetChunk(coord);
            world.Light.Prepare(coord);
            int originX = coord.x * Chunk.Size;
            int originZ = coord.y * Chunk.Size;

            // This runs for every block in the chunk, so it asks the chunks around it directly.
            for (int side = 0; side < 4; side++) beside[side] = world.GetChunk(coord + new Vector2Int(Directions[side + 2].x, Directions[side + 2].z));

            for (int y = 0; y < chunk.Layers; y++)
            {
                mesh = deep != null && y < DeepTop ? deep : surface;
                // Most of the ground is packed solid. There only the blocks on the chunk's border can show.
                bool packed = chunk.IsOpaque(y - 1) && chunk.IsOpaque(y) && chunk.IsOpaque(y + 1);
                for (int z = 0; z < Chunk.Size; z++)
                for (int x = 0; x < Chunk.Size; x++)
                {
                    if (packed && x == 1 && z > 0 && z < Chunk.Mask) x = Chunk.Mask;
                    int index = (y << (Chunk.Bits * 2)) | (z << Chunk.Bits) | x;
                    ushort id = chunk.At(index);
                    if (id == Blocks.Air) continue;
                    // Most of the rest is inside the ground with nothing open next to it.
                    if (y > 0 && x > 0 && x < Chunk.Mask && z > 0 && z < Chunk.Mask && chunk.IsBuried(index)) continue;
                    if (id == Blocks.Lava && lava != null)
                        AddLiquid(lava, world, id, new Vector3Int(originX + x, y, originZ + z), new Vector3(x, y, z), looks.Resolve(id, BlockLooks.Follow));
                    if (id == Blocks.Torch)
                    {
                        // The picture belongs to a torch on the ground, so one on a wall is that one moved over.
                        Vector3 move = TorchShapes.Move(world.TorchHolder(new Vector3Int(originX + x, y, originZ + z)));
                        mesh.Light = Lighting.Shining;
                        AddCarved(mesh, looks, looks.Resolve(id, chunk.GetLook(x, y, z)), TorchShapes.Get(1), new Vector3(x, y, z) + move / CarvedBlock.Size, 0);
                        continue;
                    }
                    if (!Blocks.Get(id).Solid || Blocks.Get(id).IsGlass) continue;

                    int hidden = 0;
                    for (int d = 0; d < 6; d++)
                    {
                        Chunk from = chunk;
                        int next = index + Steps[d];
                        switch (d)
                        {
                            case 1 when y == 0:
                                // The bottom of the world.
                                hidden |= 1 << d;
                                continue;
                            case 2 when x == Chunk.Mask:
                            case 3 when x == 0:
                            case 4 when z == Chunk.Mask:
                            case 5 when z == 0:
                                from = beside[d - 2];
                                next = index - Steps[d] * Chunk.Mask;
                                break;
                        }
                        ushort neighbour = from.At(next);
                        bool covered = neighbour == Blocks.Carved
                            ? from.GetCarved(next & Chunk.Mask, next >> (Chunk.Bits * 2), (next >> Chunk.Bits) & Chunk.Mask).CoversSide(d ^ 1)
                            : Blocks.IsOpaque(neighbour);
                        if (covered) hidden |= 1 << d;
                    }

                    var offset = new Vector3(x, y, z);
                    var block = new Vector3Int(originX + x, y, originZ + z);
                    if (id == Blocks.Carved)
                    {
                        AddCarved(mesh, looks, null, chunk.GetCarved(x, y, z), offset, hidden, world.Light, block);
                        continue;
                    }

                    BlockLook look = looks.Resolve(id, chunk.GetLook(x, y, z));
                    if (Blocks.Get(id).IsPipe)
                    {
                        AddCarved(mesh, looks, look, world.GetPipeFrame(block), offset, hidden, world.Light, block);
                        continue;
                    }

                    for (int d = 0; d < 6; d++)
                    {
                        if ((hidden & (1 << d)) != 0) continue;
                        mesh.Light = Lighting.Shining;
                        AddFullFace(mesh, d, offset, TileRect(Tile(look, d)));
                        if (Blocks.Get(id).Glow == 0) LightFace(mesh, world.Light, block + Directions[d], d);
                    }
                }
            }
        }

        /// <summary>Like <see cref="Build"/>, but only the water. That is quick enough to do all the time while it flows.</summary>
        public static void BuildWater(VoxelWorld world, BlockLooks looks, Vector2Int coord, MeshData mesh)
        {
            mesh.Clear();
            Chunk chunk = world.GetChunk(coord);
            if (chunk.WaterCount == 0) return;
            world.Light.Prepare(coord);
            BlockLook look = looks.Resolve(Blocks.Water, BlockLooks.Follow);
            int count = chunk.Layers * Chunk.Size * Chunk.Size;
            for (int i = 0; i < count; i++)
            {
                if (chunk.At(i) != Blocks.Water) continue;
                var place = new Vector3Int(i & Chunk.Mask, i >> (Chunk.Bits * 2), (i >> Chunk.Bits) & Chunk.Mask);
                AddLiquid(mesh, world, Blocks.Water, place + new Vector3Int(coord.x * Chunk.Size, 0, coord.y * Chunk.Size), place, look);
            }
        }

        /// <summary>
        /// Fills a mesh with only the plants of a chunk: two crossed pictures each, to be seen from both sides. Quick
        /// enough to do each time something grows.
        /// </summary>
        public static void BuildPlants(VoxelWorld world, BlockLooks looks, Vector2Int coord, MeshData mesh)
        {
            mesh.Clear();
            Chunk chunk = world.GetChunk(coord);
            if (chunk.Plants.Count == 0) return;
            world.Light.Prepare(coord);
            var corner = new Vector3Int(coord.x * Chunk.Size, 0, coord.y * Chunk.Size);
            foreach (KeyValuePair<int, byte> plant in chunk.Plants)
            {
                Vector3Int place = Chunk.Local(plant.Key);
                BlockLook look = looks.Resolve(chunk.At(plant.Key), chunk.GetLook(place.x, place.y, place.z));
                AddPlant(mesh, world.Light, corner + place, place, PlantShapes.Height(plant.Value), look.Side);
            }
        }

        /// <summary>Fills a mesh with only the glass of a chunk. Its pictures have see-through pixels and are seen from both sides.</summary>
        public static void BuildGlass(VoxelWorld world, BlockLooks looks, Vector2Int coord, MeshData mesh)
        {
            mesh.Clear();
            Chunk chunk = world.GetChunk(coord);
            if (chunk.GlassCount == 0) return;
            world.Light.Prepare(coord);
            int count = chunk.Layers * Chunk.Size * Chunk.Size;
            for (int i = 0; i < count; i++)
            {
                ushort id = chunk.At(i);
                if (!Blocks.Get(id).IsGlass) continue;
                Vector3Int place = Chunk.Local(i);
                Vector3Int block = place + new Vector3Int(coord.x * Chunk.Size, 0, coord.y * Chunk.Size);
                BlockLook look = looks.Resolve(id, chunk.GetLook(place.x, place.y, place.z));
                if (Blocks.Get(id).IsPane)
                {
                    AddPane(mesh, world, block, place, look);
                    continue;
                }
                for (int d = 0; d < 6; d++)
                {
                    // Glass next to glass looks like one piece.
                    if (world.GetBlock(block + Directions[d]) == id || Covers(world, block, d)) continue;
                    AddFullFace(mesh, d, place, TileRect(Tile(look, d)));
                    LightFace(mesh, world.Light, block + Directions[d], d);
                }
            }
        }

        static bool Covers(VoxelWorld world, Vector3Int block, int direction)
        {
            Vector3Int beside = block + Directions[direction];
            ushort id = world.GetBlock(beside);
            return id == Blocks.Carved ? world.GetCarved(beside).CoversSide(direction ^ 1) : Blocks.IsOpaque(id);
        }

        static void AddPane(MeshData mesh, VoxelWorld world, Vector3Int block, Vector3 offset, BlockLook look)
        {
            int sides = world.PaneSides(block), hidden = sides;
            for (int d = 0; d < 2; d++)
            {
                Vector3Int next = block + Directions[d];
                bool pane = Blocks.Get(world.GetBlock(next)).IsPane && (sides & ~world.PaneSides(next)) == 0;
                if (pane || Covers(world, block, d)) hidden |= 1 << d;
            }
            // Only the wide sides show the glass. The thin ones and the top show its edge.
            foreach (CarvedBlock.Quad quad in PaneShapes.Get(sides).Quads)
            {
                int d = quad.Direction;
                if (quad.Outer && (hidden & (1 << d)) != 0) continue;
                AddQuad(mesh, quad, offset, d < 2 || quad.Width <= PaneShapes.Thickness ? look.Top : look.Side);
                LightFace(mesh, world.Light, quad.Outer ? block + Directions[d] : block, d);
            }
        }

        /// <param name="height">How many rows of the picture stick out of the ground, counted from the top.</param>
        static void AddPlant(MeshData mesh, Lighting lighting, Vector3Int block, Vector3 offset, int height, int tile)
        {
            // Lit like the ground it stands on, or it would stick out.
            lighting.Corners(block, Ups[0], Rights[0], light);
            float size = height / (float)CarvedBlock.Size;
            Rect uv = UvRect(tile, 0f, 1f - size, 1f, size);

            // Moved a little and mirrored by chance, so a field doesn't show its rows.
            int roll = unchecked((int)((uint)(block.x * 73856093 ^ block.z * 19349663) * 2654435761u >> 16));
            const float reach = 0.4f, sway = 0.1f;
            Vector3 middle = offset + new Vector3(0.5f + ((roll & 7) / 3.5f - 1f) * sway, 0f, 0.5f + ((roll >> 3 & 7) / 3.5f - 1f) * sway);
            for (int i = 0; i < 2; i++)
            {
                var side = new Vector3(reach, 0f, i == 0 ? reach : -reach);
                bool mirrored = (roll >> (6 + i) & 1) != 0;
                float left = mirrored ? uv.xMax : uv.xMin, right = mirrored ? uv.xMin : uv.xMax;
                // Corner 0 of the ground is at low x and z and corner 2 is opposite. 1 and 3 lie on the other diagonal.
                Color32 near = light[i == 0 ? 0 : 1], far = light[i == 0 ? 2 : 3];
                int first = mesh.Vertices.Count;
                AddCorner(mesh, middle - side, new Vector2(left, uv.yMin), near);
                AddCorner(mesh, middle - side + Vector3.up * size, new Vector2(left, uv.yMax), near);
                AddCorner(mesh, middle + side + Vector3.up * size, new Vector2(right, uv.yMax), far);
                AddCorner(mesh, middle + side, new Vector2(right, uv.yMin), far);
                AddTriangles(mesh, first);
            }
        }

        static void AddCorner(MeshData mesh, Vector3 position, Vector2 uv, Color32 color)
        {
            mesh.Vertices.Add(position);
            mesh.Normals.Add(Vector3.up);
            mesh.Uvs.Add(uv);
            mesh.Colors.Add(color);
        }

        /// <summary>Adds the sides of a block of water or lava that don't touch more of it or a wall.</summary>
        static void AddLiquid(MeshData mesh, VoxelWorld world, ushort id, Vector3Int block, Vector3 offset, BlockLook look)
        {
            bool measured = false;
            for (int d = 0; d < 6; d++)
            {
                BlockType next = Blocks.Get(world.GetBlock(block + Directions[d]));
                // The surface lies a bit below the block above it, so that one doesn't cover it.
                if (next.Id == id || next.Opaque && d != 0) continue;
                if (!measured) MeasureSurface(world, id, block);
                measured = true;

                AddFace(mesh, d, offset + Corners[d][0], Vector2.one, UvRect(Tile(look, d), 0f, 0f, 1f, 1f));
                int first = mesh.Vertices.Count - 4;
                Vector2 low = mesh.Uvs[first];
                for (int i = 0; i < 4; i++)
                {
                    Vector3 corner = Corners[d][i];
                    if (corner.y == 0f) continue;
                    float height = surface[(int)corner.z * 2 + (int)corner.x];
                    mesh.Vertices[first + i] = offset + new Vector3(corner.x, height, corner.z);
                    if (d > 1) mesh.Uvs[first + i] = new Vector2(mesh.Uvs[first + i].x, Mathf.Lerp(low.y, mesh.Uvs[first + i].y, height));
                }
                LightFace(mesh, world.Light, block + Directions[d], d);
            }
        }

        // How high the surface is at the corners of a block, by x and then z.
        static readonly float[] surface = new float[4];
        static readonly float[] heights = new float[9];

        /// <summary>
        /// Finds how high water or lava stands at the four corners of a block. Water slopes from one block to the next, so
        /// each corner is as high as the blocks around it are on average.
        /// </summary>
        static void MeasureSurface(VoxelWorld world, ushort id, Vector3Int block)
        {
            float own = world.LiquidHeight(block);
            bool isFlat = id != Blocks.Water || own == 1f;
            for (int i = 0; i < 9 && !isFlat; i++)
            {
                Vector3Int next = block + new Vector3Int(i % 3 - 1, 0, i / 3 - 1);
                heights[i] = world.GetBlock(next) == id ? world.LiquidHeight(next) : 0f;
            }
            for (int corner = 0; corner < 4; corner++)
            {
                surface[corner] = own;
                if (isFlat) continue;
                float sum = 0f;
                int count = 0, first = corner / 2 * 3 + corner % 2;
                bool isFull = false;
                for (int i = 0; i < 4; i++)
                {
                    float height = heights[first + i / 2 * 3 + i % 2];
                    isFull |= height == 1f;
                    if (height == 0f) continue;
                    sum += height;
                    count++;
                }
                surface[corner] = isFull ? 1f : sum / count;
            }
        }

        // Chunks are built one at a time, so they can share these.
        static readonly Color32[] light = new Color32[4];
        // The chunks to the right, left, front and back.
        static readonly Chunk[] beside = new Chunk[4];

        /// <summary>Gives the face that was added last the light in front of it.</summary>
        static void LightFace(MeshData mesh, Lighting lighting, Vector3Int front, int direction)
        {
            lighting.Corners(front, Ups[direction], Rights[direction], light);
            int first = mesh.Colors.Count - 4;
            for (int i = 0; i < 4; i++) mesh.Colors[first + i] = light[i];
        }

        // The way from the first corner of each side to the second and to the last.
        static readonly Vector3Int[] Ups = WaysTo(1), Rights = WaysTo(3);

        static Vector3Int[] WaysTo(int corner)
        {
            var ways = new Vector3Int[6];
            for (int d = 0; d < 6; d++) ways[d] = Vector3Int.RoundToInt(Corners[d][corner] - Corners[d][0]);
            return ways;
        }

        /// <summary>Adds voxels in the space from 0 to 1, all with the same look.</summary>
        public static void AddShape(MeshData mesh, CarvedBlock shape, BlockLook look) =>
            AddCarved(mesh, null, look, shape, Vector3.zero, 0);

        /// <summary>Adds a picture as a thin plate, one pixel thick, facing the viewer in the space from 0 to 1.
        /// See-through pixels are left out.</summary>
        public static void AddPicture(MeshData mesh, Color32[] pixels, int tile)
        {
            const float pixel = 1f / CarvedBlock.Size;
            bool IsFilled(int x, int y) => ((x | y) & ~CarvedBlock.Mask) == 0 && pixels[y * CarvedBlock.Size + x].a > 127;
            for (int y = 0; y < CarvedBlock.Size; y++)
            for (int x = 0; x < CarvedBlock.Size; x++)
            {
                if (!IsFilled(x, y)) continue;
                var corner = new Vector3(x * pixel, y * pixel, 0.5f - pixel / 2f);
                // Every side has the colour from the middle of the pixel.
                Rect uv = UvRect(tile, (x + 0.25f) * pixel, (y + 0.25f) * pixel, pixel / 2f, pixel / 2f);
                for (int d = 0; d < 6; d++)
                    if (Directions[d].z != 0 || !IsFilled(x + Directions[d].x, y + Directions[d].y))
                        AddFace(mesh, d, corner + Corners[d][0] * pixel, Vector2.one * pixel, uv);
            }
        }

        /// <summary>Adds a small heap of a block's bits, in the space from 0 to 1.</summary>
        public static void AddBits(MeshData mesh, BlockLook look)
        {
            AddChip(mesh, new Vector3(0.24f, 0.24f, 0.7f), 0.4f, look, 1);
            AddChip(mesh, new Vector3(0.75f, 0.24f, 0.68f), 0.4f, look, 6);
            AddChip(mesh, new Vector3(0.5f, 0.24f, 0.22f), 0.4f, look, 11);
            AddChip(mesh, new Vector3(0.5f, 0.66f, 0.52f), 0.4f, look, 12);
        }

        /// <summary>Adds a small cube that shows a random part of a block's side.</summary>
        public static void AddChip(MeshData mesh, Vector3 middle, float size, BlockLook look, int part)
        {
            const float piece = 0.25f;
            Rect uv = UvRect(look.Side, part % 4 * piece, part / 4 % 4 * piece, piece, piece);
            for (int d = 0; d < 6; d++)
                AddFace(mesh, d, middle + (Corners[d][0] - Vector3.one * 0.5f) * size, Vector2.one * size, uv);
        }

        /// <summary>Adds a thin square that is seen from both sides and shows a few pixels of a block's top.</summary>
        public static void AddLeaf(MeshData mesh, FallingLeaf leaf, Vector3 middle, float size, BlockLook look)
        {
            // Squares of two pixels each. They stay away from the edge, which some styles draw darker.
            const int across = 6;
            const float piece = 2f / CarvedBlock.Size;
            Rect uv = UvRect(look.Top, (leaf.Part % across + 1) * piece, (leaf.Part / across % across + 1) * piece, piece, piece);

            float sin = Mathf.Sin(leaf.Turn), cos = Mathf.Cos(leaf.Turn);
            Vector3 up = new Vector3(sin, 0f, cos) * Mathf.Cos(leaf.Tip) + Vector3.up * Mathf.Sin(leaf.Tip);
            var right = new Vector3(cos, 0f, -sin);
            right = right * Mathf.Cos(leaf.Roll) + Vector3.Cross(up, right) * Mathf.Sin(leaf.Roll);
            Vector3 normal = Vector3.Cross(up, right);
            up *= size * leaf.Size;
            right *= size * leaf.Size;
            AddSquare(mesh, middle - (up + right) * 0.5f, up, right, normal, uv);
            AddSquare(mesh, middle - (up - right) * 0.5f, up, -right, -normal, uv);
        }

        /// <summary>
        /// Adds an arm that points up, in the space from 0 to 1. Its tile has the four sides next to each other in
        /// the lower 12 rows, fist up. Above those are the front of the fist and the other end, from the left.
        /// </summary>
        public static void AddArm(MeshData mesh, int tile)
        {
            var size = new Vector3(0.2f, 1f, 0.2f);
            Vector3 lowest = (Vector3.one - size) * 0.5f;
            for (int d = 0; d < 6; d++)
            {
                bool end = Directions[d].y != 0;
                Rect uv = end ? UvRect(tile, d * 0.25f, 0.75f, 0.25f, 0.25f) : UvRect(tile, (d - 2) * 0.25f, 0f, 0.25f, 0.75f);
                AddFace(mesh, d, lowest + Vector3.Scale(Corners[d][0], size), new Vector2(size.x, end ? size.z : size.y), uv);
            }
        }

        /// <summary>Adds a cube with a block's look, given by its lowest corner.</summary>
        public static void AddCube(MeshData mesh, Vector3 corner, float size, BlockLook look)
        {
            for (int d = 0; d < 6; d++)
                AddFace(mesh, d, corner + Corners[d][0] * size, Vector2.one * size, UvRect(Tile(look, d), 0f, 0f, 1f, 1f));
        }

        // Voxels use their own looks unless one is given for all of them, and the light of the mesh if the place isn't given.
        static void AddCarved(MeshData mesh, BlockLooks looks, BlockLook shared, CarvedBlock carved, Vector3 offset, int hidden,
            Lighting lighting = null, Vector3Int block = default)
        {
            foreach (CarvedBlock.Quad quad in carved.Quads)
            {
                int d = quad.Direction;
                if (quad.Outer && (hidden & (1 << d)) != 0) continue;
                bool shines = lighting != null && Blocks.Get(quad.Id).Glow > 0;
                if (shines) mesh.Light = Lighting.Shining;
                AddQuad(mesh, quad, offset, Tile(shared ?? looks.Resolve(quad.Id, quad.Look), d));
                // What is on the outside is lit from the block next to it, and the rest from in here.
                if (lighting != null && !shines) LightFace(mesh, lighting, quad.Outer ? block + Directions[d] : block, d);
            }
        }

        /// <summary>Adds one flat piece of a carved block with its part of a tile.</summary>
        static void AddQuad(MeshData mesh, CarvedBlock.Quad quad, Vector3 offset, int tile)
        {
            const float voxel = 1f / CarvedBlock.Size;
            int d = quad.Direction;
            Vector3 normal = Directions[d];
            Vector3 corner = Corners[d][0];
            Vector3 up = Corners[d][1] - corner, right = Corners[d][3] - corner;
            // The corner sits on the outside of the block. Push it in to this quad's layer.
            int depth = d % 2 == 0 ? CarvedBlock.Mask - quad.Layer : quad.Layer;
            Vector3 position = offset + corner + (right * quad.U + up * quad.V - normal * depth) * voxel;
            Rect uv = UvRect(tile, quad.U * voxel, quad.V * voxel, quad.Width * voxel, quad.Height * voxel);
            AddFace(mesh, d, position, new Vector2(quad.Width, quad.Height) * voxel, uv);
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

        internal static void AddFace(MeshData mesh, int direction, Vector3 bottomLeft, Vector2 size, Rect uv)
        {
            Vector3 up = (Corners[direction][1] - Corners[direction][0]) * size.y;
            Vector3 right = (Corners[direction][3] - Corners[direction][0]) * size.x;
            AddSquare(mesh, bottomLeft, up, right, Directions[direction], uv);
        }

        /// <summary>Adds the whole side of a block, given by its lowest corner.</summary>
        static void AddFullFace(MeshData mesh, int direction, Vector3 offset, Rect uv)
        {
            Vector3[] corners = Corners[direction];
            for (int i = 0; i < 4; i++) mesh.Vertices.Add(offset + corners[i]);
            FinishSquare(mesh, Directions[direction], uv);
        }

        static void AddSquare(MeshData mesh, Vector3 bottomLeft, Vector3 up, Vector3 right, Vector3 normal, Rect uv)
        {
            mesh.Vertices.Add(bottomLeft);
            mesh.Vertices.Add(bottomLeft + up);
            mesh.Vertices.Add(bottomLeft + up + right);
            mesh.Vertices.Add(bottomLeft + right);
            FinishSquare(mesh, normal, uv);
        }

        /// <summary>Adds everything else that belongs to the four corners that were added last.</summary>
        static void FinishSquare(MeshData mesh, Vector3 normal, Rect uv)
        {
            int first = mesh.Vertices.Count - 4;
            for (int i = 0; i < 4; i++)
            {
                mesh.Normals.Add(normal);
                mesh.Colors.Add(mesh.Light);
            }

            mesh.Uvs.Add(new Vector2(uv.xMin, uv.yMin));
            mesh.Uvs.Add(new Vector2(uv.xMin, uv.yMax));
            mesh.Uvs.Add(new Vector2(uv.xMax, uv.yMax));
            mesh.Uvs.Add(new Vector2(uv.xMax, uv.yMin));

            AddTriangles(mesh, first);
        }

        static void AddTriangles(MeshData mesh, int first)
        {
            mesh.Triangles.Add(first);
            mesh.Triangles.Add(first + 1);
            mesh.Triangles.Add(first + 2);
            mesh.Triangles.Add(first);
            mesh.Triangles.Add(first + 2);
            mesh.Triangles.Add(first + 3);
        }
    }
}
