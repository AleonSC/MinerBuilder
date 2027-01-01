using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>A pile lying in the world.</summary>
    public sealed class ItemDrop
    {
        public ItemStack Stack;
        /// <summary>The middle of its underside.</summary>
        public Vector3 Position;
        public Vector3 Velocity;
        /// <summary>Seconds since it was dropped, for spinning it.</summary>
        public float Age;
        /// <summary>Seconds until it can be picked up.</summary>
        public float Wait;
        internal bool Wet;

        public Bounds Box => new Bounds(Position + Vector3.up * (ItemDrops.Size / 2f), Vector3.one * ItemDrops.Size);
    }

    /// <summary>
    /// Everything lying on the ground. Drops fall, join up with others of their kind, and fly to the
    /// player when close. They stay until someone picks them up, unless they end up in lava.
    /// </summary>
    public sealed class ItemDrops
    {
        public const float Size = 0.25f;
        /// <summary>Drops farther away than this wait, so they don't load chunks.</summary>
        public const float ActiveDistance = 40f;
        const float Gravity = 20f;
        const float FloatSpeed = 4f;
        const float SplashSpeed = 2f;
        const float ReachDistance = 1.3f;
        const float FlySpeed = 9f;
        const float JoinDistance = 0.8f;
        const float JoinInterval = 0.5f;

        readonly VoxelWorld world;
        readonly List<ItemDrop> all = new List<ItemDrop>();
        readonly List<ItemDrop> near = new List<ItemDrop>();
        float joinWait;

        public IReadOnlyList<ItemDrop> All => all;

        /// <summary>Raised when something goes into the player's inventory.</summary>
        public event System.Action PickedUp;
        /// <summary>Raised with its position when something falls into water.</summary>
        public event System.Action<Vector3> Splashed;

        /// <summary>Raised with its position when lava burns something.</summary>
        public event System.Action<Vector3> Burned;

        internal ItemDrops(VoxelWorld world)
        {
            this.world = world;
        }

        public void Add(ItemStack stack, Vector3 position, Vector3 velocity, float wait = 0.3f)
        {
            if (!stack.IsEmpty) all.Add(new ItemDrop { Stack = stack, Position = position, Velocity = velocity, Wait = wait });
        }

        /// <summary>Moves drops near the player and puts the ones they reach into the inventory.</summary>
        public void Tick(float seconds, Bounds player, Inventory inventory)
        {
            near.Clear();
            for (int i = all.Count - 1; i >= 0; i--)
            {
                ItemDrop drop = all[i];
                Vector3 away = drop.Position - player.center;
                if (away.x * away.x + away.z * away.z > ActiveDistance * ActiveDistance) continue;

                if (VoxelPhysics.LavaDepth(world, drop.Box) > 0f)
                {
                    all.RemoveAt(i);
                    Burned?.Invoke(drop.Position);
                    continue;
                }

                drop.Age += seconds;
                drop.Wait -= seconds;
                bool wanted = drop.Wait <= 0f && Gap(player, drop.Position) < ReachDistance
                    && inventory.RoomFor(drop.Stack.Id) > 0;
                if (!wanted) Fall(drop, seconds);
                else if (Fly(drop, seconds, player))
                {
                    drop.Stack.Voxels = inventory.AddVoxels(drop.Stack.Id, drop.Stack.Voxels);
                    PickedUp?.Invoke();
                    if (drop.Stack.IsEmpty)
                    {
                        all.RemoveAt(i);
                        continue;
                    }
                }
                near.Add(drop);
            }

            joinWait -= seconds;
            if (joinWait > 0f) return;
            joinWait = JoinInterval;
            Join();
        }

        /// <summary>Moves a drop toward the player. Returns true once it is there.</summary>
        static bool Fly(ItemDrop drop, float seconds, Bounds player)
        {
            drop.Velocity = Vector3.zero;
            drop.Position = Vector3.MoveTowards(drop.Position, player.center, FlySpeed * seconds);
            return Gap(player, drop.Position) < 0.1f;
        }

        static float Gap(Bounds box, Vector3 point) =>
            Vector3.Distance(point, Vector3.Max(box.min, Vector3.Min(point, box.max)));

        void Fall(ItemDrop drop, float seconds)
        {
            Bounds box = drop.Box;
            if (!VoxelPhysics.IsFree(world, box))
            {
                // Something was placed on it, so it works its way up.
                drop.Velocity = Vector3.zero;
                drop.Position.y += 4f * seconds;
                return;
            }

            float wet = VoxelPhysics.WaterDepth(world, box) / Size;
            bool splashes = wet > 0f && !drop.Wet && drop.Velocity.y < -SplashSpeed;
            drop.Wet = wet > 0f;
            if (splashes) Splashed?.Invoke(drop.Position);
            if (wet > 0f)
            {
                // It comes up and then lies half in the water.
                drop.Velocity = Vector3.MoveTowards(drop.Velocity, Vector3.up * ((wet - 0.5f) * FloatSpeed), Gravity * seconds);
            }
            else drop.Velocity.y -= Gravity * seconds;
            Vector3 wanted = drop.Velocity * seconds, motion = wanted;
            Bounds moved = VoxelPhysics.Move(world, box, ref motion);
            drop.Position = moved.center - Vector3.up * (Size / 2f);
            bool landed = wanted.y < 0f && motion.y != wanted.y;
            for (int axis = 0; axis < 3; axis++)
                if (motion[axis] != wanted[axis]) drop.Velocity[axis] = 0f;
            if (!landed) return;
            float slow = Mathf.Max(0f, 1f - 10f * seconds);
            drop.Velocity.x *= slow;
            drop.Velocity.z *= slow;
        }

        void Join()
        {
            for (int i = 0; i < near.Count; i++)
            {
                ItemDrop into = near[i];
                if (into.Stack.IsEmpty) continue;
                BlockType type = Blocks.Get(into.Stack.Id);
                for (int j = i + 1; j < near.Count && type.MaxStack > 1; j++)
                {
                    ItemDrop drop = near[j];
                    if (drop.Stack.IsEmpty || drop.Stack.Id != into.Stack.Id) continue;
                    if ((drop.Position - into.Position).sqrMagnitude > JoinDistance * JoinDistance) continue;
                    if (into.Stack.Voxels + drop.Stack.Voxels > type.MaxStack * type.Unit) continue;
                    into.Stack.Voxels += drop.Stack.Voxels;
                    into.Wait = Mathf.Max(into.Wait, drop.Wait);
                    drop.Stack = default;
                }
            }
            all.RemoveAll(drop => drop.Stack.IsEmpty);
        }

        /// <summary>What to save.</summary>
        public List<(ItemStack Stack, Vector3 Position)> List()
        {
            var list = new List<(ItemStack, Vector3)>();
            foreach (ItemDrop drop in all) list.Add((drop.Stack, drop.Position));
            return list;
        }
    }
}
