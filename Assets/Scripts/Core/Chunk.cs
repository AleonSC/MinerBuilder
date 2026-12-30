using System;
using System.Collections.Generic;

namespace MinerBuilder
{
    /// <summary>A full-height column of blocks. Data only, no rendering.</summary>
    public sealed class Chunk
    {
        public const int Bits = 4;
        public const int Size = 1 << Bits;
        public const int Mask = Size - 1;
        public const int Height = 64;

        readonly ushort[] blocks = new ushort[Size * Size * Height];
        readonly byte[] looks = new byte[Size * Size * Height];
        readonly Dictionary<int, CarvedBlock> carved = new Dictionary<int, CarvedBlock>();
        readonly Dictionary<int, Inventory> containers = new Dictionary<int, Inventory>();

        /// <summary>Raised when the items in any container change.</summary>
        public event Action ContentsChanged;

        public ushort this[int x, int y, int z]
        {
            get => blocks[Index(x, y, z)];
            set
            {
                int index = Index(x, y, z);
                if (blocks[index] == Blocks.Carved) carved.Remove(index);
                // Setting the same block again, to change its look, keeps what is inside.
                if (blocks[index] != value) containers.Remove(index);
                blocks[index] = value;
            }
        }

        /// <summary>The look picked for one block. See <see cref="BlockLooks"/> for what the number means.</summary>
        public byte GetLook(int x, int y, int z) => looks[Index(x, y, z)];
        public void SetLook(int x, int y, int z, byte look) => looks[Index(x, y, z)] = look;

        /// <summary>The voxels at a place, or null if it holds a plain block or air.</summary>
        public CarvedBlock GetCarved(int x, int y, int z) => carved.TryGetValue(Index(x, y, z), out CarvedBlock block) ? block : null;

        /// <summary>Stores voxels, or the plain block or air they add up to.</summary>
        public void SetCarved(int x, int y, int z, CarvedBlock block)
        {
            if (block.IsUniform(out ushort id, out byte look))
            {
                this[x, y, z] = id;
                SetLook(x, y, z, look);
                return;
            }
            this[x, y, z] = Blocks.Carved;
            SetLook(x, y, z, BlockLooks.Follow);
            carved[Index(x, y, z)] = block;
        }

        /// <summary>The items in a block such as a chest, or null if this block can't hold any.</summary>
        public Inventory GetContainer(int x, int y, int z)
        {
            int index = Index(x, y, z);
            if (containers.TryGetValue(index, out Inventory container)) return container;
            int slots = Blocks.Get(blocks[index]).Slots;
            if (slots == 0) return null;

            container = new Inventory(slots);
            container.Changed += () => ContentsChanged?.Invoke();
            containers.Add(index, container);
            return container;
        }

        static int Index(int x, int y, int z) => (y << (Bits * 2)) | (z << Bits) | x;
    }
}
