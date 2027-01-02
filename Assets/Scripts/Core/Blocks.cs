using System.Collections.Generic;

namespace MinerBuilder
{
    public enum ToolKind { None, Pickaxe, Axe, Shovel, Chisel }

    /// <summary>What a kind of block or item is. One shared instance per kind.</summary>
    public sealed class BlockType
    {
        public ushort Id;
        public string Name;
        /// <summary>Seconds to mine by hand. Negative means it can't be mined.</summary>
        public float Hardness;
        /// <summary>What it leaves behind when mined.</summary>
        public ushort Drop;
        /// <summary>Indices into <see cref="Blocks.Textures"/>, or into <see cref="Blocks.ItemTextures"/> for items.</summary>
        public int Top, Side, Bottom;
        public bool Solid = true;
        /// <summary>True for things that can only be carried and used, not placed.</summary>
        public bool IsItem;
        /// <summary>True for the loose voxels of a block, which are an item of their own.</summary>
        public bool IsBits;
        /// <summary>The block that bits come from. For everything else, the thing itself.</summary>
        public ushort Material;
        /// <summary>The item that chiselling this gives, or air if it can't be chiselled.</summary>
        public ushort Bits;
        /// <summary>Item slots inside.</summary>
        public int Slots;
        /// <summary>True for blocks that work on the items inside. See <see cref="Machine"/>.</summary>
        public bool IsMachine;
        /// <summary>Seconds one of these keeps a machine running. 0 if it doesn't burn.</summary>
        public float Burns;
        /// <summary>True for blocks that carry items. Their shape comes from <see cref="PipeShapes"/>.</summary>
        public bool IsPipe;
        /// <summary>True for pipes that only let chosen items through. See <see cref="Pipe.Filter"/>.</summary>
        public bool IsSorter;
        /// <summary>True for blocks that open the big crafting grid.</summary>
        public bool IsTable;
        /// <summary>True for water and lava, which things move through and which can be built in.</summary>
        public bool IsLiquid;
        /// <summary>True for torches, which stand on the ground or lean on a wall and which things move through.</summary>
        public bool IsTorch;
        /// <summary>True for what grows on top of other blocks. Things move through it and can be built in its place.
        /// See <see cref="Growth"/>.</summary>
        public bool IsPlant;
        /// <summary>True for glass, whole or in panes. It can be seen through and lets all light in.</summary>
        public bool IsGlass;
        /// <summary>True for glass that is only a thin wall. Its shape comes from <see cref="PaneShapes"/>.</summary>
        public bool IsPane;
        /// <summary>The light level it shines with. 0 if it doesn't. See <see cref="Lighting"/>.</summary>
        public int Glow;
        /// <summary>What its sounds start with: stone, wood, soil, sand, leaves or metal.</summary>
        public string Sound;

        /// <summary>The kind of tool that mines it faster.</summary>
        public ToolKind MinedWith;
        /// <summary>The lowest tier of that tool that gets anything out of it. 0 if bare hands will do.</summary>
        public int MinTier;

        /// <summary>For tools, what they are, how good, how much faster than a hand and how many blocks they last.
        /// A chisel's speed is in cuts per second, and it lasts that many cuts.</summary>
        public ToolKind Tool;
        public int Tier;
        public float Speed;
        public int Uses;

        public bool Mineable => (Solid || IsTorch || IsPlant) && Hardness >= 0f;
        /// <summary>True if it fills its whole space and hides what is behind it.</summary>
        public bool Opaque => Solid && !IsPipe && !IsGlass;
        /// <summary>True if no light gets through. Some comes through leaves.</summary>
        public bool StopsLight => Opaque && Sound != "leaves";
        /// <summary>True if its pictures may have see-through pixels.</summary>
        public bool HasHoles => IsPlant || IsGlass;
        /// <summary>True for what looks like a flat picture when it is carried.</summary>
        public bool IsPicture => IsItem && !IsBits || IsPlant || IsPane;
        /// <summary>Voxels in one of these. Bits are counted one by one.</summary>
        public int Unit => IsBits ? 1 : CarvedBlock.Volume;
        /// <summary>True for air, water, lava and plants: a place where something can be put.</summary>
        public bool IsOpen => Id == Blocks.Air || IsLiquid || IsPlant;
        public bool CanChisel => !IsItem && !IsLiquid && Slots == 0 && !IsPipe && !IsTable && !IsTorch && !IsPlant && !IsGlass;
        /// <summary>Most of these in one pile. Tools never share a slot, because each is worn differently.</summary>
        public int MaxStack => IsBits ? Inventory.MaxBits : Tool == ToolKind.None ? Inventory.MaxStack : 1;

