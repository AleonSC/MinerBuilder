using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    public enum AnimalWay
    {
        Walks,
        /// <summary>On top of the water.</summary>
        Swims,
        /// <summary>Under water.</summary>
        Dives,
        /// <summary>Close to the ground, without ever landing.</summary>
        Flutters,
        /// <summary>Hops around, and flies to another place now and then or when it gets scared.</summary>
        Perches,
        /// <summary>Circles high up, without ever landing.</summary>
        Soars,
    }

    /// <summary>
    /// How a part of an animal moves. Legs of the two kinds take turns. Birds that land show their folded wings on the
    /// ground and the other two in the air. Arms are for monsters and swing until they are raised to fight.
    /// </summary>
    public enum PartMotion { None, Head, Tail, Leg, OtherLeg, RightWing, LeftWing, FoldedWing, Arm, OtherArm }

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
        /// <summary>True if it can be seen in the dark, like eyes.</summary>
        public bool Shines;
    }

    /// <summary>A kind of animal: where it lives, how it gets around and what it looks like. To add one, add it to <see cref="All"/>.</summary>
    public class AnimalKind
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
            Name = "Butterfly", Pictures = new[] { "butterfly_1", "butterfly_2", "butterfly_3" }, Way = AnimalWay.Flutters, WingBeat = 22f,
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

        public static readonly AnimalKind Cow = new AnimalKind
        {
            Name = "Cow", Pictures = new[] { "cow_1", "cow_2" },
            LivesOn = new[] { Blocks.Grass, Blocks.DaisyGrass },
            Width = 0.8f, Height = 1.3f, WalkSpeed = 1f, RunSpeed = 3.5f, Shy = 3f, Stride = 1.5f, Graze = 80f,
            Group = new Vector2Int(2, 4), Most = 6,
            Parts = new[]
            {
                Part(-5f, 8f, -8f, 10, 9, 16, 0, 0),
                Part(-3f, 12f, 7f, 6, 6, 6, 0, 26, PartMotion.Head, 14f, 7f),
                Part(-2f, 12f, 13f, 4, 3, 1, 24, 26, PartMotion.Head, 14f, 7f),
                Part(-4f, 17f, 9f, 1, 2, 1, 34, 26, PartMotion.Head, 14f, 7f),
                Part(3f, 17f, 9f, 1, 2, 1, 34, 26, PartMotion.Head, 14f, 7f),
                Part(-2f, 7f, -5.5f, 4, 1, 4, 24, 32),
                Part(-0.5f, 9f, -9f, 1, 7, 1, 52, 26),
                Part(-4.5f, 0f, 4f, 3, 9, 3, 0, 40, PartMotion.Leg, 8f, 5.5f),
                Part(1.5f, 0f, 4f, 3, 9, 3, 0, 40, PartMotion.OtherLeg, 8f, 5.5f),
                Part(-4.5f, 0f, -7.5f, 3, 9, 3, 0, 40, PartMotion.OtherLeg, 8f, -6f),
                Part(1.5f, 0f, -7.5f, 3, 9, 3, 0, 40, PartMotion.Leg, 8f, -6f),
            },
        };

        public static readonly AnimalKind Fox = new AnimalKind
        {
            Name = "Fox", Pictures = new[] { "fox" },
            LivesOn = new[] { Blocks.GoldenGrass, Blocks.Snow },
            Width = 0.45f, Height = 0.7f, WalkSpeed = 1.9f, RunSpeed = 7f, Shy = 9f, Stride = 1.1f, Hop = 0.03f, Graze = 35f,
            Group = new Vector2Int(1, 2), Most = 4,
            Parts = new[]
            {
                Part(-2.5f, 4f, -5f, 5, 4, 9, 0, 0),
                Part(-2.4f, 6f, 3.5f, 5, 4, 4, 28, 0, PartMotion.Head, 7f, 3.5f),
                Part(-1f, 6f, 7.5f, 2, 2, 3, 46, 0, PartMotion.Head, 7f, 3.5f),
                Part(-2.4f, 10f, 4.5f, 1, 2, 1, 56, 0, PartMotion.Head, 7f, 3.5f),
                Part(1.6f, 10f, 4.5f, 1, 2, 1, 56, 0, PartMotion.Head, 7f, 3.5f),
                Part(-1.5f, 4.5f, -11.5f, 3, 3, 7, 0, 13, PartMotion.Tail, 6f, -5f),
                Part(-2.3f, 0f, 2f, 2, 5, 2, 20, 13, PartMotion.Leg, 4.5f, 3f),
                Part(0.3f, 0f, 2f, 2, 5, 2, 20, 13, PartMotion.OtherLeg, 4.5f, 3f),
                Part(-2.3f, 0f, -4.5f, 2, 5, 2, 20, 13, PartMotion.OtherLeg, 4.5f, -3.5f),
                Part(0.3f, 0f, -4.5f, 2, 5, 2, 20, 13, PartMotion.Leg, 4.5f, -3.5f),
            },
        };

        public static readonly AnimalKind Squirrel = new AnimalKind
        {
            Name = "Squirrel", Pictures = new[] { "squirrel_1", "squirrel_2" },
            LivesOn = new[] { Blocks.GoldenGrass, Blocks.PetalGrass },
            Width = 0.25f, Height = 0.4f, WalkSpeed = 2f, RunSpeed = 6.5f, Shy = 6f, Stride = 0.8f, Hop = 0.14f, Graze = 45f,
            Group = new Vector2Int(1, 3), Most = 6,
            Parts = new[]
            {
                Part(-1.5f, 1f, -2.5f, 3, 3, 5, 0, 0),
                Part(-1.4f, 3f, 2f, 3, 3, 3, 16, 0, PartMotion.Head, 4f, 2.5f),
                Part(-1.4f, 6f, 2.5f, 1, 1, 1, 28, 0, PartMotion.Head, 4f, 2.5f),
                Part(0.6f, 6f, 2.5f, 1, 1, 1, 28, 0, PartMotion.Head, 4f, 2.5f),
                Part(-1f, 2.5f, -4.5f, 2, 5, 2, 0, 8, PartMotion.Tail, 3f, -2.5f),
                Part(-0.9f, 6f, -6f, 2, 3, 2, 8, 8, PartMotion.Tail, 3f, -2.5f),
                Part(-1.4f, 0f, 1.2f, 1, 2, 1, 32, 0, PartMotion.Leg, 1.5f, 1.7f),
                Part(0.4f, 0f, 1.2f, 1, 2, 1, 32, 0, PartMotion.Leg, 1.5f, 1.7f),
                Part(-1.9f, 0f, -2.2f, 1, 2, 2, 16, 8, PartMotion.OtherLeg, 1.5f, -1.2f),
                Part(0.9f, 0f, -2.2f, 1, 2, 2, 16, 8, PartMotion.OtherLeg, 1.5f, -1.2f),
            },
        };

        public static readonly AnimalKind Fish = new AnimalKind
        {
            Name = "Fish", Pictures = new[] { "fish_1", "fish_2" }, Way = AnimalWay.Dives,
            LivesOn = new[] { Blocks.Water },
            Width = 0.3f, Height = 0.3f, WalkSpeed = 1f, RunSpeed = 4f, Shy = 3.5f, Stride = 0.7f,
            Group = new Vector2Int(2, 5), Most = 8,
            Parts = new[]
            {
                Part(-1f, 0f, -3f, 2, 4, 6, 0, 0),
                Part(-0.9f, 0.6f, 3f, 2, 3, 1, 16, 0),
                // Fins are flat.
                Part(0f, 0f, -6f, 0, 4, 3, 22, 0, PartMotion.Tail, 2f, -3f),
                Part(0f, 4f, -2f, 0, 1, 3, 28, 0),
            },
        };

        public static readonly AnimalKind Songbird = new AnimalKind
        {
            Name = "Songbird", Pictures = new[] { "songbird_1", "songbird_2", "songbird_3" }, Way = AnimalWay.Perches,
            LivesOn = new[] { Blocks.Leaves, Blocks.BlossomLeaves, Blocks.Grass, Blocks.DaisyGrass, Blocks.LavenderGrass, Blocks.PetalGrass },
            Width = 0.25f, Height = 0.4f, WalkSpeed = 1f, RunSpeed = 2f, Shy = 6f, Stride = 0.5f, Hop = 0.1f, Graze = 55f,
            FlySpeed = 5f, Altitude = new Vector2(3f, 8f), WingBeat = 32f,
            Group = new Vector2Int(2, 4), Most = 9,
            Parts = new[]
            {
                Part(-1.5f, 1.5f, -2.5f, 3, 3, 5, 0, 0),
                Part(-1.4f, 3.5f, 1.5f, 3, 3, 3, 16, 0, PartMotion.Head, 4f, 2f),
                Part(-0.5f, 4.4f, 4.5f, 1, 1, 1, 28, 0, PartMotion.Head, 4f, 2f),
                Part(-1f, 3.2f, -5.5f, 2, 1, 3, 0, 8),
                Part(-2f, 2.3f, -2.8f, 1, 2, 4, 10, 8, PartMotion.FoldedWing),
                Part(1f, 2.3f, -2.8f, 1, 2, 4, 10, 8, PartMotion.FoldedWing),
                Part(1.3f, 4.2f, -2f, 5, 0, 4, 20, 8, PartMotion.RightWing, 4.2f, 0f, 1.3f),
                Part(-6.3f, 4.2f, -2f, 5, 0, 4, 20, 8, PartMotion.LeftWing, 4.2f, 0f, -1.3f),
                Part(-1.2f, 0f, -0.5f, 1, 2, 1, 32, 0, PartMotion.Leg, 2f, 0f),
                Part(0.2f, 0f, -0.5f, 1, 2, 1, 32, 0, PartMotion.Leg, 2f, 0f),
            },
        };

        public static readonly AnimalKind Crow = new AnimalKind
        {
            Name = "Crow", Pictures = new[] { "crow" }, Way = AnimalWay.Perches,
            LivesOn = new[] { Blocks.OrangeLeaves, Blocks.RedLeaves, Blocks.PineLeaves, Blocks.GoldenGrass },
            Width = 0.35f, Height = 0.65f, WalkSpeed = 1f, RunSpeed = 2f, Shy = 7f, Stride = 0.7f, Graze = 55f,
            FlySpeed = 6f, Altitude = new Vector2(5f, 12f), WingBeat = 13f,
            Group = new Vector2Int(2, 4), Most = 7,
            Parts = new[]
            {
                Part(-2f, 2.5f, -4f, 4, 4, 8, 0, 0),
                Part(-1.5f, 5.5f, 3f, 3, 4, 4, 24, 0, PartMotion.Head, 6f, 3.5f),
                Part(-0.5f, 6.6f, 7f, 1, 1, 3, 38, 0, PartMotion.Head, 6f, 3.5f),
                Part(-1.5f, 4.6f, -8f, 3, 1, 4, 0, 12),
                Part(-2.5f, 3.3f, -4.5f, 1, 3, 7, 14, 12, PartMotion.FoldedWing),
                Part(1.5f, 3.3f, -4.5f, 1, 3, 7, 14, 12, PartMotion.FoldedWing),
                Part(1.8f, 6f, -3f, 9, 0, 6, 30, 12, PartMotion.RightWing, 6f, 0f, 1.8f),
                Part(-10.8f, 6f, -3f, 9, 0, 6, 30, 12, PartMotion.LeftWing, 6f, 0f, -1.8f),
                Part(-1.5f, 0f, -0.5f, 1, 3, 1, 46, 0, PartMotion.Leg, 3f, 0f),
                Part(0.5f, 0f, -0.5f, 1, 3, 1, 46, 0, PartMotion.OtherLeg, 3f, 0f),
            },
        };

        public static readonly AnimalKind Eagle = new AnimalKind
        {
            Name = "Eagle", Pictures = new[] { "eagle" }, Way = AnimalWay.Soars,
            LivesOn = new[] { Blocks.Snow, Blocks.RedRock, Blocks.OrangeRock, Blocks.PaleRock },
            Width = 0.7f, Height = 0.5f, WalkSpeed = 1f, Stride = 1f,
            FlySpeed = 6.5f, Altitude = new Vector2(12f, 24f), WingBeat = 7f,
            Group = new Vector2Int(1, 2), Most = 3,
            Parts = new[]
            {
                Part(-2.5f, 0f, -6f, 5, 5, 11, 0, 0),
                Part(-2f, 1.5f, 4.5f, 4, 4, 5, 32, 0),
                Part(-1f, 2f, 9.5f, 2, 2, 2, 50, 0),
                Part(-2.4f, 2.5f, -10.5f, 5, 1, 5, 0, 16),
                Part(2f, 3.5f, -4f, 9, 1, 8, 0, 22, PartMotion.RightWing, 4f, 0f, 2f),
                Part(-11f, 3.5f, -4f, 9, 1, 8, 0, 22, PartMotion.LeftWing, 4f, 0f, -2f),
                Part(11f, 4f, -3.5f, 8, 0, 6, 34, 22, PartMotion.RightWing, 4f, 0f, 2f),
                Part(-19f, 4f, -3.5f, 8, 0, 6, 34, 22, PartMotion.LeftWing, 4f, 0f, -2f),
            },
        };

        public static readonly IReadOnlyList<AnimalKind> All = new[]
        {
            Rabbit, Sheep, Cow, Deer, Fox, Squirrel, Goat, Lizard, Duck, Fish, Butterfly, Songbird, Crow, Eagle,
        };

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
        /// <summary>For birds: how fast they fly, and the lowest and highest they go above the treetops.</summary>
        public float FlySpeed;
        public Vector2 Altitude;
        /// <summary>How fast it beats its wings.</summary>
        public float WingBeat;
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

        protected static AnimalPart Part(float x, float y, float z, int width, int height, int depth, int pictureX, int pictureY,
            PartMotion motion = PartMotion.None, float pivotY = 0f, float pivotZ = 0f, float pivotX = 0f, bool shines = false) => new AnimalPart
        {
            From = new Vector3(x, y, z), Size = new Vector3Int(width, height, depth), Picture = new Vector2Int(pictureX, pictureY),
            Motion = motion, Pivot = new Vector3(pivotX, pivotY, pivotZ), Shines = shines,
        };
    }
}
