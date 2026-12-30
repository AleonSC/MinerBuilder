using System.Collections.Generic;

namespace MinerBuilder
{
    /// <summary>A 3x3 grid to lay out recipes in. Without a crafting table only its top left 2x2 is used.</summary>
    public sealed class Crafting
    {
        public const int Width = 3;
        /// <summary>How much of the grid the player has without a crafting table.</summary>
        public const int HandWidth = 2;

        public Inventory Grid { get; } = new Inventory(Width * Width);
        /// <summary>What the grid makes right now, or null.</summary>
        public Recipe Current { get; private set; }

        public Crafting()
        {
            Grid.Changed += () => Current = Find();
        }

        /// <summary>Makes one lot. Returns false, using up nothing, if there is no recipe or no room.</summary>
        public bool Craft(Inventory into)
        {
            Recipe recipe = Current;
            if (recipe == null || into.RoomFor(recipe.Makes.Id) < recipe.Makes.Voxels) return false;
            into.AddVoxels(recipe.Makes.Id, recipe.Makes.Voxels);
            for (int cell = 0; cell < Grid.Size; cell++) Grid.TakeVoxels(cell, CarvedBlock.Volume);
            return true;
        }

        /// <summary>Makes as many as the grid and the room allow.</summary>
        public void CraftAll(Inventory into)
        {
            Recipe recipe = Current;
            while (recipe != null && Current == recipe && Craft(into)) { }
        }

        /// <summary>True if the inventory, together with what would come back out of the grid, has everything.</summary>
        public bool CanLayOut(Recipe recipe, Inventory from)
        {
            foreach (KeyValuePair<ushort, int> need in recipe.Needs)
                if (from.CountOf(need.Key) + (Current == recipe ? 0 : Grid.CountOf(need.Key)) < need.Value) return false;
            return true;
        }

        /// <summary>
        /// Lays out a recipe with items from an inventory, or adds one more of each if it is already there.
        /// Returns false if something is missing.
        /// </summary>
        public bool LayOut(Recipe recipe, Inventory from)
        {
            if (!CanLayOut(recipe, from)) return false;
            if (Current != recipe) ReturnTo(from);

            int left = 0, top = 0;
            if (Current == recipe) FindCorner(out left, out top);
            else if (!IsClear()) return false;

            bool mirrored = Current == recipe && !Matches(recipe, left, top, mirrored: false);
            for (int row = 0; row < recipe.Height; row++)
            for (int column = 0; column < recipe.Width; column++)
            {
                ushort id = recipe[mirrored ? recipe.Width - 1 - column : column, row];
                if (id == Blocks.Air) continue;
                int slot = 0;
                while (from[slot].Id != id || from[slot].Count == 0) slot++;
                from.MovePart(slot, Grid, (top + row) * Width + left + column, CarvedBlock.Volume);
            }
            return true;
        }

        /// <summary>Empties the grid. Whatever doesn't fit stays in it.</summary>
        public void ReturnTo(Inventory inventory)
        {
            for (int cell = 0; cell < Grid.Size; cell++) Grid.MoveTo(cell, inventory);
        }

        bool IsClear()
        {
            for (int cell = 0; cell < Grid.Size; cell++)
                if (!Grid[cell].IsEmpty) return false;
            return true;
        }

        Recipe Find()
        {
            if (!FindCorner(out int left, out int top)) return null;
            foreach (Recipe recipe in Recipe.All)
                if (Matches(recipe, left, top, false) || Matches(recipe, left, top, true)) return recipe;
            return null;
        }

        /// <summary>Finds the top left of the part of the grid that is in use. Returns false if it is empty.</summary>
        bool FindCorner(out int left, out int top)
        {
            left = top = Width;
            for (int cell = 0; cell < Grid.Size; cell++)
            {
                if (Grid[cell].IsEmpty) continue;
                left = System.Math.Min(left, cell % Width);
                top = System.Math.Min(top, cell / Width);
            }
            return left < Width;
        }

        bool Matches(Recipe recipe, int left, int top, bool mirrored)
        {
            if (left + recipe.Width > Width || top + recipe.Height > Width) return false;
            for (int cell = 0; cell < Grid.Size; cell++)
            {
                int column = cell % Width - left, row = cell / Width - top;
                bool inside = column >= 0 && column < recipe.Width && row >= 0 && row < recipe.Height;
                ushort wanted = inside ? recipe[mirrored ? recipe.Width - 1 - column : column, row] : Blocks.Air;
                ItemStack stack = Grid[cell];
                // Part of a block isn't enough, but it does get in the way.
                if (stack.IsEmpty ? wanted != Blocks.Air : stack.Id != wanted || stack.Count == 0) return false;
            }
            return true;
        }
    }
}