        /// <summary>True if mining it with this in hand gives something.</summary>
        public bool DropsFor(BlockType held) => !IsPlant && (MinTier == 0 || (held.Tool == MinedWith && held.Tier >= MinTier));

        /// <summary>How much health a hit with this in hand takes. Axes hit the hardest.</summary>
        public int Damage => Tool switch
        {
            ToolKind.Axe => 3 + Tier,
            ToolKind.Pickaxe => 2 + Tier,
            ToolKind.Shovel => 1 + Tier,
            _ => 1,
        };

        public float SecondsToMine(BlockType held) =>
            held.Tool != ToolKind.None && held.Tool == MinedWith && held.Tier >= MinTier ? Hardness / held.Speed : Hardness;
    }

    /// <summary>
    /// Every block and item in the game. To add a block: add an id, add a Define line, and drop a 16x16 PNG
    /// with the texture's name into each style folder in Assets/Resources/Blocks. To add an item: add an id
    /// and a DefineItem line, and drop its PNG into Assets/Resources/Items. Bits are added by themselves.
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
        public const ushort Planks = 18;
        public const ushort CraftingTable = 19;
        public const ushort Stick = 20;
        // Each tier has a pickaxe, an axe and a shovel, in this order.
        public const ushort WoodenPickaxe = 21, WoodenAxe = 22, WoodenShovel = 23;
        public const ushort StonePickaxe = 24, StoneAxe = 25, StoneShovel = 26;
        public const ushort IronPickaxe = 27, IronAxe = 28, IronShovel = 29;
        public const ushort StoneChisel = 30, IronChisel = 31;
        public const ushort DaisyGrass = 32, LavenderGrass = 33, PetalGrass = 34, GoldenGrass = 35;
        public const ushort BlossomLeaves = 36, OrangeLeaves = 37, RedLeaves = 38, PineLeaves = 39;
        public const ushort Snow = 40;
        public const ushort RedRock = 41, OrangeRock = 42, PaleRock = 43;
        public const ushort Water = 44, Lava = 45;
        public const ushort Torch = 46;
        public const ushort TallGrass = 47, GoldenTallGrass = 48;
        public const ushort Glass = 49, GlassPane = 50;
        public const ushort Cobblestone = 51, Plaster = 52, Thatch = 53, SlateTiles = 54, Shingles = 55;
        public const ushort RedCloth = 56, WhiteCloth = 57, TealCloth = 58;
        public const ushort Lantern = 59, DarkPlanks = 60, TilledSoil = 61;
        public const ushort IronIngot = 62, Coal = 63;
        /// <summary>Marks a place that holds a <see cref="CarvedBlock"/>. Never an item.</summary>
        public const ushort Carved = ushort.MaxValue;

        static readonly List<BlockType> types = new List<BlockType>();
        static readonly BlockType carved = new BlockType { Id = Carved, Name = "Carved", Hardness = -1f };
        static readonly bool[] opaque = new bool[ushort.MaxValue + 1];
        static readonly List<string> textures = new List<string>();
        static readonly List<string> itemTextures = new List<string>();

        /// <summary>Texture names. Every style has one PNG for each.</summary>
        public static IReadOnlyList<string> Textures => textures;
        /// <summary>Texture names for items. These look the same in every style.</summary>
        public static IReadOnlyList<string> ItemTextures => itemTextures;
        /// <summary>The player's own hand, among <see cref="ItemTextures"/>. It isn't an item.</summary>
        public static int HandTexture { get; }
        public static int Count => types.Count;

