using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    public enum AnimalWay { Walks, Swims, Flies }

    /// <summary>How a part of an animal moves. Legs of the two kinds take turns.</summary>
    public enum PartMotion { None, Head, Tail, Leg, OtherLeg, RightWing, LeftWing }

    /// <summary>
    /// A box an animal is made of, in pixels of 16 to a block. It is measured from the ground below the animal's
    /// middle, with x to its right and z to its front.
    /// </summary>
    public sealed class AnimalPart
    {
        /// <summary>The lowest corner.</summary>
        public Vector3 From;
        public Vector3Int Size;
        /// <summary>
        /// The top left corner of its faces on the picture. Its top and bottom lie next to each other there. Right side,
        /// front, left side and back follow in a row below.
        /// </summary>
        public Vector2Int Picture;
        public PartMotion Motion;
        /// <summary>What it turns around.</summary>
        public Vector3 Pivot;
    }

    /// <summary>A kind of animal: where it lives, how it gets around and what it looks like. To add one, add it to <see cref="All"/>.</summary>
    public sealed class AnimalKind
    {
        public static readonly AnimalKind Rabbit = new AnimalKind
        {
            Name = "Rabbit", Pictures = new[] { "rabbit_1", "rabbit_2" },
            LivesOn = new[] { Blocks.Grass, Blocks.DaisyGrass, Blocks.LavenderGrass, Blocks.GoldenGrass },
            Width = 0.35f, Height = 0.5f, WalkSpeed = 1.6f, RunSpeed = 6f, Shy = 7f, Stride = 1.2f, Hop = 0.22f, Graze = 50f,
            Group = new Vector2Int(1, 3), Most = 8,
            Parts = new[]
            {
                Part(-2f, 2f, -4f, 4, 4, 7, 0, 0),
                Part(-2f, 5f, 2f, 4, 4, 4, 24, 0, PartMotion.Head, 6f, 3f),
                Part(-2f, 9f, 3f, 1, 4, 1, 42, 0, PartMotion.Head, 6f, 3f),
                Part(1f, 9f, 3f, 1, 4, 1, 42, 0, PartMotion.Head, 6f, 3f),
                Part(-1f, 4f, -5f, 2, 2, 1, 48, 0),
                Part(-1.9f, 0f, 1.5f, 1, 3, 1, 42, 8, PartMotion.Leg, 2.5f, 2f),
                Part(0.9f, 0f, 1.5f, 1, 3, 1, 42, 8, PartMotion.Leg, 2.5f, 2f),
                Part(-2.5f, 0f, -4.5f, 2, 4, 4, 0, 14, PartMotion.OtherLeg, 3f, -2.5f),
                Part(0.5f, 0f, -4.5f, 2, 4, 4, 0, 14, PartMotion.OtherLeg, 3f, -2.5f),
            },
        };

        public static readonly AnimalKind Sheep = new AnimalKind
        {
            Name = "Sheep", Pictures = new[] { "sheep_1", "sheep_2" },
            LivesOn = new[] { Blocks.Grass, Blocks.DaisyGrass, Blocks.LavenderGrass },
            Width = 0.7f, Height = 1f, WalkSpeed = 1.1f, RunSpeed = 3.8f, Shy = 3.5f, Stride = 1.2f, Graze = 70f,
            Group = new Vector2Int(2, 5), Most = 8,
            Parts = new[]
            {
                Part(-5f, 6f, -7f, 10, 9, 13, 0, 0),
                Part(-3f, 10f, 5f, 6, 6, 6, 0, 24, PartMotion.Head, 12f, 5f),
                Part(-4f, 0f, 2f, 3, 7, 3, 26, 24, PartMotion.Leg, 6f, 3.5f),
                Part(1f, 0f, 2f, 3, 7, 3, 26, 24, PartMotion.OtherLeg, 6f, 3.5f),
                Part(-4f, 0f, -6f, 3, 7, 3, 26, 24, PartMotion.OtherLeg, 6f, -4.5f),
                Part(1f, 0f, -6f, 3, 7, 3, 26, 24, PartMotion.Leg, 6f, -4.5f),
            },
        };

        public static readonly AnimalKind Deer = new AnimalKind
        {
            Name = "Deer", Pictures = new[] { "deer" },
            LivesOn = new[] { Blocks.GoldenGrass, Blocks.PetalGrass },
            Width = 0.6f, Height = 1.7f, WalkSpeed = 1.5f, RunSpeed = 7f, Shy = 11f, Stride = 2f, Hop = 0.06f, Graze = 115f,
            Group = new Vector2Int(1, 4), Most = 8,
            Parts = new[]
            {
                Part(-3f, 11f, -8f, 6, 7, 15, 0, 0),
                Part(-1.5f, 15f, 4f, 3, 9, 4, 0, 24, PartMotion.Head, 16f, 5f),
                Part(-2f, 22f, 4.5f, 4, 4, 7, 42, 0, PartMotion.Head, 16f, 5f),
                Part(-4f, 24f, 5f, 2, 2, 1, 42, 12, PartMotion.Head, 16f, 5f),
                Part(2f, 24f, 5f, 2, 2, 1, 42, 12, PartMotion.Head, 16f, 5f),
                Part(-1.5f, 26f, 6f, 1, 5, 1, 50, 12, PartMotion.Head, 16f, 5f),
                Part(0.5f, 26f, 6f, 1, 5, 1, 50, 12, PartMotion.Head, 16f, 5f),
                Part(-3.5f, 28f, 6f, 2, 1, 1, 56, 12, PartMotion.Head, 16f, 5f),
                Part(1.5f, 28f, 6f, 2, 1, 1, 56, 12, PartMotion.Head, 16f, 5f),
                Part(-1f, 15f, -9f, 2, 3, 1, 42, 16),
                Part(-2.5f, 0f, 4f, 2, 12, 2, 16, 24, PartMotion.Leg, 11f, 5f),
                Part(0.5f, 0f, 4f, 2, 12, 2, 16, 24, PartMotion.OtherLeg, 11f, 5f),
                Part(-2.5f, 0f, -7f, 2, 12, 2, 16, 24, PartMotion.OtherLeg, 11f, -6f),
                Part(0.5f, 0f, -7f, 2, 12, 2, 16, 24, PartMotion.Leg, 11f, -6f),
            },
        };

        public static readonly AnimalKind Goat = new AnimalKind
        {
            Name = "Goat", Pictures = new[] { "goat" },
            LivesOn = new[] { Blocks.Snow },
            Width = 0.6f, Height = 1.2f, WalkSpeed = 1.4f, RunSpeed = 5f, Shy = 6f, Stride = 1.4f, Graze = 110f,
            Group = new Vector2Int(1, 3), Most = 8,
            Parts = new[]
            {
                Part(-3f, 7f, -7f, 6, 8, 13, 0, 0),
                Part(-1.5f, 11f, 4f, 3, 6, 4, 0, 24, PartMotion.Head, 12f, 5f),
                Part(-2f, 15f, 4.5f, 4, 4, 6, 40, 0, PartMotion.Head, 12f, 5f),
                Part(-1f, 12f, 9f, 2, 3, 1, 40, 12, PartMotion.Head, 12f, 5f),
                Part(-1.5f, 19f, 5f, 1, 4, 2, 48, 12, PartMotion.Head, 12f, 5f),
                Part(0.5f, 19f, 5f, 1, 4, 2, 48, 12, PartMotion.Head, 12f, 5f),
                Part(-1.5f, 22f, 3f, 1, 1, 2, 56, 12, PartMotion.Head, 12f, 5f),
                Part(0.5f, 22f, 3f, 1, 1, 2, 56, 12, PartMotion.Head, 12f, 5f),
                Part(-1f, 13f, -8f, 2, 2, 1, 40, 18),
                Part(-2.5f, 0f, 3f, 2, 8, 2, 16, 24, PartMotion.Leg, 7f, 4f),
                Part(0.5f, 0f, 3f, 2, 8, 2, 16, 24, PartMotion.OtherLeg, 7f, 4f),
                Part(-2.5f, 0f, -6f, 2, 8, 2, 16, 24, PartMotion.OtherLeg, 7f, -5f),
                Part(0.5f, 0f, -6f, 2, 8, 2, 16, 24, PartMotion.Leg, 7f, -5f),
            },
        };

        public static readonly AnimalKind Lizard = new AnimalKind
        {
            Name = "Lizard", Pictures = new[] { "lizard_1", "lizard_2" },
            LivesOn = new[] { Blocks.RedRock, Blocks.OrangeRock, Blocks.PaleRock },
            Width = 0.3f, Height = 0.2f, WalkSpeed = 1.2f, RunSpeed = 5.5f, Shy = 5f, Stride = 0.5f,
            Group = new Vector2Int(1, 2), Most = 10,
            Parts = new[]
            {
                Part(-2f, 1f, -3f, 4, 2, 7, 0, 0),
                Part(-1.5f, 1.5f, 3.5f, 3, 2, 4, 24, 0, PartMotion.Head, 2f, 4f),
                Part(-1f, 1.2f, -9.5f, 2, 1, 7, 0, 12, PartMotion.Tail, 2f, -3f),
                Part(-3f, 0f, 2f, 1, 2, 1, 24, 8, PartMotion.Leg, 1.5f, 2.5f),
                Part(2f, 0f, 2f, 1, 2, 1, 24, 8, PartMotion.OtherLeg, 1.5f, 2.5f),
                Part(-3f, 0f, -2f, 1, 2, 1, 24, 8, PartMotion.OtherLeg, 1.5f, -1.5f),
                Part(2f, 0f, -2f, 1, 2, 1, 24, 8, PartMotion.Leg, 1.5f, -1.5f),
            },
        };

        public static readonly AnimalKind Duck = new AnimalKind
        {
            Name = "Duck", Pictures = new[] { "duck_1", "duck_2" }, Way = AnimalWay.Swims,
            LivesOn = new[] { Blocks.Water },
            Width = 0.4f, Height = 0.6f, WalkSpeed = 0.8f, RunSpeed = 3f, Shy = 5f, Stride = 0.5f,
            Group = new Vector2Int(2, 4), Most = 8,
            Parts = new[]
            {
                Part(-3f, 2f, -4f, 6, 4, 8, 0, 0),
                Part(-1.5f, 5f, 2f, 3, 5, 3, 30, 0, PartMotion.Head, 6f, 3f),
                Part(-1f, 7f, 5f, 2, 1, 2, 30, 10, PartMotion.Head, 6f, 3f),
                Part(-3.5f, 3f, -4.5f, 1, 3, 6, 0, 14),
                Part(2.5f, 3f, -4.5f, 1, 3, 6, 0, 14),
                Part(-1f, 5f, -6f, 2, 1, 2, 16, 14),
                Part(-2f, 0f, 0f, 1, 2, 1, 26, 14, PartMotion.Leg, 2f, 0.5f),
                Part(1f, 0f, 0f, 1, 2, 1, 26, 14, PartMotion.OtherLeg, 2f, 0.5f),
            },
        };

        public static readonly AnimalKind Butterfly = new AnimalKind
        {
            Name = "Butterfly", Pictures = new[] { "butterfly_1", "butterfly_2", "butterfly_3" }, Way = AnimalWay.Flies,
            LivesOn = new[] { Blocks.DaisyGrass, Blocks.LavenderGrass, Blocks.PetalGrass },
            Width = 0.2f, Height = 0.15f, WalkSpeed = 1.1f, RunSpeed = 2.5f, Shy = 1.8f, Stride = 1f,
            Group = new Vector2Int(2, 4), Most = 10,
            Parts = new[]
            {
                Part(-0.5f, 0f, -2.5f, 1, 1, 5, 0, 0),
                Part(0.5f, 0.6f, -0.5f, 4, 0, 4, 14, 0, PartMotion.RightWing, 0.6f, 0f, 0.5f),
                Part(0.5f, 0.5f, -3f, 3, 0, 3, 14, 6, PartMotion.RightWing, 0.6f, 0f, 0.5f),
                Part(-4.5f, 0.6f, -0.5f, 4, 0, 4, 14, 0, PartMotion.LeftWing, 0.6f, 0f, -0.5f),
                Part(-3.5f, 0.5f, -3f, 3, 0, 3, 14, 6, PartMotion.LeftWing, 0.6f, 0f, -0.5f),
            },
        };

        public static readonly IReadOnlyList<AnimalKind> All = new[] { Rabbit, Sheep, Deer, Goat, Lizard, Duck, Butterfly };

        public string Name;
        /// <summary>File names in Assets/Resources/Animals. Each animal gets one of them at random.</summary>
        public string[] Pictures;
        /// <summary>The blocks it appears on.</summary>
        public ushort[] LivesOn;
        public AnimalWay Way;
        /// <summary>The space it takes up, in blocks.</summary>
        public float Width, Height;
        /// <summary>In blocks per second.</summary>
        public float WalkSpeed, RunSpeed;
        /// <summary>It runs away when the player gets this close.</summary>
        public float Shy;
        /// <summary>How far it gets while each leg goes back and forth once.</summary>
        public float Stride;
        /// <summary>How high it bounces on the way.</summary>
        public float Hop;
        /// <summary>How many degrees its head goes down to eat. 0 if it doesn't.</summary>
        public float Graze;
        /// <summary>The fewest and the most that appear together.</summary>
        public Vector2Int Group;
        /// <summary>The most there can be around the player.</summary>
        public int Most;
        public AnimalPart[] Parts;

        static AnimalPart Part(float x, float y, float z, int width, int height, int depth, int pictureX, int pictureY,
            PartMotion motion = PartMotion.None, float pivotY = 0f, float pivotZ = 0f, float pivotX = 0f) => new AnimalPart
        {
            From = new Vector3(x, y, z), Size = new Vector3Int(width, height, depth), Picture = new Vector2Int(pictureX, pictureY),
            Motion = motion, Pivot = new Vector3(pivotX, pivotY, pivotZ),
        };
    }
}
