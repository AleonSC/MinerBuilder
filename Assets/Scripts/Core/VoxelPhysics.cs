using UnityEngine;

namespace MinerBuilder
{
    public struct VoxelHit
    {
        /// <summary>The block that was hit.</summary>
        public Vector3Int Block;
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
                if (world.IsSolid(cell.x, cell.y, cell.z))
                {
                    hit = new VoxelHit { Block = cell, Normal = normal, Distance = distance };
                    return true;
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

        /// <summary>True if the box overlaps the space of a single block.</summary>
        public static bool Overlaps(Bounds box, Vector3Int block)
        {
            Vector3 min = box.min, max = box.max;
            for (int i = 0; i < 3; i++)
                if (max[i] <= block[i] || min[i] >= block[i] + 1) return false;
            return true;
        }

        /// <summary>True if nothing solid is inside the box.</summary>
        public static bool IsFree(VoxelWorld world, Bounds box)
        {
            Vector3Int from = Vector3Int.FloorToInt(box.min);
            Vector3Int to = Vector3Int.FloorToInt(box.max);
            for (int y = from.y; y <= to.y; y++)
            for (int z = from.z; z <= to.z; z++)
            for (int x = from.x; x <= to.x; x++)
                if (world.IsSolid(x, y, z)) return false;
            return true;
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
                int cell = axis == 0 ? x : axis == 1 ? y : z;
                if (distance > 0f) distance = Mathf.Min(distance, Mathf.Max(0f, cell - Skin - face));
                else distance = Mathf.Max(distance, Mathf.Min(0f, cell + 1 + Skin - face));
            }
            return distance;
        }
    }
}