        static Blocks()
        {
            types.Add(new BlockType { Id = Air, Name = "Air", Solid = false });
            Define(Grass, "Grass", 0.8f, "grass_side", top: "grass_top", bottom: "dirt", drop: Dirt, minedWith: ToolKind.Shovel);
            Define(Dirt, "Dirt", 0.7f, "dirt", minedWith: ToolKind.Shovel);
            Define(Stone, "Stone", 5f, "stone", minedWith: ToolKind.Pickaxe, minTier: 1);
            Define(Sand, "Sand", 0.6f, "sand", sound: "sand", minedWith: ToolKind.Shovel);
            Define(Log, "Log", 1.8f, "log_side", top: "log_top", bottom: "log_top", burns: 10f, minedWith: ToolKind.Axe);
            Define(Leaves, "Leaves", 0.3f, "leaves", sound: "leaves", minedWith: ToolKind.Axe);
            Define(CoalOre, "Coal Ore", 6f, "coal_ore", drop: Coal, burns: 40f, minedWith: ToolKind.Pickaxe, minTier: 1);
            Define(IronOre, "Iron Ore", 8f, "iron_ore", minedWith: ToolKind.Pickaxe, minTier: 2);
            Define(Bedrock, "Bedrock", -1f, "bedrock", sound: "stone");
            Define(Chest, "Chest", 1.5f, "chest_side", top: "chest_top", bottom: "chest_top", slots: 27, minedWith: ToolKind.Axe);
            Define(Pipe, "Pipe", 0.3f, "pipe", isPipe: true, sound: "metal", minedWith: ToolKind.Pickaxe);
            Define(Furnace, "Furnace", 3f, "furnace_side", top: "furnace_top", bottom: "furnace_top", isMachine: true, minedWith: ToolKind.Pickaxe);
            Define(Crusher, "Crusher", 3f, "crusher_side", top: "crusher_top", bottom: "crusher_top", isMachine: true, sound: "metal", minedWith: ToolKind.Pickaxe);
            Define(Iron, "Iron", 5f, "iron", sound: "metal", minedWith: ToolKind.Pickaxe);
            Define(CrushedIron, "Crushed Iron", 0.8f, "crushed_iron", sound: "sand", minedWith: ToolKind.Shovel);
            Define(Brick, "Brick", 4f, "brick", minedWith: ToolKind.Pickaxe);
            Define(SortingPipe, "Sorting Pipe", 0.3f, "sorting_pipe", isPipe: true, isSorter: true, sound: "metal", minedWith: ToolKind.Pickaxe);
            Define(Planks, "Planks", 1.5f, "planks", burns: 5f, minedWith: ToolKind.Axe);
            Define(CraftingTable, "Crafting Table", 1.5f, "table_side", top: "table_top", bottom: "planks", isTable: true, minedWith: ToolKind.Axe);
            DefineItem(Stick, "Stick", "stick", burns: 2f);
            DefineTools(WoodenPickaxe, "Wooden", tier: 1, speed: 3f, uses: 64);
            DefineTools(StonePickaxe, "Stone", tier: 2, speed: 5f, uses: 128);
            DefineTools(IronPickaxe, "Iron", tier: 3, speed: 8f, uses: 256);
            DefineTool(StoneChisel, "Stone", ToolKind.Chisel, tier: 2, speed: 5f, uses: 512);
            DefineTool(IronChisel, "Iron", ToolKind.Chisel, tier: 3, speed: 8f, uses: 2048);
            Define(DaisyGrass, "Daisy Grass", 0.8f, "grass_side", top: "daisy_top", bottom: "dirt", drop: Dirt, minedWith: ToolKind.Shovel);
            Define(LavenderGrass, "Lavender Grass", 0.8f, "grass_side", top: "lavender_top", bottom: "dirt", drop: Dirt, minedWith: ToolKind.Shovel);
            Define(PetalGrass, "Petal Grass", 0.8f, "grass_side", top: "petal_top", bottom: "dirt", drop: Dirt, minedWith: ToolKind.Shovel);
            Define(GoldenGrass, "Golden Grass", 0.8f, "golden_grass_side", top: "golden_grass_top", bottom: "dirt", drop: Dirt, minedWith: ToolKind.Shovel);
            Define(BlossomLeaves, "Blossom Leaves", 0.3f, "blossom_leaves", sound: "leaves", minedWith: ToolKind.Axe);
            Define(OrangeLeaves, "Orange Leaves", 0.3f, "orange_leaves", sound: "leaves", minedWith: ToolKind.Axe);
            Define(RedLeaves, "Red Leaves", 0.3f, "red_leaves", sound: "leaves", minedWith: ToolKind.Axe);
            Define(PineLeaves, "Pine Leaves", 0.3f, "pine_leaves", sound: "leaves", minedWith: ToolKind.Axe);
            Define(Snow, "Snow", 0.5f, "snow", sound: "sand", minedWith: ToolKind.Shovel);
            Define(RedRock, "Red Rock", 4f, "red_rock", minedWith: ToolKind.Pickaxe, minTier: 1);
            Define(OrangeRock, "Orange Rock", 4f, "orange_rock", minedWith: ToolKind.Pickaxe, minTier: 1);
            Define(PaleRock, "Pale Rock", 4f, "pale_rock", minedWith: ToolKind.Pickaxe, minTier: 1);

            Define(Water, "Water", -1f, "water", isLiquid: true);
            Define(Lava, "Lava", -1f, "lava", isLiquid: true, glow: 15);
            Define(Torch, "Torch", 0.1f, "torch", top: "torch_top", sound: "wood", isTorch: true, glow: 14);
            Define(TallGrass, "Tall Grass", 0.05f, "tall_grass", sound: "leaves", isPlant: true);
            Define(GoldenTallGrass, "Golden Tall Grass", 0.05f, "golden_tall_grass", sound: "leaves", isPlant: true);
            Define(Glass, "Glass", 0.4f, "glass", isGlass: true, minedWith: ToolKind.Pickaxe);
            Define(GlassPane, "Glass Pane", 0.3f, "glass", top: "glass_edge", bottom: "glass_edge", isGlass: true, isPane: true, minedWith: ToolKind.Pickaxe);
            Define(Cobblestone, "Cobblestone", 4f, "cobblestone", minedWith: ToolKind.Pickaxe, minTier: 1);
            Define(Plaster, "Plaster", 2f, "plaster", minedWith: ToolKind.Pickaxe);
            Define(Thatch, "Thatch", 0.5f, "thatch", sound: "sand", burns: 4f, minedWith: ToolKind.Axe);
            Define(SlateTiles, "Slate Tiles", 3f, "slate_tiles", minedWith: ToolKind.Pickaxe);
            Define(Shingles, "Shingles", 1.2f, "shingles", burns: 4f, minedWith: ToolKind.Axe);
            Define(RedCloth, "Red Cloth", 0.4f, "red_cloth", sound: "sand", burns: 3f, minedWith: ToolKind.Axe);
            Define(WhiteCloth, "White Cloth", 0.4f, "white_cloth", sound: "sand", burns: 3f, minedWith: ToolKind.Axe);
            Define(TealCloth, "Teal Cloth", 0.4f, "teal_cloth", sound: "sand", burns: 3f, minedWith: ToolKind.Axe);
            Define(Lantern, "Lantern", 0.5f, "lantern", glow: 15, minedWith: ToolKind.Pickaxe);
            Define(DarkPlanks, "Dark Planks", 1.5f, "dark_planks", burns: 5f, minedWith: ToolKind.Axe);
            Define(TilledSoil, "Tilled Soil", 0.7f, "dirt", top: "tilled_soil", drop: Dirt, minedWith: ToolKind.Shovel);
            DefineItem(IronIngot, "Iron Ingot", "iron_ingot");
            DefineItem(Coal, "Coal", "coal", burns: 40f);
            HandTexture = Texture(itemTextures, "hand");

            // These go last, so their ids are free to move when something is added above.
            int count = types.Count;
            for (ushort id = 1; id < count; id++)
                if (types[id].CanChisel && types[id].Mineable) DefineBits(types[id]);
            foreach (BlockType type in types) opaque[type.Id] = type.Opaque;
        }

