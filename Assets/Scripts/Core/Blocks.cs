using System.Collections.Generic;

namespace MinerBuilder
{
    /// <summary>What a kind of block is. One shared instance per kind.</summary>
    public sealed class BlockType
    {
        public ushort Id;
        public string Name;
        /// <summary>Seconds to mine. Negative means it can't be mined.</summary>
        public float Hardness;
        /// <summary>Block id that goes into the inventory when mined.</summary>
        public ushort Drop;
        /// <summary>Indices into <see cref="Blocks.Textures"/>.</summary>
        public int Top, Side, Bottom;
        public bool Solid = true;
        /// <summary>Item slots inside.</summary>
        public int Slots;
        /// <summary>True for blocks that work on the items inside. See <see cref="Machine"/>.</summary>
        public bool IsMachine;
        /// <summary>Seconds one block keeps a machine running. 0 if it doesn't burn.</summary>
        public float Burns;
        /// <summary>True for blocks that carry items. Their shape comes from <see cref="PipeShapes"/>.</summary>
        public bool IsPipe;

        /// <summary>True for pipes that only let chosen items through. See <see cref="Pipe.Filter"/>.</summary>
        public bool IsSorter;

        public bool Mineable => Solid && Hardness >= 0f;
        /// <summary>True if it fills its whole space and hides what is behind it.</summary>
        public bool Opaque => Solid && !IsPipe;
        public bool CanChisel => Slots == 0 && !IsPipe;
    }

    /// <summary>
    /// Every block in the game. To add one: add an id, add a Define line, and drop a 16x16 PNG
    /// with the texture's name into each style folder in Assets/Resources/Blocks.
    /// </summary>
    public static class Blocks
    {
        public const ushort Air = 0;
        public const ushort Grass = 1;
        public const ushort Dirt = 2;
        public const ushort Stone = 3;
        public const ushort Sand = 4;
        public const ushort Log = 5;
        public const ushort Leaves = 6;
        public const ushort CoalOre = 7;
        public const ushort IronOre = 8;
        public const ushort Bedrock = 9;
        public const ushort Chest = 10;
        public const ushort Pipe = 11;
        public const ushort Furnace = 12;
        public const ushort Crusher = 13;
        public const ushort Iron = 14;
        public const ushort CrushedIron = 15;
        public const ushort Brick = 16;
        public const ushort SortingPipe = 17;
        /// <summary>Marks a place that holds a <see cref="CarvedBlock"/>. Never an item.</summary>
        public const ushort Carved = ushort.MaxValue;

        static readonly List<BlockType> types = new List<BlockType>();
        static readonly BlockType carved = new BlockType { Id = Carved, Name = "Carved", Hardness = -1f };
        static readonly List<string> textures = new List<string>();

        /// <summary>Texture names. Every style has one PNG for each.</summary>
        public static IReadOnlyList<string> Textures => textures;
        public static int Count => types.Count;

        static Blocks()
        {
            types.Add(new BlockType { Id = Air, Name = "Air", Solid = false });
            Define(Grass, "Grass", 0.5f, "grass_side", top: "grass_top", bottom: "dirt", drop: Dirt);
            Define(Dirt, "Dirt", 0.5f, "dirt");
            Define(Stone, "Stone", 1.2f, "stone");
            Define(Sand, "Sand", 0.4f, "sand");
            Define(Log, "Log", 0.9f, "log_side", top: "log_top", bottom: "log_top", burns: 10f);
            Define(Leaves, "Leaves", 0.2f, "leaves");
            Define(CoalOre, "Coal Ore", 1.6f, "coal_ore", burns: 40f);
            Define(IronOre, "Iron Ore", 2.0f, "iron_ore");
            Define(Bedrock, "Bedrock", -1f, "bedrock");
            Define(Chest, "Chest", 0.8f, "chest_side", top: "chest_top", bottom: "chest_top", slots: 27);
            Define(Pipe, "Pipe", 0.3f, "pipe", isPipe: true);
            Define(Furnace, "Furnace", 1.5f, "furnace_side", top: "furnace_top", bottom: "furnace_top", isMachine: true);
            Define(Crusher, "Crusher", 1.5f, "crusher_side", top: "crusher_top", bottom: "crusher_top", isMachine: true);
            Define(Iron, "Iron", 2.0f, "iron");
            Define(CrushedIron, "Crushed Iron", 0.6f, "crushed_iron");
            Define(Brick, "Brick", 1.2f, "brick");
            Define(SortingPipe, "Sorting Pipe", 0.3f, "sorting_pipe", isPipe: true, isSorter: true);
        }

        public static BlockType Get(ushort id) => id == Carved ? carved : types[id];

        /// <summary>Finds a block by name. Saves use names, so renaming a block turns saved ones into air.</summary>
        public static bool TryFind(string name, out ushort id)
        {
            int index = types.FindIndex(type => type.Name == name);
            id = index < 0 ? Air : (ushort)index;
            return index >= 0;
        }

        static void Define(ushort id, string name, float hardness, string side,
            string top = null, string bottom = null, ushort drop = Air, int slots = 0, bool isPipe = false, bool isMachine = false, float burns = 0f, bool isSorter = false)
        {
            if (id != types.Count)
                throw new System.InvalidOperationException($"Block '{name}' must be defined in id order.");

            types.Add(new BlockType
            {
                Id = id,
                Name = name,
                Hardness = hardness,
                Drop = drop == Air ? id : drop,
                Slots = isMachine ? Machine.Slots : slots,
                IsPipe = isPipe,
                IsMachine = isMachine,
                IsSorter = isSorter,
                Burns = burns,
                Side = Texture(side),
                Top = Texture(top ?? side),
                Bottom = Texture(bottom ?? side),
            });
        }

        static int Texture(string texture)
        {
            int index = textures.IndexOf(texture);
            if (index >= 0) return index;
            textures.Add(texture);
            return textures.Count - 1;
        }
    }
}
