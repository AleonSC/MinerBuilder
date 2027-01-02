using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// What a kind of monster is like. To add one: add an entry and list it in <see cref="All"/>, and drop its 64x64 picture
    /// into Assets/Resources/Monsters. Its parts work like those of an <see cref="AnimalKind"/>.
    /// </summary>
    public sealed class MonsterKind : AnimalKind
    {
        /// <summary>Quick and weak. Comes out in any shadow, often with others.</summary>
        public static readonly MonsterKind Crawler = new MonsterKind
        {
            Name = "Crawler", Pictures = new[] { "crawler" },
            MostLight = 7, Health = 8, Damage = 2, Sight = 14f,
            Width = 0.85f, Height = 0.6f, WalkSpeed = 1.4f, RunSpeed = 4.3f, Stride = 0.9f,
            Group = new Vector2Int(1, 3), Most = 6,
            Parts = new[]
            {
                Part(-4f, 3f, -6f, 8, 5, 9, 0, 0),
                Part(-3f, 2.5f, 3f, 6, 4, 4, 34, 0, PartMotion.Head, 4f, 3f),
                Part(-2.5f, 1.5f, 6.5f, 1, 1, 2, 48, 8, PartMotion.Head, 4f, 3f),
                Part(1.5f, 1.5f, 6.5f, 1, 1, 2, 48, 8, PartMotion.Head, 4f, 3f),
                Part(-2.6f, 4.6f, 6.1f, 1, 1, 1, 56, 0, PartMotion.Head, 4f, 3f, shines: true),
                Part(1.6f, 4.6f, 6.1f, 1, 1, 1, 56, 0, PartMotion.Head, 4f, 3f, shines: true),
                Part(-7f, 5f, 0.5f, 3, 1, 2, 0, 24), Part(4f, 5f, 0.5f, 3, 1, 2, 0, 24),
                Part(-7f, 5f, -2.5f, 3, 1, 2, 0, 24), Part(4f, 5f, -2.5f, 3, 1, 2, 0, 24),
                Part(-7f, 5f, -5.5f, 3, 1, 2, 0, 24), Part(4f, 5f, -5.5f, 3, 1, 2, 0, 24),
                Part(-8f, 0f, 0.5f, 1, 6, 2, 0, 16, PartMotion.Leg, 5.5f, 1.5f),
                Part(7f, 0f, 0.5f, 1, 6, 2, 0, 16, PartMotion.OtherLeg, 5.5f, 1.5f),
                Part(-8f, 0f, -2.5f, 1, 6, 2, 0, 16, PartMotion.OtherLeg, 5.5f, -1.5f),
                Part(7f, 0f, -2.5f, 1, 6, 2, 0, 16, PartMotion.Leg, 5.5f, -1.5f),
                Part(-8f, 0f, -5.5f, 1, 6, 2, 0, 16, PartMotion.Leg, 5.5f, -4.5f),
                Part(7f, 0f, -5.5f, 1, 6, 2, 0, 16, PartMotion.OtherLeg, 5.5f, -4.5f),
                Part(-0.5f, 8f, -4f, 1, 2, 2, 8, 16), Part(-0.5f, 8f, -0.5f, 1, 2, 2, 8, 16),
            },
        };

        /// <summary>Walks upright with its arms out. Needs it properly dark.</summary>
        public static readonly MonsterKind Ghoul = new MonsterKind
        {
            Name = "Ghoul", Pictures = new[] { "ghoul" },
            MostLight = 4, Health = 16, Damage = 3, Sight = 18f,
            Width = 0.6f, Height = 1.85f, WalkSpeed = 1.1f, RunSpeed = 3.3f, Stride = 1.6f,
            Group = new Vector2Int(1, 2), Most = 5,
            Parts = new[]
            {
                Part(-4f, 12f, -2f, 8, 11, 4, 0, 0),
                Part(-3.5f, 23f, -3.5f, 7, 7, 7, 24, 0),
                Part(-2.6f, 26f, 2.6f, 2, 1, 1, 52, 0, shines: true),
                Part(0.6f, 26f, 2.6f, 2, 1, 1, 52, 0, shines: true),
                Part(-4f, 0f, -2f, 4, 12, 4, 0, 16, PartMotion.Leg, 12f, 0f),
                Part(0f, 0f, -2f, 4, 12, 4, 0, 16, PartMotion.OtherLeg, 12f, 0f),
                Part(-7f, 12f, -1.5f, 3, 11, 3, 16, 16, PartMotion.Arm, 22f, 0f),
                Part(4f, 12f, -1.5f, 3, 11, 3, 16, 16, PartMotion.OtherArm, 22f, 0f),
            },
        };

        /// <summary>A walking heap of rock. Slow, hits hard, and only far below where there is hardly any light.</summary>
        public static readonly MonsterKind Brute = new MonsterKind
        {
            Name = "Brute", Pictures = new[] { "brute" },
            MostLight = 2, Highest = ChunkMesher.DeepTop, Health = 30, Damage = 6, Sight = 16f,
            Width = 0.9f, Height = 1.95f, WalkSpeed = 0.9f, RunSpeed = 2.4f, Stride = 1.8f,
            Group = new Vector2Int(1, 1), Most = 3,
            Parts = new[]
            {
                Part(-6f, 10f, -4f, 12, 14, 8, 0, 0),
                Part(-4f, 23f, -1f, 8, 7, 8, 0, 23),
                Part(-3.2f, 26f, 6.2f, 2, 1, 1, 52, 0, shines: true),
                Part(1.2f, 26f, 6.2f, 2, 1, 1, 52, 0, shines: true),
                Part(-2f, 14f, 3.2f, 4, 4, 1, 42, 4, shines: true),
                Part(-6f, 0f, -3f, 5, 11, 6, 34, 23, PartMotion.Leg, 11f, 0f),
                Part(1f, 0f, -3f, 5, 11, 6, 34, 23, PartMotion.OtherLeg, 11f, 0f),
                Part(-11f, 6f, -2.5f, 5, 18, 5, 0, 40, PartMotion.Arm, 22f, 0f),
                Part(6f, 6f, -2.5f, 5, 18, 5, 0, 40, PartMotion.OtherArm, 22f, 0f),
            },
        };

        public new static readonly IReadOnlyList<MonsterKind> All = new[] { Crawler, Ghoul, Brute };

        /// <summary>The highest light level it appears at. See <see cref="Lighting.At"/>.</summary>
        public int MostLight;
        /// <summary>It only appears below this.</summary>
        public int Highest = Chunk.Height;
        public int Health;
        /// <summary>How much health one of its blows takes.</summary>
        public int Damage;
        /// <summary>How far away it notices the player.</summary>
        public float Sight;
    }
}
