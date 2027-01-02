using System.Collections.Generic;

namespace MinerBuilder
{
    /// <summary>
    /// Something the player can make by laying items out in the crafting grid. It works anywhere in the
    /// grid and mirrored. To add one, add a line to <see cref="All"/>.
    /// </summary>
    public sealed class Recipe
    {
        public static readonly IReadOnlyList<Recipe> All = new[]
        {
            new Recipe(new ItemStack(Blocks.Planks, 4), "L", ('L', Blocks.Log)),
            new Recipe(new ItemStack(Blocks.Stick, 4), "P/P", ('P', Blocks.Planks)),
            new Recipe(new ItemStack(Blocks.CraftingTable, 1), "PP/PP", ('P', Blocks.Planks)),
            Pickaxe(Blocks.WoodenPickaxe, Blocks.Planks),
            Axe(Blocks.WoodenAxe, Blocks.Planks),
            Shovel(Blocks.WoodenShovel, Blocks.Planks),
            Pickaxe(Blocks.StonePickaxe, Blocks.Stone),
            Axe(Blocks.StoneAxe, Blocks.Stone),
            Shovel(Blocks.StoneShovel, Blocks.Stone),
            Pickaxe(Blocks.IronPickaxe, Blocks.IronIngot),
            Axe(Blocks.IronAxe, Blocks.IronIngot),
            Shovel(Blocks.IronShovel, Blocks.IronIngot),
            Chisel(Blocks.StoneChisel, Blocks.Stone),
            Chisel(Blocks.IronChisel, Blocks.IronIngot),
            new Recipe(new ItemStack(Blocks.Iron, 1), "III/III/III", ('I', Blocks.IronIngot)),
            new Recipe(new ItemStack(Blocks.IronIngot, 9), "I", ('I', Blocks.Iron)),
            new Recipe(new ItemStack(Blocks.Coal, 1), "C", ('C', Blocks.CoalOre)),
            new Recipe(new ItemStack(Blocks.Torch, 4), "C/S", ('C', Blocks.Coal), ('S', Blocks.Stick)),
            new Recipe(new ItemStack(Blocks.Chest, 1), "PPP/P P/PPP", ('P', Blocks.Planks)),
            new Recipe(new ItemStack(Blocks.Furnace, 1), "SSS/S S/SSS", ('S', Blocks.Stone)),
            new Recipe(new ItemStack(Blocks.Pipe, 8), "SS", ('S', Blocks.Stone)),
            new Recipe(new ItemStack(Blocks.SortingPipe, 4), " P /PIP/ P ", ('P', Blocks.Pipe), ('I', Blocks.IronIngot)),
            new Recipe(new ItemStack(Blocks.Crusher, 1), " I /ISI/ I ", ('I', Blocks.IronIngot), ('S', Blocks.Stone)),
            new Recipe(new ItemStack(Blocks.GlassPane, 16), "GGG/GGG", ('G', Blocks.Glass)),
            new Recipe(new ItemStack(Blocks.Lantern, 1), "GTG", ('G', Blocks.Glass), ('T', Blocks.Torch)),
            new Recipe(new ItemStack(Blocks.Cobblestone, 4), "SS/SS", ('S', Blocks.Stone)),
            new Recipe(new ItemStack(Blocks.Plaster, 4), "SD/DS", ('S', Blocks.Sand), ('D', Blocks.Dirt)),
            new Recipe(new ItemStack(Blocks.Thatch, 4), "LL/LL", ('L', Blocks.Leaves)),
            new Recipe(new ItemStack(Blocks.SlateTiles, 4), "SC/CS", ('S', Blocks.Stone), ('C', Blocks.Cobblestone)),
            new Recipe(new ItemStack(Blocks.Shingles, 6), "P P/ P ", ('P', Blocks.Planks)),
            new Recipe(new ItemStack(Blocks.DarkPlanks, 8), "PPP/PCP/PPP", ('P', Blocks.Planks), ('C', Blocks.Coal)),
        };

        readonly ushort[] cells;

        public readonly ItemStack Makes;
        public readonly int Width, Height;
        /// <summary>How many of each kind it takes.</summary>
        public readonly IReadOnlyDictionary<ushort, int> Needs;

        /// <summary>What goes in a place, counted from the top left. Air if nothing does.</summary>
        public ushort this[int column, int row] => cells[row * Width + column];

        /// <param name="shape">Rows from top to bottom with a slash between them. A space is an empty place.</param>
        Recipe(ItemStack makes, string shape, params (char Letter, ushort Id)[] letters)
        {
            Makes = makes;
            string[] rows = shape.Split('/');
            Width = rows[0].Length;
            Height = rows.Length;
            cells = new ushort[Width * Height];
            var needs = new Dictionary<ushort, int>();
            for (int i = 0; i < cells.Length; i++)
            foreach ((char letter, ushort id) in letters)
            {
                if (rows[i / Width][i % Width] != letter) continue;
                cells[i] = id;
                needs.TryGetValue(id, out int before);
                needs[id] = before + 1;
            }
            Needs = needs;
        }

        static Recipe Pickaxe(ushort makes, ushort head) => Tool(makes, "HHH/ S / S ", head);
        static Recipe Axe(ushort makes, ushort head) => Tool(makes, "HH/HS/ S", head);
        static Recipe Shovel(ushort makes, ushort head) => Tool(makes, "H/S/S", head);

        static Recipe Chisel(ushort makes, ushort head) => Tool(makes, "H/S", head);

        static Recipe Tool(ushort makes, string shape, ushort head) =>
            new Recipe(new ItemStack(makes, 1), shape, ('H', head), ('S', Blocks.Stick));
    }
}
