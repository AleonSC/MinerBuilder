using System.Collections.Generic;

namespace MinerBuilder
{
    /// <summary>Something the player can make out of blocks. To add one, add a line to <see cref="All"/>.</summary>
    public sealed class Recipe
    {
        public static readonly IReadOnlyList<Recipe> All = new[]
        {
            new Recipe(new ItemStack(Blocks.Chest, 1), new ItemStack(Blocks.Log, 4)),
            new Recipe(new ItemStack(Blocks.Pipe, 4), new ItemStack(Blocks.Stone, 1)),
            new Recipe(new ItemStack(Blocks.Furnace, 1), new ItemStack(Blocks.Stone, 8)),
            new Recipe(new ItemStack(Blocks.Crusher, 1), new ItemStack(Blocks.Iron, 4)),
            new Recipe(new ItemStack(Blocks.SortingPipe, 4), new ItemStack(Blocks.Iron, 1)),
        };

        public readonly ItemStack Makes;
        /// <summary>Voxels needed of each kind.</summary>
        public readonly IReadOnlyDictionary<ushort, int> Needs;

        Recipe(ItemStack makes, params ItemStack[] needs)
        {
            Makes = makes;
            var amounts = new Dictionary<ushort, int>();
            foreach (ItemStack need in needs) amounts.Add(need.Id, need.Voxels);
            Needs = amounts;
        }
    }
}
