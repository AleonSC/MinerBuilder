using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// Makes untouched chunks on other threads, so the game doesn't have to wait for them. Each thread has a generator
    /// of its own, and a chunk belongs to its thread until it is handed over.
    /// </summary>
    public sealed class LandWorkers : IDisposable
    {
        // What both sides use. Only touch these while holding the lock on the first one.
        readonly Queue<Vector2Int> wanted = new Queue<Vector2Int>();
        readonly List<(Vector2Int Coord, Chunk Chunk)> done = new List<(Vector2Int, Chunk)>();
        bool stopping;

        // Asked for and not handed over yet. Only the game's own thread uses this.
        readonly HashSet<Vector2Int> pending = new HashSet<Vector2Int>();
        readonly Func<LandGenerator> create;
        readonly int most;

        /// <param name="create">Makes a generator for one thread.</param>
        /// <param name="threads">How many chunks are made at the same time.</param>
        public LandWorkers(Func<LandGenerator> create, int threads)
        {
            this.create = create;
            // Enough to keep them busy for a frame. Any more would be in the way when the player turns around.
            most = threads * 6;
            for (int i = 0; i < threads; i++)
                new Thread(Work) { IsBackground = true, Name = "Land", Priority = System.Threading.ThreadPriority.BelowNormal }.Start();
        }

        /// <summary>Leaves room for the game and for drawing it.</summary>
        public static int ThreadsFor(int processors) => Mathf.Clamp(processors - 2, 1, 3);

        /// <summary>True if no more chunks can be asked for right now.</summary>
        public bool IsBusy => pending.Count >= most;

        /// <summary>True if a chunk was asked for and not handed over yet.</summary>
        public bool IsMaking(Vector2Int coord) => pending.Contains(coord);

        /// <summary>Asks for a chunk, unless that already happened.</summary>
        public void Request(Vector2Int coord)
        {
            if (!pending.Add(coord)) return;
            lock (wanted)
            {
                wanted.Enqueue(coord);
                Monitor.Pulse(wanted);
            }
        }

        /// <summary>Hands over every chunk that is done. One that couldn't be made is null.</summary>
        public void Collect(List<(Vector2Int Coord, Chunk Chunk)> into)
        {
            into.Clear();
            if (pending.Count == 0) return;
            lock (wanted)
            {
                into.AddRange(done);
                done.Clear();
            }
            foreach ((Vector2Int coord, Chunk _) in into) pending.Remove(coord);
        }

        /// <summary>Lets the threads end after the chunk they are working on.</summary>
        public void Dispose()
        {
            lock (wanted)
            {
                stopping = true;
                Monitor.PulseAll(wanted);
            }
        }

        void Work()
        {
            LandGenerator land = null;
            while (true)
            {
                Vector2Int coord;
                lock (wanted)
                {
                    while (wanted.Count == 0 && !stopping) Monitor.Wait(wanted);
                    if (stopping) return;
                    coord = wanted.Dequeue();
                }

                Chunk chunk = null;
                try
                {
                    land ??= create();
                    chunk = new Chunk();
                    land.Generate(chunk, coord);
                }
                catch (Exception e)
                {
                    // The game makes this one itself then, and runs into the same problem where it can be seen.
                    Debug.LogException(e);
                    chunk = null;
                }
                lock (wanted) done.Add((coord, chunk));
            }
        }
    }
}
