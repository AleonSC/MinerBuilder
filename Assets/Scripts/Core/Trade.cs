using System;
using System.Collections.Generic;

namespace MinerBuilder
{
    /// <summary>Something a villager offers: one or two piles of the player's for one of theirs. To add one, add it to its list here.</summary>
    public sealed class Trade
    {
        /// <summary>What the villager wants for it.</summary>
        public readonly IReadOnlyList<ItemStack> Wants;
        public readonly ItemStack Gives;
        /// <summary>How often this can be done before the villager has to get more.</summary>
        public readonly int Stock;

        Trade(int stock, ItemStack gives, params ItemStack[] wants)
        {
            Stock = stock;
            Gives = gives;
            Wants = wants;
        }

        static ItemStack Of(ushort id, int count) => new ItemStack(id, count);

        static readonly Trade[] trader =
        {
            new Trade(8, Of(Blocks.IronIngot, 2), Of(Blocks.Log, 16)),
            new Trade(6, Of(Blocks.GlassPane, 16), Of(Blocks.CoalOre, 8), Of(Blocks.Sand, 8)),
            new Trade(6, Of(Blocks.Torch, 24), Of(Blocks.IronIngot, 4)),
            new Trade(4, Of(Blocks.Chest, 2), Of(Blocks.Brick, 20)),
        };
        static readonly Trade[] farmer =
        {
            new Trade(8, Of(Blocks.Thatch, 32), Of(Blocks.Leaves, 16)),
            new Trade(6, Of(Blocks.TilledSoil, 16), Of(Blocks.Dirt, 20)),
            new Trade(6, Of(Blocks.WhiteCloth, 8), Of(Blocks.Leaves, 24)),
            new Trade(4, Of(Blocks.IronIngot, 2), Of(Blocks.Glass, 12)),
        };
        static readonly Trade[] smith =
        {
            new Trade(3, Of(Blocks.IronPickaxe, 1), Of(Blocks.IronIngot, 2), Of(Blocks.CoalOre, 6)),
            new Trade(3, Of(Blocks.IronAxe, 1), Of(Blocks.IronIngot, 2), Of(Blocks.CoalOre, 6)),
            new Trade(3, Of(Blocks.IronShovel, 1), Of(Blocks.IronIngot, 1), Of(Blocks.CoalOre, 4)),
            new Trade(2, Of(Blocks.IronChisel, 1), Of(Blocks.IronIngot, 2), Of(Blocks.Stone, 8)),
            new Trade(8, Of(Blocks.IronIngot, 6), Of(Blocks.IronOre, 5), Of(Blocks.CoalOre, 1)),
        };
        static readonly Trade[] miner =
        {
            new Trade(8, Of(Blocks.CoalOre, 6), Of(Blocks.Stone, 24)),
            new Trade(6, Of(Blocks.IronOre, 3), Of(Blocks.Torch, 24)),
            new Trade(6, Of(Blocks.Cobblestone, 32), Of(Blocks.Planks, 16)),
            new Trade(4, Of(Blocks.Brick, 16), Of(Blocks.Sand, 24), Of(Blocks.CoalOre, 2)),
        };
        static readonly Trade[] elder =
        {
            new Trade(4, Of(Blocks.Lantern, 4), Of(Blocks.Torch, 8), Of(Blocks.Glass, 4)),
            new Trade(4, Of(Blocks.RedCloth, 12), Of(Blocks.IronIngot, 2)),
            new Trade(4, Of(Blocks.TealCloth, 12), Of(Blocks.IronIngot, 2)),
            new Trade(4, Of(Blocks.WhiteCloth, 12), Of(Blocks.IronIngot, 2)),
        };

        // What is only traded in one region. Everybody without a trade has these, and traders have the first two.
        static readonly Trade[][] regional =
        {
            new[]
            {
                new Trade(6, Of(Blocks.LavenderGrass, 16), Of(Blocks.Dirt, 24)),
                new Trade(6, Of(Blocks.Plaster, 24), Of(Blocks.Sand, 16)),
                new Trade(6, Of(Blocks.DaisyGrass, 16), Of(Blocks.Dirt, 24)),
            },
            new[]
            {
                new Trade(6, Of(Blocks.PetalGrass, 16), Of(Blocks.Dirt, 24)),
                new Trade(6, Of(Blocks.BlossomLeaves, 24), Of(Blocks.Leaves, 16)),
                new Trade(6, Of(Blocks.RedCloth, 8), Of(Blocks.Planks, 24)),
            },
            new[]
            {
                new Trade(6, Of(Blocks.Shingles, 24), Of(Blocks.Log, 4)),
                new Trade(6, Of(Blocks.GoldenGrass, 16), Of(Blocks.Dirt, 24)),
                new Trade(6, Of(Blocks.RedLeaves, 24), Of(Blocks.Leaves, 16)),
            },
            new[]
            {
                new Trade(6, Of(Blocks.SlateTiles, 24), Of(Blocks.Stone, 20)),
                new Trade(6, Of(Blocks.Snow, 24), Of(Blocks.Dirt, 24)),
                new Trade(6, Of(Blocks.PineLeaves, 24), Of(Blocks.Leaves, 16)),
            },
            new[]
            {
                new Trade(6, Of(Blocks.TealCloth, 8), Of(Blocks.Planks, 24)),
                new Trade(6, Of(Blocks.OrangeRock, 24), Of(Blocks.Stone, 20)),
                new Trade(6, Of(Blocks.PaleRock, 24), Of(Blocks.Stone, 20)),
            },
        };

        /// <summary>What someone in a region offers.</summary>
        public static IReadOnlyList<Trade> For(Job job, Region region)
        {
            Trade[] local = regional[(int)region];
            switch (job)
            {
                case Job.Trader:
                {
                    var all = new List<Trade>(trader);
                    all.AddRange(new ArraySegment<Trade>(local, 0, 2));
                    return all;
                }
                case Job.Farmer: return farmer;
                case Job.Smith: return smith;
                case Job.Miner: return miner;
                case Job.Elder: return elder;
                default: return local;
            }
        }

        /// <summary>True if everything that is wanted is there.</summary>
        public bool CanPay(Inventory bag)
        {
            foreach (ItemStack want in Wants)
                if (bag.CountOf(want.Id) < want.Count) return false;
            return true;
        }

        /// <summary>Takes what is wanted out of the player's things. Returns false, and takes nothing, if something is missing.</summary>
        public bool Pay(Inventory bag)
        {
            if (!CanPay(bag)) return false;
            foreach (ItemStack want in Wants)
            {
                int left = want.Voxels;
                // From the back, so what is at hand goes last.
                for (int slot = bag.Size - 1; slot >= 0 && left > 0; slot--)
                {
                    if (bag[slot].Id != want.Id) continue;
                    int part = Math.Min(left, bag[slot].Voxels);
                    if (bag.TakeVoxels(slot, part)) left -= part;
                }
            }
            return true;
        }
    }
}
