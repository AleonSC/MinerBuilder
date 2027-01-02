namespace MinerBuilder
{
    /// <summary>The voxels of a glass pane: a thin wall through the middle of the block with an arm to each side it joins.</summary>
    public static class PaneShapes
    {
        /// <summary>How many voxels thick a pane is.</summary>
        public const int Thickness = 2;
        const int Low = (CarvedBlock.Size - Thickness) / 2, High = Low + Thickness - 1;

        // One for each way of joining the four sides.
        static readonly CarvedBlock[] shapes = new CarvedBlock[16];

        /// <param name="sides">The sides it reaches, as bits numbered like <see cref="ChunkMesher.Directions"/>. Alone it is a post.</param>
        public static CarvedBlock Get(int sides) => shapes[sides >> 2] ??= Build(sides);

        static CarvedBlock Build(int sides)
        {
            var shape = new CarvedBlock(Blocks.Air, BlockLooks.Follow);
            for (int z = 0; z < CarvedBlock.Size; z++)
            for (int x = 0; x < CarvedBlock.Size; x++)
            {
                bool acrossX = z >= Low && z <= High, acrossZ = x >= Low && x <= High;
                bool filled = acrossX && acrossZ
                    || acrossX && Reaches(sides, x > High ? 2 : 3)
                    || acrossZ && Reaches(sides, z > High ? 4 : 5);
                for (int y = 0; filled && y < CarvedBlock.Size; y++) shape.Set(x, y, z, Blocks.GlassPane);
            }
            return shape;
        }

        static bool Reaches(int sides, int side) => (sides & (1 << side)) != 0;
    }
}
