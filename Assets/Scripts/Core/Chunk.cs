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

        public ushort this[int x, int y, int z]
        {
            get => blocks[Index(x, y, z)];
            set => blocks[Index(x, y, z)] = value;
        }

        /// <summary>The look picked for one block. See <see cref="BlockLooks"/> for what the number means.</summary>
        public byte GetLook(int x, int y, int z) => looks[Index(x, y, z)];
        public void SetLook(int x, int y, int z, byte look) => looks[Index(x, y, z)] = look;

        static int Index(int x, int y, int z) => (y << (Bits * 2)) | (z << Bits) | x;
    }
}
