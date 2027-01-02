using System.Collections.Generic;

namespace MinerBuilder
{
    /// <summary>One block a machine turns into something else. To add one, add a line to <see cref="All"/>.</summary>
    public sealed class Process
    {
        public static readonly IReadOnlyList<Process> All = new[]
        {
            new Process(Blocks.Furnace, Blocks.IronOre, new ItemStack(Blocks.IronIngot, 1), 4f),
            new Process(Blocks.Furnace, Blocks.CrushedIron, new ItemStack(Blocks.IronIngot, 1), 4f),
            new Process(Blocks.Furnace, Blocks.Dirt, new ItemStack(Blocks.Brick, 1), 3f),
            new Process(Blocks.Furnace, Blocks.Sand, new ItemStack(Blocks.Glass, 1), 3f),
            new Process(Blocks.Crusher, Blocks.IronOre, new ItemStack(Blocks.CrushedIron, 2), 4f),
            new Process(Blocks.Crusher, Blocks.Stone, new ItemStack(Blocks.Sand, 1), 2f),
        };

        /// <summary>The kind of machine that does this.</summary>
        public readonly ushort Machine;
        /// <summary>It takes one block of this at a time.</summary>
        public readonly ushort Takes;
        public readonly ItemStack Makes;
        public readonly float Seconds;

        Process(ushort machine, ushort takes, ItemStack makes, float seconds)
        {
            Machine = machine;
            Takes = takes;
            Makes = makes;
            Seconds = seconds;
        }

        /// <summary>What this machine does with a block, or null if it can't use it.</summary>
        public static Process Find(ushort machine, ushort takes)
        {
            foreach (Process process in All)
                if (process.Machine == machine && process.Takes == takes) return process;
            return null;
        }
    }
}
