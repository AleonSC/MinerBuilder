using System.Collections.Generic;

namespace MinerBuilder
{
    /// <summary>The shape of the ground. The lowest point is at Base, and hills and bumps add up to that many blocks on top.</summary>
    public struct Relief
    {
        public float Base, Hills, Bumps;

        public Relief(float baseHeight, float hills, float bumps)
        {
            Base = baseHeight;
            Hills = hills;
            Bumps = bumps;
        }
    }

    /// <summary>
    /// A kind of area, with its own ground and trees. To add one, add it to <see cref="All"/>.
    /// <see cref="BiomeMap"/> decides where each one goes.
    /// </summary>
    public sealed class Biome
    {
        /// <summary>The only biome there was before worlds kept a list of theirs.</summary>
        public static readonly Biome WoodedHills = new Biome
        {
            Name = "Wooded Hills",
            Relief = new Relief(128f, hills: 18f, bumps: 5f),
            Surface = Blocks.Grass,
            Soil = Blocks.Dirt,
            Shore = Blocks.Sand,
            ShoreLevel = 135,
            TreeChance = 0.35f,
            Trunk = Blocks.Log,
            Leaves = Blocks.Leaves,
        };

        /// <summary>What new worlds are made of. Worlds keep the biomes they started with.</summary>
        public static readonly IReadOnlyList<Biome> All = new[] { WoodedHills };

        /// <summary>Worlds are saved with this name, so renaming a biome takes it out of them.</summary>
        public string Name;
        public Relief Relief;
        /// <summary>The top block, and what is in the three below it. Under that is stone with ores, the same everywhere.</summary>
        public ushort Surface, Soil;
        /// <summary>Replaces surface and soil where the ground is at ShoreLevel or lower. Nothing grows there. Level 0 means no shores.</summary>
        public ushort Shore;
        public int ShoreLevel;
        /// <summary>How likely each 6x6 patch is to have a tree, from 0 to 1.</summary>
        public float TreeChance;
        public ushort Trunk, Leaves;
    }
}
