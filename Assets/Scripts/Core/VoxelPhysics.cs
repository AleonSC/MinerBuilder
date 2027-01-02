using UnityEngine;

namespace MinerBuilder
{
    public struct VoxelHit
    {
        /// <summary>The block that was hit.</summary>
        public Vector3Int Block;
        /// <summary>The voxel that was hit, counted in voxels. See <see cref="VoxelWorld.BlockOfVoxel"/>.</summary>
        public Vector3Int Voxel;
        /// <summary>Kind and look of what was hit. For a carved block, those of the voxel.</summary>
        public ushort Id;
        public byte Look;
        /// <summary>Points out of the face that was hit.</summary>
        public Vector3Int Normal;
        public float Distance;
    }

    /// <summary>Raycasts and box movement straight against block data, with no colliders.</summary>
    public static class VoxelPhysics
    {
        /// <summary>Gap kept between a moving box and the blocks it touches.</summary>
        const float Skin = 0.001f;

        // Vertical first, so stepping off an edge or landing settles before sideways movement.
        static readonly int[] MoveOrder = { 1, 0, 2 };

        /// <summary>Steps cell by cell along the ray to the first solid block.</summary>
        public static bool Raycast(VoxelWorld world, Vector3 origin, Vector3 direction, float maxDistance, out VoxelHit hit)
        {
            direction = direction.normalized;
            Vector3Int cell = Vector3Int.FloorToInt(origin);
            Vector3Int step = default, normal = default;
            Vector3 next = default, delta = default;

            for (int i = 0; i < 3; i++)
            {
                float d = direction[i];
                step[i] = d > 0f ? 1 : -1;
                delta[i] = d == 0f ? float.PositiveInfinity : Mathf.Abs(1f / d);
                float toEdge = d > 0f ? cell[i] + 1 - origin[i] : origin[i] - cell[i];
                next[i] = d == 0f ? float.PositiveInfinity : toEdge * delta[i];
            }

            float distance = 0f;
            while (distance <= maxDistance)
            {
                BlockType block = Blocks.Get(world.GetBlock(cell));
                if (block.Solid || block.IsTorch)
                {
                    hit = new VoxelHit { Block = cell, Normal = normal, Distance = distance };
                    if (HitVoxel(world, origin, direction, ref hit)) return hit.Distance <= maxDistance;
                }

                int axis = next.x < next.y ? (next.x < next.z ? 0 : 2) : (next.y < next.z ? 1 : 2);
                distance = next[axis];
                next[axis] += delta[axis];
                cell[axis] += step[axis];
                normal = default;
                normal[axis] = -step[axis];
            }

            hit = default;
            return false;
        }

        /// <summary>
        /// Fills in the voxel for a ray that has reached a block. Returns false if the block isn't a
        /// full cube and the ray misses it.
        /// </summary>
        static bool HitVoxel(VoxelWorld world, Vector3 origin, Vector3 direction, ref VoxelHit hit)
        {
            Vector3Int corner = hit.Block * CarvedBlock.Size;
            Vector3 entry = (origin + direction * hit.Distance - hit.Block) * CarvedBlock.Size;
            Vector3Int cell = Vector3Int.FloorToInt(entry);
            // Rounding can put the entry point just outside.
            cell.Clamp(Vector3Int.zero, Vector3Int.one * CarvedBlock.Mask);

            CarvedBlock carved = world.GetShape(hit.Block);
            hit.Id = world.GetBlock(hit.Block);
            hit.Look = world.GetLook(hit.Block);
            if (carved == null)
            {
                hit.Voxel = corner + cell;
                return true;
            }

            float travelled = 0f;
            while (!carved.IsSolid(cell.x, cell.y, cell.z))
            {
                int axis = 0;
                float nearest = float.PositiveInfinity;
                for (int i = 0; i < 3; i++)
                {
                    if (direction[i] == 0f) continue;
                    float edge = direction[i] > 0f ? cell[i] + 1 : cell[i];
                    float distance = (edge - entry[i]) / direction[i];
                    if (distance >= nearest) continue;
                    nearest = distance;
                    axis = i;
                }

                int step = direction[axis] > 0f ? 1 : -1;
                travelled = Mathf.Max(travelled, nearest);
                cell[axis] += step;
                if (cell[axis] < 0 || cell[axis] >= CarvedBlock.Size) return false;
                hit.Normal = default;
                hit.Normal[axis] = -step;
            }

            hit.Distance += travelled / CarvedBlock.Size;
            hit.Voxel = corner + cell;
            if (hit.Id == Blocks.Carved)
            {
                hit.Id = carved.GetBlock(cell.x, cell.y, cell.z);
                hit.Look = carved.GetLook(cell.x, cell.y, cell.z);
            }
            return true;
        }

