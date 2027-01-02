using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>A leaf on its way down from a tree, or lying where it came down.</summary>
    public struct FallingLeaf
    {
        /// <summary>The block it came off, and that block's look.</summary>
        public ushort Id;
        public byte Look;
        public Vector3 Position;
        /// <summary>Which way it points, and how far it tips forward and to its side. All in radians.</summary>
        public float Turn, Tip, Roll;
        /// <summary>From 0 to 1. It grows when it comes off and shrinks away at the end.</summary>
        public float Size;
        /// <summary>Which part of the block's picture it shows.</summary>
        public int Part;
        /// <summary>True once it lies on something or floats on water.</summary>
        public bool Landed;

        internal float Age, Left, Speed, Phase;
    }

    /// <summary>
    /// Leaves that come off the trees around the player, sway down in the wind and lie on the ground for a while. They are
    /// only there to look at, so the trees keep all their blocks and nothing is saved.
    /// </summary>
    public sealed class FallingLeaves
    {
        public const int Most = 800;
        /// <summary>Leaves come off trees up to this far from the player, and are taken out a little behind that.</summary>
        public const float Distance = 40f, GoneDistance = 52f;
        /// <summary>Seconds between looks at a random place for a leaf that could fall.</summary>
        const float Interval = 1f / 130f;
        /// <summary>How far to look down from the top of a tree for the underside of its crown.</summary>
        const int DeepestCrown = 12;
        // With a player this far below the trees nobody sees them.
        const int HighestAbove = 64;
        const float GrowSeconds = 0.3f, ShrinkSeconds = 0.6f;
        const float WindSpeed = 0.45f, Sway = 0.7f, SwayRate = 2.2f;
        const float SettleRate = 8f;
        static readonly Vector3 BoxSize = new Vector3(0.1f, 0.04f, 0.1f);

        readonly VoxelWorld world;
        readonly System.Random random;
        readonly List<FallingLeaf> all = new List<FallingLeaf>();
        float age, nextLook;

        public IReadOnlyList<FallingLeaf> All => all;

        public FallingLeaves(VoxelWorld world, System.Random random)
        {
            this.world = world;
            this.random = random;
            age = Between(0f, 100f);
        }

        /// <summary>How easily a block loses leaves, from 0 for never to 1.</summary>
        public static float Shedding(ushort id) => id switch
        {
            Blocks.BlossomLeaves => 1f,
            Blocks.OrangeLeaves => 1f,
            Blocks.RedLeaves => 1f,
            Blocks.Leaves => 0.4f,
            Blocks.PineLeaves => 0.1f,
            _ => 0f,
        };

        /// <summary>Moves all leaves, and adds and removes some.</summary>
        public void Tick(float seconds, Vector3 player)
        {
            age += seconds;
            // The wind slowly turns, and blows in gusts.
            float way = age * 0.05f + Mathf.Sin(age * 0.13f) * 1.5f;
            Vector3 wind = new Vector3(Mathf.Sin(way), 0f, Mathf.Cos(way)) * (WindSpeed * (1f + 0.6f * Mathf.Sin(age * 0.7f)));
            for (int i = all.Count - 1; i >= 0; i--)
            {
                FallingLeaf leaf = all[i];
                if (Move(ref leaf, seconds, wind, player))
                {
                    all[i] = leaf;
                    continue;
                }
                // Their order doesn't matter, so the last one can fill the gap.
                all[i] = all[all.Count - 1];
                all.RemoveAt(all.Count - 1);
            }

            for (nextLook -= seconds; nextLook <= 0f; nextLook += Interval)
                if (all.Count < Most) TryShed(player);
        }

        void TryShed(Vector3 player)
        {
            // Spread evenly over the distance and not the area, so there are more close by where they are seen best.
            float way = Between(0f, Mathf.PI * 2f), distance = Between(0f, Distance);
            int x = Mathf.FloorToInt(player.x + Mathf.Sin(way) * distance), z = Mathf.FloorToInt(player.z + Mathf.Cos(way) * distance);
            if (!world.IsLoaded(VoxelWorld.ChunkOf(x, z))) return;

            int top = world.SurfaceY(x, z) - 1;
            if (top > player.y + HighestAbove) return;
            for (int y = top; y > top - DeepestCrown; y--)
            {
                var block = new Vector3Int(x, y, z);
                ushort id = world.GetBlock(block);
                float shedding = Shedding(id);
                if (shedding == 0f || world.GetBlock(block + Vector3Int.down) != Blocks.Air) continue;
                if (random.NextDouble() < shedding) Shed(block, id);
                return;
            }
        }

        /// <summary>Lets a leaf come off the underside of a block.</summary>
        void Shed(Vector3Int block, ushort id) => all.Add(new FallingLeaf
        {
            Id = id,
            Look = world.GetLook(block),
            Position = block + new Vector3(Between(0.1f, 0.9f), -0.05f, Between(0.1f, 0.9f)),
            Turn = Between(0f, Mathf.PI * 2f),
            Part = random.Next(),
            Left = Between(4f, 10f),
            Speed = Between(0.7f, 1.3f),
            Phase = Between(0f, Mathf.PI * 2f),
        });

        /// <summary>Returns false once the leaf is gone.</summary>
        bool Move(ref FallingLeaf leaf, float seconds, Vector3 wind, Vector3 player)
        {
            Vector3 away = leaf.Position - player;
            away.y = 0f;
            if (away.sqrMagnitude > GoneDistance * GoneDistance) return false;
            if (!world.IsLoaded(VoxelWorld.ChunkOf(Mathf.FloorToInt(leaf.Position.x), Mathf.FloorToInt(leaf.Position.z)))) return false;

            leaf.Age += seconds;
            float swing = leaf.Age * SwayRate + leaf.Phase;
            Vector3 motion = Vector3.down * (leaf.Speed * seconds);
            if (!leaf.Landed)
            {
                // It slides to one side and back, and sinks slowest at the ends where it turns around.
                var side = new Vector3(Mathf.Cos(leaf.Turn), 0f, -Mathf.Sin(leaf.Turn));
                motion *= 0.6f + 0.8f * Mathf.Abs(Mathf.Cos(swing));
                motion += (wind + side * (Mathf.Cos(swing) * Sway)) * seconds;
            }

            float wanted = motion.y;
            leaf.Position = VoxelPhysics.Move(world, new Bounds(leaf.Position, BoxSize), ref motion).center;
            // It goes on falling when the ground below it is dug away.
            leaf.Landed = motion.y > wanted;

            Vector3 foot = leaf.Position + Vector3.down * (BoxSize.y / 2f);
            ushort liquid = VoxelPhysics.LiquidAt(world, foot);
            if (liquid == Blocks.Lava) return false;
            if (liquid == Blocks.Water)
            {
                Vector3Int cell = Vector3Int.FloorToInt(foot);
                leaf.Position.y = cell.y + world.LiquidHeight(cell) + BoxSize.y / 2f;
                leaf.Landed = true;
            }

            if (leaf.Landed)
            {
                leaf.Left -= seconds;
                if (leaf.Left <= 0f) return false;
                float settled = Mathf.Min(1f, SettleRate * seconds);
                leaf.Tip -= leaf.Tip * settled;
                leaf.Roll -= leaf.Roll * settled;
            }
            else
            {
                leaf.Roll = Mathf.Sin(swing) * 0.9f;
                leaf.Tip = Mathf.Sin(swing * 0.7f + leaf.Phase) * 0.6f;
                leaf.Turn += (leaf.Speed - 1f) * 2f * seconds;
            }
            leaf.Size = Mathf.Min(1f, Mathf.Min(leaf.Age / GrowSeconds, leaf.Left / ShrinkSeconds));
            return true;
        }

        float Between(float low, float high) => low + (high - low) * (float)random.NextDouble();
    }
}
