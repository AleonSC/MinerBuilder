using System;
using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// Lets tall grass grow. It comes up on grass under the open sky and gets taller in stages, and its patches get wider
    /// as the world gets older. Chunks that come in catch up with what they missed, so growing alone never has to be saved.
    /// </summary>
    public sealed class Growth
    {
        /// <summary>How many stages a plant goes through.</summary>
        public const int Stages = 5;

        /// <summary>Each chunk gets its turn once in this many seconds.</summary>
        const float RoundSeconds = 10f;

        readonly GrassPatches grass;
        readonly List<(Vector2Int Coord, Chunk Chunk)> chunks = new List<(Vector2Int, Chunk)>();
        int next;
        float due;

        /// <summary>How many seconds the world has been played. Set it before anything reads the world.</summary>
        public double Age { get; set; }

        /// <summary>Raised when something in a chunk has grown.</summary>
        public event Action<Vector2Int> Changed;

        internal Growth(int seed) => grass = new GrassPatches(seed);

        internal void Add(Vector2Int coord, Chunk chunk)
        {
            grass.Grow(chunk, coord, Age);
            chunks.Add((coord, chunk));
        }

        internal void Remove(Vector2Int coord)
        {
            int index = chunks.FindIndex(chunk => chunk.Coord == coord);
            chunks.RemoveAt(index);
            // Nobody misses their turn.
            if (index <= next) next--;
        }

        /// <summary>Lets time pass. Chunks take turns, so there is never much to do at once.</summary>
        public void Tick(float seconds)
        {
            Age += seconds;
            due = Mathf.Min(due + chunks.Count * seconds / RoundSeconds, chunks.Count);
            for (; due >= 1f; due--)
            {
                next = (next + 1) % chunks.Count;
                (Vector2Int coord, Chunk chunk) = chunks[next];
                if (grass.Grow(chunk, coord, Age)) Changed?.Invoke(coord);
            }
        }
    }
}