        public static BlockType Get(ushort id) => id == Carved ? carved : types[id];

        /// <summary>
        /// The same as <see cref="BlockType.Opaque"/>, but quicker, for what looks at every block. False for carved ones,
        /// which may have holes.
        /// </summary>
        internal static bool IsOpaque(ushort id) => opaque[id];

        /// <summary>Finds a block by name. Saves use names, so renaming a block turns saved ones into air.</summary>
        public static bool TryFind(string name, out ushort id)
        {
            int index = types.FindIndex(type => type.Name == name);
            id = index < 0 ? Air : (ushort)index;
            return index >= 0;
        }

        static void Define(ushort id, string name, float hardness, string side, string top = null, string bottom = null,
            ushort drop = Air, int slots = 0, bool isPipe = false, bool isMachine = false, float burns = 0f, bool isSorter = false,
            bool isTable = false, bool isLiquid = false, bool isTorch = false, bool isPlant = false, bool isGlass = false,
            bool isPane = false, int glow = 0, ToolKind minedWith = ToolKind.None, int minTier = 0, string sound = null)
        {
            Add(new BlockType
            {
                Id = id,
                Name = name,
                Hardness = hardness,
                Drop = drop == Air ? id : drop,
                Slots = isMachine ? Machine.Slots : slots,
                IsPipe = isPipe,
                IsMachine = isMachine,
                IsSorter = isSorter,
                IsTable = isTable,
                IsLiquid = isLiquid,
                IsTorch = isTorch,
                IsPlant = isPlant,
                IsGlass = isGlass,
                IsPane = isPane,
                Glow = glow,
                Solid = !isLiquid && !isTorch && !isPlant,
                Burns = burns,
                MinedWith = minedWith,
                MinTier = minTier,
                Sound = sound ?? (minedWith == ToolKind.Axe ? "wood" : minedWith == ToolKind.Shovel ? "soil" : "stone"),
                Side = Texture(textures, side),
                Top = Texture(textures, top ?? side),
                Bottom = Texture(textures, bottom ?? side),
            });
        }

