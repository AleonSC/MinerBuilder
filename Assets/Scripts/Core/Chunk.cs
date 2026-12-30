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

        public ushort this[int x, int y, int z]
        {
            get => blocks[(y << (Bits * 2)) | (z << Bits) | x];
            set => blocks[(y << (Bits * 2)) | (z << Bits) | x] = value;
        }
    }
}
