using UnityEngine;

namespace MinerBuilder
{
    /// <summary>The voxels of a torch: a stick with a flame on top, standing on the ground or held by a wall.</summary>
    public static class TorchShapes
    {
        // In voxels. The flame is a bit wider than the stick.
        const int StickLow = 7, StickHigh = 8, StickTop = 8;
        const int FlameLow = 6, FlameHigh = 9, FlameTop = 11;
        /// <summary>How far over and how high up it is when it hangs on a wall.</summary>
        const int Aside = 6, Raised = 3;

        // One for the ground and one for each wall.
        static readonly CarvedBlock[] shapes = new CarvedBlock[6];

        /// <param name="holder">The side it is held from, numbered like <see cref="ChunkMesher.Directions"/>.</param>
        public static CarvedBlock Get(int holder) => shapes[holder < 2 ? 1 : holder] ??= Build(holder);

        /// <summary>How many voxels it is moved from where it stands on the ground.</summary>
        public static Vector3Int Move(int holder) => holder < 2 ? Vector3Int.zero : ChunkMesher.Directions[holder] * Aside + Vector3Int.up * Raised;

        static CarvedBlock Build(int holder)
        {
            Vector3Int move = Move(holder);
            var shape = new CarvedBlock(Blocks.Air, BlockLooks.Follow);
            for (int y = 0; y <= FlameTop; y++)
            {
                int low = y < StickTop ? StickLow : FlameLow, high = y < StickTop ? StickHigh : FlameHigh;
                for (int z = low; z <= high; z++)
                for (int x = low; x <= high; x++) shape.Set(x + move.x, y + move.y, z + move.z, Blocks.Torch);
            }
            return shape;
        }
    }
}
