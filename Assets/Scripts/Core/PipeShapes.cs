using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// The voxels that pipes are made of. Sides are numbered like <see cref="ChunkMesher.Directions"/>
    /// and given as bit masks: joined sides have an arm, ends are the arms that touch a chest, and
    /// pulls are the ends that take items out.
    /// </summary>
    public sealed class PipeShapes
    {
        // The tube is this many voxels wide around the middle of the block, with a gap inside for items.
        const int Low = 5, High = 10;
        // Sorting pipes have a bigger box in the middle.
        const int SorterLow = 3, SorterHigh = 12;

        readonly Dictionary<int, CarvedBlock> frames = new Dictionary<int, CarvedBlock>();
        readonly Dictionary<int, CarvedBlock> bodies = new Dictionary<int, CarvedBlock>();

        /// <summary>What you see: an open frame, so the items inside show.</summary>
        public CarvedBlock Frame(int joined, int ends, int pulls, bool sorter) => Find(frames, joined, ends, pulls, sorter, open: true);

        /// <summary>What you touch and aim at. Like the frame but filled in, so you can't aim through it.</summary>
        public CarvedBlock Body(int joined, int ends, int pulls, bool sorter) => Find(bodies, joined, ends, pulls, sorter, open: false);

        /// <summary>Which of these ends a voxel belongs to, or -1 if it is in the middle or on another arm.</summary>
        public static int EndAt(Vector3Int voxel, int ends, bool sorter)
        {
            int best = -1, nearest = sorter ? SorterLow : Low;
            for (int side = 0; side < 6; side++)
            {
                int depth = Depth(voxel, side);
                if ((ends & (1 << side)) == 0 || depth >= nearest) continue;
                best = side;
                nearest = depth;
            }
            return best;
        }

        static CarvedBlock Find(Dictionary<int, CarvedBlock> shapes, int joined, int ends, int pulls, bool sorter, bool open)
        {
            int key = joined | (ends << 6) | (pulls << 12) | (sorter ? 1 << 18 : 0);
            if (shapes.TryGetValue(key, out CarvedBlock shape)) return shape;

            shape = new CarvedBlock(Blocks.Air, BlockLooks.Follow);
            for (int y = 0; y < CarvedBlock.Size; y++)
            for (int z = 0; z < CarvedBlock.Size; z++)
            for (int x = 0; x < CarvedBlock.Size; x++)
                if (IsFilled(new Vector3Int(x, y, z), joined, ends, pulls, sorter, open)) shape.Set(x, y, z, Blocks.Pipe);
            shapes.Add(key, shape);
            return shape;
        }

        static bool IsFilled(Vector3Int voxel, int joined, int ends, int pulls, bool sorter, bool open)
        {
            if (IsWithin(voxel, Low, -1) && (!open || Rims(voxel, Low, High, -1) >= 2)) return true;
            if (sorter && IsWithin(voxel, SorterLow, -1) && (!open || Rims(voxel, SorterLow, SorterHigh, -1) >= 2)) return true;

            for (int side = 0; side < 6; side++)
            {
                int bit = 1 << side, axis = Axis(side), depth = Depth(voxel, side);
                if ((joined & bit) != 0 && depth < Low && IsWithin(voxel, Low, axis) && (!open || Rims(voxel, Low, High, axis) == 2)) return true;

                // A thin ring where items go in, a thick one where they are taken out.
                bool pull = (pulls & bit) != 0;
                if ((ends & bit) != 0 && depth < (!pull ? 1 : sorter ? SorterLow : 4) && IsWithin(voxel, pull ? 3 : 4, axis)
                    && (!open || !IsWithin(voxel, Low + 1, axis))) return true;
            }
            return false;
        }

        static int Axis(int side) => side < 2 ? 1 : side < 4 ? 0 : 2;

        /// <summary>Voxels between here and the outside of the block on one side.</summary>
        static int Depth(Vector3Int voxel, int side) => side % 2 == 0 ? CarvedBlock.Mask - voxel[Axis(side)] : voxel[Axis(side)];

        /// <summary>True if the voxel is at least this far from the outside, not counting one axis.</summary>
        static bool IsWithin(Vector3Int voxel, int margin, int skippedAxis)
        {
            for (int axis = 0; axis < 3; axis++)
                if (axis != skippedAxis && (voxel[axis] < margin || voxel[axis] > CarvedBlock.Mask - margin)) return false;
            return true;
        }

        static int Rims(Vector3Int voxel, int low, int high, int skippedAxis)
        {
            int rims = 0;
            for (int axis = 0; axis < 3; axis++)
                if (axis != skippedAxis && (voxel[axis] == low || voxel[axis] == high)) rims++;
            return rims;
        }
    }
}
