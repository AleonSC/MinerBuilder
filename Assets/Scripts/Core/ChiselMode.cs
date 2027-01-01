using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    public enum ChiselShape { Cube, AlignedCube, Line, Plane, ConnectedPlane, Extrude, Sphere, DrawnBox, DrawnLine, DrawnWall, Replace }

    /// <summary>Which bits one click of a chisel cuts, or one click with bits fills.</summary>
    public sealed class ChiselMode
    {
        /// <summary>Longest side in voxels of anything drawn by dragging.</summary>
        public const int MaxDrawn = 4 * CarvedBlock.Size;

        /// <summary>Every mode. Those with the same shape follow each other, smallest first.</summary>
        public static readonly IReadOnlyList<ChiselMode> All = CreateAll();
        public static readonly ChiselMode Default = Find(ChiselShape.AlignedCube, 4);

        public readonly ChiselShape Shape;
        /// <summary>Width, depth or diameter in voxels. 0 if the shape has no sizes.</summary>
        public readonly int Size;

        ChiselMode(ChiselShape shape, int size)
        {
            Shape = shape;
            Size = size;
        }

        public string Name => Size > 0 ? $"{NameOf(Shape)} {Size}" : NameOf(Shape);

        /// <summary>True if it goes from where the button is pressed to where it is let go.</summary>
        public bool IsDrawn => Shape == ChiselShape.DrawnBox || Shape == ChiselShape.DrawnLine || Shape == ChiselShape.DrawnWall;

        public static ChiselMode Find(ChiselShape shape, int size)
        {
            foreach (ChiselMode mode in All)
                if (mode.Shape == shape && mode.Size == size) return mode;
            return null;
        }

        public static string NameOf(ChiselShape shape)
        {
            switch (shape)
            {
                case ChiselShape.AlignedCube: return "Aligned Cube";
                case ChiselShape.ConnectedPlane: return "Connected Plane";
                case ChiselShape.DrawnBox: return "Drawn Box";
                case ChiselShape.DrawnLine: return "Drawn Line";
                case ChiselShape.DrawnWall: return "Drawn Wall";
                default: return shape.ToString();
            }
        }

        static List<ChiselMode> CreateAll()
        {
            var all = new List<ChiselMode>();
            void Add(ChiselShape shape, params int[] sizes)
            {
                foreach (int size in sizes) all.Add(new ChiselMode(shape, size));
            }
            Add(ChiselShape.Cube, 1, 2, 4, 8);
            Add(ChiselShape.AlignedCube, 2, 4, 8, 16);
            Add(ChiselShape.Line, 1, 2, 4, 8);
            Add(ChiselShape.Plane, 1, 2, 4, 8);
            Add(ChiselShape.ConnectedPlane, 1, 2, 4, 8);
            Add(ChiselShape.Extrude, 1, 2, 4, 8);
            Add(ChiselShape.Sphere, 4, 8, 16);
            Add(ChiselShape.DrawnBox, 0);
            Add(ChiselShape.DrawnLine, 0);
            Add(ChiselShape.DrawnWall, 3, 5, 7);
            Add(ChiselShape.Replace, 0);
            return all;
        }

        /// <summary>
        /// Lists the voxels this mode works on. Some may already be empty or full. Cutting and filling use
        /// the same shapes: a solid target means cutting, an empty one filling.
        /// </summary>
        /// <param name="target">The voxel aimed at, or where a drag began.</param>
        /// <param name="inward">One step further from the face that was hit: into the block when cutting, away from it when filling.</param>
        /// <param name="end">Where a drag is now. Only used by drawn shapes.</param>
        public void Select(VoxelWorld world, Vector3Int target, Vector3Int inward, Vector3Int end, List<Vector3Int> into)
        {
            into.Clear();
            int axis = inward.x != 0 ? 0 : inward.y != 0 ? 1 : 2;
            Vector3Int block = VoxelWorld.BlockOfVoxel(target);
            Vector3Int blockCorner = block * CarvedBlock.Size;
            switch (Shape)
            {
                case ChiselShape.Cube:
                    Vector3Int corner = target - Vector3Int.one * (Size / 2);
                    corner[axis] = inward[axis] > 0 ? target[axis] : target[axis] - Size + 1;
                    AddBox(corner, corner + Vector3Int.one * (Size - 1), into);
                    break;
                case ChiselShape.AlignedCube:
                    Vector3Int cell = new Vector3Int(target.x & -Size, target.y & -Size, target.z & -Size);
                    AddBox(cell, cell + Vector3Int.one * (Size - 1), into);
                    break;
                case ChiselShape.Line:
                    SelectLine(world, target, inward, axis, block, into);
                    break;
                case ChiselShape.Plane:
                    for (int depth = 0; depth < Size; depth++)
                    {
                        Vector3Int low = blockCorner, high = blockCorner + Vector3Int.one * CarvedBlock.Mask;
                        low[axis] = high[axis] = target[axis] + inward[axis] * depth;
                        if (VoxelWorld.BlockOfVoxel(low) != block) break;
                        AddBox(low, high, into);
                    }
                    break;
                case ChiselShape.ConnectedPlane:
                    SelectConnected(world, target, inward, axis, into);
                    break;
                case ChiselShape.Extrude:
                    SelectExtrusion(world, target, inward, axis, into);
                    break;
                case ChiselShape.Sphere:
                    SelectSphere(target, inward, axis, into);
                    break;
                case ChiselShape.DrawnBox:
                    end = Limit(target, end);
                    AddBox(Vector3Int.Min(target, end), Vector3Int.Max(target, end), into);
                    break;
                case ChiselShape.DrawnLine:
                    AddLine(target, Limit(target, end), into);
                    break;
                case ChiselShape.DrawnWall:
                    SelectWall(target, Limit(target, end), axis, into);
                    break;
                case ChiselShape.Replace:
                    ushort id = world.GetVoxel(target);
                    AddBox(blockCorner, blockCorner + Vector3Int.one * CarvedBlock.Mask, into);
                    into.RemoveAll(voxel => world.GetVoxel(voxel) != id);
                    break;
            }
        }

        /// <summary>Goes on to the far side of the block. Filling also stops at the first solid voxel in the middle.</summary>
        void SelectLine(VoxelWorld world, Vector3Int target, Vector3Int inward, int axis, Vector3Int block, List<Vector3Int> into)
        {
            bool filling = world.GetVoxel(target) == Blocks.Air;
            for (Vector3Int middle = target; VoxelWorld.BlockOfVoxel(middle) == block; middle += inward)
            {
                if (filling && world.GetVoxel(middle) != Blocks.Air) return;
                Vector3Int low = middle - Vector3Int.one * (Size / 2);
                Vector3Int high = low + Vector3Int.one * (Size - 1);
                low[axis] = high[axis] = middle[axis];
                AddBox(low, high, into);
            }
        }

        /// <summary>Everything of the target's kind that touches it on this face of the block, and the same kind right behind it.</summary>
        void SelectConnected(VoxelWorld world, Vector3Int target, Vector3Int inward, int axis, List<Vector3Int> into)
        {
            ushort id = world.GetVoxel(target);
            Flood(target, axis, voxel => world.GetVoxel(voxel) == id, into);
            Deepen(world, id, inward, into);
        }

        /// <summary>The open surface around the target, of one kind: pushed in when cutting, built out when filling.</summary>
        void SelectExtrusion(VoxelWorld world, Vector3Int target, Vector3Int inward, int axis, List<Vector3Int> into)
        {
            bool filling = world.GetVoxel(target) == Blocks.Air;
            Vector3Int surface = filling ? target - inward : target;
            Vector3Int outside = filling ? inward : -inward;
            ushort id = world.GetVoxel(surface);
            Flood(surface, axis, voxel => world.GetVoxel(voxel) == id && world.GetVoxel(voxel + outside) == Blocks.Air, into);
            if (filling)
                for (int i = 0; i < into.Count; i++) into[i] += inward;
            Deepen(world, filling ? Blocks.Air : id, inward, into);
        }

        /// <summary>Adds what lies behind each voxel, for as long as it is the same kind and in the same block.</summary>
        void Deepen(VoxelWorld world, ushort id, Vector3Int inward, List<Vector3Int> into)
        {
            int surface = into.Count;
            for (int i = 0; i < surface; i++)
            {
                Vector3Int block = VoxelWorld.BlockOfVoxel(into[i]);
                for (int depth = 1; depth < Size; depth++)
                {
                    Vector3Int voxel = into[i] + inward * depth;
                    if (VoxelWorld.BlockOfVoxel(voxel) != block || world.GetVoxel(voxel) != id) break;
                    into.Add(voxel);
                }
            }
        }

        /// <summary>Spreads out sideways from a voxel, in one layer of its block.</summary>
        static void Flood(Vector3Int start, int axis, System.Predicate<Vector3Int> belongs, List<Vector3Int> into)
        {
            Vector3Int block = VoxelWorld.BlockOfVoxel(start);
            var seen = new HashSet<Vector3Int> { start };
            if (belongs(start)) into.Add(start);
            for (int next = 0; next < into.Count; next++)
                for (int side = 0; side < 4; side++)
                {
                    Vector3Int voxel = into[next];
                    voxel[(axis + 1 + side / 2) % 3] += side % 2 * 2 - 1;
                    if (VoxelWorld.BlockOfVoxel(voxel) == block && seen.Add(voxel) && belongs(voxel)) into.Add(voxel);
                }
        }

        /// <summary>The middle lies on the face that was hit, so a cut leaves a round bowl and filling makes a dome.</summary>
        void SelectSphere(Vector3Int target, Vector3Int inward, int axis, List<Vector3Int> into)
        {
            Vector3Int middle = target;
            if (inward[axis] < 0) middle[axis]++;
            int radius = Size / 2;
            AddBox(middle - Vector3Int.one * radius, middle + Vector3Int.one * (radius - 1), into);
            into.RemoveAll(voxel => (voxel - middle + Vector3.one * 0.5f).sqrMagnitude > radius * radius);
        }

        /// <summary>A thick line along the face where the drag began, as tall as the drag went away from that face.</summary>
        void SelectWall(Vector3Int start, Vector3Int end, int axis, List<Vector3Int> into)
        {
            int low = Mathf.Min(start[axis], end[axis]), high = Mathf.Max(start[axis], end[axis]);
            end[axis] = start[axis];
            var path = new List<Vector3Int>();
            AddLine(start, end, path);

            var seen = new HashSet<Vector3Int>();
            int reach = Size / 2;
            foreach (Vector3Int step in path)
            for (int a = -reach; a <= reach; a++)
            for (int b = -reach; b <= reach; b++)
            {
                Vector3Int voxel = step;
                voxel[(axis + 1) % 3] += a;
                voxel[(axis + 2) % 3] += b;
                if (!seen.Add(voxel)) continue;
                for (voxel[axis] = low; voxel[axis] <= high; voxel[axis]++) into.Add(voxel);
            }
        }

        static Vector3Int Limit(Vector3Int start, Vector3Int end)
        {
            Vector3Int most = Vector3Int.one * (MaxDrawn - 1);
            end.Clamp(start - most, start + most);
            return end;
        }

        static void AddLine(Vector3Int from, Vector3Int to, List<Vector3Int> into)
        {
            Vector3Int way = to - from;
            int steps = Mathf.Max(Mathf.Abs(way.x), Mathf.Abs(way.y), Mathf.Abs(way.z));
            for (int i = 0; i <= steps; i++)
                into.Add(steps == 0 ? from : from + Vector3Int.RoundToInt((Vector3)way * i / steps));
        }

        static void AddBox(Vector3Int low, Vector3Int high, List<Vector3Int> into)
        {
            for (int y = low.y; y <= high.y; y++)
            for (int z = low.z; z <= high.z; z++)
            for (int x = low.x; x <= high.x; x++)
                into.Add(new Vector3Int(x, y, z));
        }
    }
}