        /// <summary>
        /// Moves like <see cref="Move"/>, but walks up onto anything no higher than
        /// <paramref name="stepHeight"/> that is in the way.
        /// </summary>
        public static Bounds MoveWithSteps(VoxelWorld world, Bounds box, ref Vector3 motion, float stepHeight)
        {
            Vector3 wanted = motion;
            Bounds flat = Move(world, box, ref motion);
            if (motion.x == wanted.x && motion.z == wanted.z) return flat;

            Vector3 up = Vector3.up * stepHeight;
            Vector3 side = new Vector3(wanted.x, 0f, wanted.z);
            Bounds stepped = Move(world, Move(world, box, ref up), ref side);
            if (side.sqrMagnitude <= motion.x * motion.x + motion.z * motion.z) return flat;

            Vector3 down = -up;
            stepped = Move(world, stepped, ref down);
            // With nothing to stand on it wasn't a step.
            if (down.y == -up.y) return flat;
            motion = up + side + down;
            return stepped;
        }

        /// <summary>
        /// Moves a box one axis at a time, stopping at blocks. Any axis of <paramref name="motion"/>
        /// that was blocked comes back shortened.
        /// </summary>
        public static Bounds Move(VoxelWorld world, Bounds box, ref Vector3 motion)
        {
            foreach (int axis in MoveOrder)
            {
                motion[axis] = Sweep(world, box, axis, motion[axis]);
                Vector3 offset = default;
                offset[axis] = motion[axis];
                box.center += offset;
            }
            return box;
        }

        /// <summary>True if the box overlaps a cube, given by its lowest corner.</summary>
        public static bool Overlaps(Bounds box, Vector3 corner, float size)
        {
            Vector3 min = box.min, max = box.max;
            for (int i = 0; i < 3; i++)
                if (max[i] <= corner[i] || min[i] >= corner[i] + size) return false;
            return true;
        }

        /// <summary>The kind of block a box stands on, or air.</summary>
        public static ushort GroundBelow(VoxelWorld world, Bounds box)
        {
            const float above = 0.05f;
            // The middle first. On an edge only a corner is held up.
            for (int i = 0; i < 5; i++)
            {
                var side = i == 0 ? Vector3.zero : new Vector3(i < 3 ? box.extents.x : -box.extents.x, 0f, i % 2 == 0 ? box.extents.z : -box.extents.z);
                Vector3 from = new Vector3(box.center.x, box.min.y + above, box.center.z) + side;
                if (Raycast(world, from, Vector3.down, above * 2f, out VoxelHit hit)) return hit.Id;
            }
            return Blocks.Air;
        }

        /// <summary>True if nothing solid is inside the box.</summary>
        public static bool IsFree(VoxelWorld world, Bounds box)
        {
            Vector3Int from = Vector3Int.FloorToInt(box.min);
            Vector3Int to = Vector3Int.FloorToInt(box.max);
            for (int y = from.y; y <= to.y; y++)
            for (int z = from.z; z <= to.z; z++)
            for (int x = from.x; x <= to.x; x++)
            {
                if (!world.IsSolid(x, y, z)) continue;
                CarvedBlock carved = world.GetShape(new Vector3Int(x, y, z));
                if (carved == null) return false;

                VoxelRange(box.min, box.max, new Vector3Int(x, y, z), out Vector3Int first, out Vector3Int last);
                for (int vy = first.y; vy <= last.y; vy++)
                for (int vz = first.z; vz <= last.z; vz++)
                for (int vx = first.x; vx <= last.x; vx++)
                    if (carved.IsSolid(vx, vy, vz)) return false;
            }
            return true;
        }