        static BlockType DefineItem(ushort id, string name, string texture, float burns = 0f)
        {
            int picture = Texture(itemTextures, texture);
            var item = new BlockType
            {
                Id = id, Name = name, Hardness = -1f, Solid = false, IsItem = true, Drop = id, Burns = burns,
                Top = picture, Side = picture, Bottom = picture,
            };
            Add(item);
            return item;
        }

        static void DefineTools(ushort first, string material, int tier, float speed, int uses)
        {
            for (ToolKind kind = ToolKind.Pickaxe; kind <= ToolKind.Shovel; kind++)
                DefineTool((ushort)(first + (int)kind - 1), material, kind, tier, speed, uses);
        }

        static void DefineTool(ushort id, string material, ToolKind kind, int tier, float speed, int uses)
        {
            BlockType tool = DefineItem(id, $"{material} {kind}", $"{material}_{kind}".ToLowerInvariant());
            tool.Tool = kind;
            tool.Tier = tier;
            tool.Speed = speed;
            tool.Uses = uses;
        }

        static void DefineBits(BlockType block)
        {
            var id = (ushort)types.Count;
            Add(new BlockType
            {
                Id = id, Name = block.Name + " Bits", Hardness = -1f, Solid = false, IsItem = true, IsBits = true, Drop = id,
                Top = block.Top, Side = block.Side, Bottom = block.Bottom,
            });
            types[id].Material = block.Id;
            block.Bits = id;
        }

        static void Add(BlockType type)
        {
            if (type.Id != types.Count)
                throw new System.InvalidOperationException($"'{type.Name}' must be defined in id order.");
            type.Material = type.Id;
            types.Add(type);
        }

        static int Texture(List<string> list, string texture)
        {
            int index = list.IndexOf(texture);
            if (index >= 0) return index;
            list.Add(texture);
            return list.Count - 1;
        }
    }
}
