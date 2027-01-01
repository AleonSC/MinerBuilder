using System;
using System.Collections.Generic;

namespace MinerBuilder
{
    /// <summary>One way a kind of block can look: three atlas tiles and a name.</summary>
    public sealed class BlockLook
    {
        public string Name;
        public int Top, Side, Bottom;
        /// <summary>True if the player drew it.</summary>
        public bool Custom;
    }

    /// <summary>
    /// The looks each kind of block can have, and which one that kind uses right now.
    /// Every block starts with one look per style, in the same order; the player's own come after.
    /// Items have a single look, and bits look like the block they come from.
    /// </summary>
    public sealed class BlockLooks
    {
        /// <summary>Folder names in Assets/Resources/Blocks.</summary>
        public static readonly string[] Styles =
        {
            "Classic", "Smooth", "Cartoon", "Gritty", "Pastel", "Neon", "Blueprint", "Winter",
        };

        /// <summary>
        /// A look stored in the world is a byte. Zero follows whatever that kind of block uses;
        /// anything else is a fixed look, counting from one.
        /// </summary>
        public const byte Follow = 0;
        const int MaxPerBlock = byte.MaxValue;
        const int MaxTiles = ChunkMesher.AtlasTiles * ChunkMesher.AtlasTiles;

        readonly List<BlockLook>[] looks = new List<BlockLook>[Blocks.Count];
        readonly int[] current = new int[Blocks.Count];
        int usedTiles = ItemTile(Blocks.ItemTextures.Count);

        /// <summary>Raised when a kind of block switches to another look.</summary>
        public event Action CurrentChanged;

        public BlockLooks()
        {
            for (ushort id = 0; id < looks.Length; id++)
            {
                BlockType block = Blocks.Get(id);
                if (block.IsBits)
                {
                    looks[id] = looks[block.Material];
                    continue;
                }
                looks[id] = new List<BlockLook>();
                if (block.IsItem)
                {
                    int tile = ItemTile(block.Side);
                    looks[id].Add(new BlockLook { Name = "Item", Top = tile, Side = tile, Bottom = tile });
                    continue;
                }
                for (int style = 0; style < Styles.Length; style++)
                {
                    looks[id].Add(new BlockLook
                    {
                        Name = Styles[style],
                        Top = StyleTile(style, block.Top),
                        Side = StyleTile(style, block.Side),
                        Bottom = StyleTile(style, block.Bottom),
                    });
                }
            }
        }

        public static int StyleTile(int style, int texture) => style * Blocks.Textures.Count + texture;

        /// <summary>Items come after all the styles.</summary>
        public static int ItemTile(int texture) => Styles.Length * Blocks.Textures.Count + texture;

        /// <summary>The byte to store in the world for a look's place in the list.</summary>
        public static byte Fixed(int index) => (byte)(index + 1);

        public IReadOnlyList<BlockLook> For(ushort block) => looks[block];

        public int GetCurrent(ushort block) => current[block];

        public BlockLook Resolve(ushort block, byte look) => looks[block][look == Follow ? current[Blocks.Get(block).Material] : look - 1];

        public void SetCurrent(ushort block, int index)
        {
            if (current[block] == index) return;
            current[block] = index;
            CurrentChanged?.Invoke();
        }

        /// <summary>Switches every kind of block to one of the built-in styles.</summary>
        public void SetStyle(int style)
        {
            for (ushort id = 0; id < current.Length; id++)
                if (!Blocks.Get(id).IsItem) current[id] = style;
            CurrentChanged?.Invoke();
        }

        /// <summary>Adds a look with three tiles of its own. Returns its index, or -1 if there is no room.</summary>
        public int AddCustom(ushort block, string name)
        {
            if (Blocks.Get(block).IsItem || looks[block].Count >= MaxPerBlock || usedTiles + 3 > MaxTiles) return -1;
            looks[block].Add(new BlockLook
            {
                Name = name,
                Top = usedTiles,
                Side = usedTiles + 1,
                Bottom = usedTiles + 2,
                Custom = true,
            });
            usedTiles += 3;
            return looks[block].Count - 1;
        }

        /// <summary>The name to save for a stored look. Empty means it follows its kind.</summary>
        public string NameOf(ushort block, byte look) => look == Follow ? "" : looks[block][look - 1].Name;

        /// <summary>The stored look for a saved name, or <see cref="Follow"/> if that look is gone.</summary>
        public byte Find(ushort block, string name)
        {
            int index = IndexOf(block, name);
            return index < 0 ? Follow : Fixed(index);
        }

        public int IndexOf(ushort block, string name) => looks[block].FindIndex(look => look.Name == name);
    }
}