        /// <summary>How much of a box's height is under water, measured through its middle.</summary>
        public static float WaterDepth(VoxelWorld world, Bounds box) => DepthIn(world, box, Blocks.Water);

        /// <summary>How much of a box's height is in lava.</summary>
        public static float LavaDepth(VoxelWorld world, Bounds box) => DepthIn(world, box, Blocks.Lava);

        static float DepthIn(VoxelWorld world, Bounds box, ushort liquid)
        {
            Vector3Int cell = Vector3Int.FloorToInt(box.center);
            for (cell.y = Mathf.FloorToInt(box.max.y); cell.y >= Mathf.FloorToInt(box.min.y); cell.y--)
                if (world.GetBlock(cell) == liquid) return Mathf.Clamp(TopOf(world, cell, liquid) - box.min.y, 0f, box.size.y);
            return 0f;
        }

        public static bool IsUnderwater(VoxelWorld world, Vector3 point) => LiquidAt(world, point) == Blocks.Water;

        /// <summary>The water or lava at a point, or air if it is in neither.</summary>
        public static ushort LiquidAt(VoxelWorld world, Vector3 point)
        {
            Vector3Int cell = Vector3Int.FloorToInt(point);
            return world.IsLiquid(cell) && point.y < TopOf(world, cell, world.GetBlock(cell)) ? world.GetBlock(cell) : Blocks.Air;
        }

        /// <summary>Y of the top of the water or lava in a block that has some. Only the surface is lower than a full block.</summary>
        static float TopOf(VoxelWorld world, Vector3Int cell, ushort liquid) =>
            cell.y + (world.GetBlock(cell + Vector3Int.up) == liquid ? 1f : ChunkMesher.WaterHeight);

        /// <summary>The voxels of one block that lie between two points.</summary>
        static void VoxelRange(Vector3 min, Vector3 max, Vector3Int block, out Vector3Int first, out Vector3Int last)
        {
            first = Vector3Int.FloorToInt((min - block) * CarvedBlock.Size);
            last = Vector3Int.FloorToInt((max - block) * CarvedBlock.Size);
            first.Clamp(Vector3Int.zero, Vector3Int.one * CarvedBlock.Mask);
            last.Clamp(Vector3Int.zero, Vector3Int.one * CarvedBlock.Mask);
        }

        static float Sweep(VoxelWorld world, Bounds box, int axis, float distance)
        {
            if (distance == 0f) return 0f;

            // The slab of space the leading face passes through.
            Vector3 min = box.min, max = box.max;
            float face = distance > 0f ? max[axis] : min[axis];
            min[axis] = Mathf.Min(face, face + distance + Mathf.Sign(distance) * Skin);
            max[axis] = Mathf.Max(face, face + distance + Mathf.Sign(distance) * Skin);

            Vector3Int from = Vector3Int.FloorToInt(min);
            Vector3Int to = Vector3Int.FloorToInt(max);
            for (int y = from.y; y <= to.y; y++)
            for (int z = from.z; z <= to.z; z++)
            for (int x = from.x; x <= to.x; x++)
            {
                if (!world.IsSolid(x, y, z)) continue;
                var block = new Vector3Int(x, y, z);
                CarvedBlock carved = world.GetShape(block);
                if (carved == null)
                {
                    distance = StopAt(distance, face, block[axis], 1f);
                    continue;
                }

                VoxelRange(min, max, block, out Vector3Int first, out Vector3Int last);
                for (int vy = first.y; vy <= last.y; vy++)
                for (int vz = first.z; vz <= last.z; vz++)
                for (int vx = first.x; vx <= last.x; vx++)
                {
                    if (!carved.IsSolid(vx, vy, vz)) continue;
                    int voxel = axis == 0 ? vx : axis == 1 ? vy : vz;
                    distance = StopAt(distance, face, block[axis] + voxel / (float)CarvedBlock.Size, 1f / CarvedBlock.Size);
                }
            }
            return distance;
        }

        /// <summary>Shortens a move so the face stops just short of something solid.</summary>
        static float StopAt(float distance, float face, float start, float size) => distance > 0f
            ? Mathf.Min(distance, Mathf.Max(0f, start - Skin - face))
            : Mathf.Max(distance, Mathf.Min(0f, start + size + Skin - face));
    }
}
