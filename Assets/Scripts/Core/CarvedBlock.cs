using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// A block that has been cut into 16x16x16 voxels, one per texture pixel. Each voxel has its own
    /// kind and look. Only blocks that are neither whole nor empty are stored this way.
    /// </summary>
    public sealed class CarvedBlock
    {
        public const int Bits = 4;
        /// <summary>Voxels along each edge of a block.</summary>
        public const int Size = 1 << Bits;
        public const int Mask = Size - 1;
        /// <summary>Voxels in a whole block.</summary>
        public const int Volume = Size * Size * Size;

        struct Material
        {
            public ushort Id;
            public byte Look;
            public int Count;
        }

        /// <summary>A rectangle of visible voxel faces that share a kind and look.</summary>
        public struct Quad
        {
            public byte Direction, Layer, U, V, Width, Height;
            public ushort Id;
            public byte Look;
            /// <summary>True on the outside of the block, where the block next door can hide it.</summary>
            public bool Outer;
        }

        readonly byte[] cells = new byte[Volume];
        // Entry 0 is air. An entry whose count drops to 0 gets reused.
        readonly List<Material> materials = new List<Material>();
        readonly List<Quad> quads = new List<Quad>();
        int coveredSides;
        bool quadsStale = true;

        /// <summary>Starts out completely filled, or empty if the block is air.</summary>
        public CarvedBlock(ushort id, byte look)
        {
            materials.Add(new Material { Count = Volume });
            if (id == Blocks.Air) return;
            materials[0] = default;
            materials.Add(new Material { Id = id, Look = look, Count = Volume });
            Array.Fill(cells, (byte)1);
        }

        CarvedBlock() { }

        /// <summary>Makes one out of the kind of each voxel, by x first, then z, then y. Gets its surface ready too.</summary>
        internal static CarvedBlock From(byte[] kinds)
        {
            var carved = new CarvedBlock();
            carved.materials.Add(default);
            var places = new int[byte.MaxValue + 1];
            for (int cell = 0; cell < Volume; cell++)
            {
                int kind = kinds[cell];
                if (kind != Blocks.Air && places[kind] == 0) places[kind] = carved.FindOrAdd((ushort)kind, BlockLooks.Follow, reuseEmpty: false);
                carved.cells[cell] = (byte)places[kind];
                carved.AddCount(places[kind], 1);
            }
            carved.RefreshQuads();
            return carved;
        }

        /// <summary>Another block with the same voxels, to change without changing this. Mines use the same one in many places.</summary>
        public CarvedBlock Copy()
        {
            var copy = new CarvedBlock { coveredSides = coveredSides, quadsStale = quadsStale };
            Array.Copy(cells, copy.cells, Volume);
            copy.materials.AddRange(materials);
            copy.quads.AddRange(quads);
            return copy;
        }

        /// <summary>The light level of the brightest voxels in it, or 0 if none shine.</summary>
        public int Glow
        {
            get
            {
                int glow = 0;
                foreach (Material material in materials)
                    if (material.Count > 0) glow = Mathf.Max(glow, Blocks.Get(material.Id).Glow);
                return glow;
            }
        }

        public bool IsSolid(int x, int y, int z) => cells[Index(x, y, z)] != 0;
        public ushort GetBlock(int x, int y, int z) => materials[cells[Index(x, y, z)]].Id;
        public byte GetLook(int x, int y, int z) => materials[cells[Index(x, y, z)]].Look;

        /// <summary>Changes one voxel. Returns false in the unlikely case of over 255 different voxels in a block.</summary>
        public bool Set(int x, int y, int z, ushort id, byte look = BlockLooks.Follow)
        {
            int material = id == Blocks.Air ? 0 : FindOrAdd(id, look);
            if (material < 0) return false;
            int cell = Index(x, y, z);
            AddCount(cells[cell], -1);
            AddCount(material, 1);
            cells[cell] = (byte)material;
            quadsStale = true;
            return true;
        }

        /// <summary>Changes the look of every voxel of one kind.</summary>
        public void SetLook(ushort id, byte look)
        {
            // Two entries can turn into the same thing here, so move their voxels to the first one.
            int target = -1;
            for (int i = 1; i < materials.Count; i++)
            {
                if (materials[i].Id != id || materials[i].Count == 0) continue;
                if (target < 0)
                {
                    target = i;
                    continue;
                }
                for (int cell = 0; cell < cells.Length; cell++)
                    if (cells[cell] == i) cells[cell] = (byte)target;
                AddCount(target, materials[i].Count);
                AddCount(i, -materials[i].Count);
            }
            if (target < 0) return;
            Material changed = materials[target];
            changed.Look = look;
            materials[target] = changed;
            quadsStale = true;
        }

        /// <summary>True if every voxel is the same, so this can go back to being a plain block or air.</summary>
        public bool IsUniform(out ushort id, out byte look)
        {
            foreach (Material material in materials)
            {
                if (material.Count != Volume) continue;
                id = material.Id;
                look = material.Look;
                return true;
            }
            id = Blocks.Air;
            look = BlockLooks.Follow;
            return false;
        }

        /// <summary>True if one side has no holes, so it hides whatever is behind it.</summary>
        public bool CoversSide(int direction)
        {
            RefreshQuads();
            return (coveredSides & (1 << direction)) != 0;
        }

        /// <summary>The visible surface. Rebuilt only after a change.</summary>
        public IReadOnlyList<Quad> Quads
        {
            get
            {
                RefreshQuads();
                return quads;
            }
        }

        public void Write(BinaryWriter writer, BlockLooks looks)
        {
            writer.Write((byte)(materials.Count - 1));
            for (int i = 1; i < materials.Count; i++)
            {
                writer.Write(Blocks.Get(materials[i].Id).Name);
                writer.Write(looks.NameOf(materials[i].Id, materials[i].Look));
            }
            writer.Write(cells);
        }

        /// <summary>Voxels whose kind no longer exists turn into air. Lost looks follow their kind.</summary>
        public static CarvedBlock Read(BinaryReader reader, BlockLooks looks)
        {
            var saved = new Material[reader.ReadByte() + 1];
            for (int i = 1; i < saved.Length; i++)
            {
                string block = reader.ReadString();
                string look = reader.ReadString();
                if (Blocks.TryFind(block, out ushort id)) saved[i] = new Material { Id = id, Look = looks.Find(id, look) };
            }

            var carved = new CarvedBlock();
            carved.materials.Add(default);
            var remap = new int[saved.Length];
            for (int i = 1; i < saved.Length; i++)
                remap[i] = saved[i].Id == Blocks.Air ? 0 : carved.FindOrAdd(saved[i].Id, saved[i].Look, reuseEmpty: false);

            for (int cell = 0; cell < Volume; cell++)
            {
                byte index = reader.ReadByte();
                if (index >= saved.Length) throw new InvalidDataException("The chunk file is damaged.");
                carved.cells[cell] = (byte)remap[index];
                carved.AddCount(remap[index], 1);
            }
            return carved;
        }

        static int Index(int x, int y, int z) => (y << (Bits * 2)) | (z << Bits) | x;

        int FindOrAdd(ushort id, byte look, bool reuseEmpty = true)
        {
            int empty = -1;
            for (int i = 1; i < materials.Count; i++)
            {
                if (materials[i].Id == id && materials[i].Look == look && (materials[i].Count > 0 || !reuseEmpty)) return i;
                if (materials[i].Count == 0) empty = i;
            }

            var added = new Material { Id = id, Look = look };
            if (reuseEmpty && empty > 0)
            {
                materials[empty] = added;
                return empty;
            }
            if (materials.Count > byte.MaxValue) return -1;
            materials.Add(added);
            return materials.Count - 1;
        }

        void AddCount(int index, int amount)
        {
            Material material = materials[index];
            material.Count += amount;
            materials[index] = material;
        }

        void RefreshQuads()
        {
            if (!quadsStale) return;
            quadsStale = false;
            quads.Clear();
            coveredSides = 0;
            for (int direction = 0; direction < 6; direction++)
            for (int layer = 0; layer < Size; layer++)
                AddLayer(direction, layer);
        }

        // Finds the visible faces in one flat layer and joins neighbours into the largest rectangles it can.
        void AddLayer(int direction, int layer)
        {
            FaceGrid grid = FaceGrid.All[direction];
            bool outer = layer == (grid.Front > 0 ? Size - 1 : 0);
            int start = grid.Start + layer * Math.Abs(grid.Front);
            Span<byte> visible = stackalloc byte[Size * Size];
            int count = 0;

            for (int v = 0; v < Size; v++)
            for (int u = 0; u < Size; u++)
            {
                int cell = start + u * grid.Right + v * grid.Up;
                bool hidden = !outer && cells[cell + grid.Front] != 0;
                byte material = hidden ? (byte)0 : cells[cell];
                visible[v * Size + u] = material;
                if (material != 0) count++;
            }
            if (count == 0) return;
            if (outer && count == Size * Size) coveredSides |= 1 << direction;

            for (int v = 0; v < Size; v++)
            for (int u = 0; u < Size; u++)
            {
                byte material = visible[v * Size + u];
                if (material == 0) continue;

                int width = 1;
                while (u + width < Size && visible[v * Size + u + width] == material) width++;
                int height = 1;
                while (v + height < Size && RowMatches(visible.Slice((v + height) * Size + u, width), material)) height++;
                for (int row = 0; row < height; row++) visible.Slice((v + row) * Size + u, width).Clear();

                quads.Add(new Quad
                {
                    Direction = (byte)direction, Layer = (byte)layer, Outer = outer,
                    U = (byte)u, V = (byte)v, Width = (byte)width, Height = (byte)height,
                    Id = materials[material].Id, Look = materials[material].Look,
                });
            }
        }

        static bool RowMatches(Span<byte> row, byte material)
        {
            foreach (byte other in row)
                if (other != material) return false;
            return true;
        }

        /// <summary>How to walk the voxels of a side so that they line up with its texture.</summary>
        sealed class FaceGrid
        {
            public static readonly FaceGrid[] All = Create();

            /// <summary>Cell index of the texture's bottom left corner in layer 0.</summary>
            public int Start;
            /// <summary>Index steps for one voxel right or up on the texture, and one out of the face.</summary>
            public int Right, Up, Front;

            static FaceGrid[] Create()
            {
                var grids = new FaceGrid[6];
                for (int d = 0; d < 6; d++)
                {
                    Vector3 origin = ChunkMesher.FaceCorner(d, 0);
                    Vector3 up = ChunkMesher.FaceCorner(d, 1) - origin;
                    Vector3 right = ChunkMesher.FaceCorner(d, 3) - origin;
                    var grid = new FaceGrid { Right = Step(right), Up = Step(up), Front = Step(ChunkMesher.Directions[d]) };
                    for (int axis = 0; axis < 3; axis++)
                        if (right[axis] + up[axis] < 0f) grid.Start += Mask * Stride(axis);
                    grids[d] = grid;
                }
                return grids;
            }

            static int Stride(int axis) => axis == 0 ? 1 : axis == 1 ? Size * Size : Size;
            static int Step(Vector3 v) => (int)(v.x * Stride(0) + v.y * Stride(1) + v.z * Stride(2));
        }
    }
}
