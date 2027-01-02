namespace MinerBuilder
{
    /// <summary>How tall plants are, and the voxels to aim at. They are drawn by <see cref="ChunkMesher.BuildPlants"/>.</summary>
    public static class PlantShapes
    {
        // In voxels.
        const int Low = 2, High = CarvedBlock.Size - 3;

        static readonly CarvedBlock[] shapes = new CarvedBlock[Growth.Stages + 1];

        /// <summary>The height in voxels at a stage. The last one fills the block.</summary>
        public static int Height(int stage) => CarvedBlock.Size - (Growth.Stages - stage) * 3;

        public static CarvedBlock Get(int stage) => shapes[stage] ??= Build(Height(stage));

        static CarvedBlock Build(int height)
        {
            var shape = new CarvedBlock(Blocks.Air, BlockLooks.Follow);
            for (int y = 0; y < height; y++)
            for (int z = Low; z <= High; z++)
            for (int x = Low; x <= High; x++) shape.Set(x, y, z, Blocks.TallGrass);
            return shape;
        }
    }
}
