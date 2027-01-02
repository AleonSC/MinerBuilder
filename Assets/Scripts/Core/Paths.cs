using System;
using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Finds ways on foot from one place to another: around walls, up and down single blocks, never into water or lava.</summary>
    public sealed class Paths
    {
        /// <summary>How many places it looks at before it takes the closest one it found.</summary>
        const int Effort = 500;
        const int MaxDrop = 3;
        const int StraightCost = 5, DiagonalCost = 7, ClimbCost = 3;
        static readonly Vector2Int[] Sides =
        {
            new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
            new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1),
        };

        readonly VoxelWorld world;
        readonly Dictionary<Vector3Int, (int Cost, Vector3Int From)> known = new Dictionary<Vector3Int, (int, Vector3Int)>();
        // The most promising places first, as a heap.
        readonly List<(int Cost, Vector3Int Place)> open = new List<(int, Vector3Int)>();

        public Paths(VoxelWorld world) => this.world = world;

        /// <summary>
        /// Fills in the places to walk through, the next one first and without the start. They lead as close to the goal as
        /// it gets. Something this many blocks tall walks there.
        /// </summary>
        public void Find(Vector3Int start, Vector3Int goal, int height, List<Vector3Int> steps)
        {
            steps.Clear();
            known.Clear();
            open.Clear();
            known[start] = (0, start);
            Push(Guess(start, goal), start);
            Vector3Int best = start;
            for (int i = 0; i < Effort && open.Count > 0; i++)
            {
                Vector3Int place = Pop();
                if (Guess(place, goal) < Guess(best, goal)) best = place;
                if (place == goal) break;
                int cost = known[place].Cost;
                for (int side = 0; side < Sides.Length; side++)
                {
                    if (!Step(place, Sides[side], height, out Vector3Int next)) continue;
                    int total = cost + (side < 4 ? StraightCost : DiagonalCost) + (next.y > place.y ? ClimbCost : 0);
                    if (known.TryGetValue(next, out (int Cost, Vector3Int From) before) && before.Cost <= total) continue;
                    known[next] = (total, place);
                    Push(total + Guess(next, goal), next);
                }
            }
            for (Vector3Int place = best; place != start; place = known[place].From) steps.Add(place);
            steps.Reverse();
        }

        /// <summary>Where a step to one side leads to. Returns false if that isn't possible.</summary>
        bool Step(Vector3Int place, Vector2Int side, int height, out Vector3Int next)
        {
            next = place + new Vector3Int(side.x, 0, side.y);
            // Around corners only where there is room for the whole body, and on the same level.
            bool diagonal = side.x != 0 && side.y != 0;
            if (diagonal && !(IsOpen(place + new Vector3Int(side.x, 0, 0), height) && IsOpen(place + new Vector3Int(0, 0, side.y), height))) return false;
            if (!IsOpen(next, height))
            {
                next.y++;
                return !diagonal && IsSolid(next + Vector3Int.down) && IsOpen(next, height) && IsOpen(place + Vector3Int.up, height);
            }
            for (int down = 0; down <= MaxDrop; down++, next.y--)
            {
                if (world.IsLiquid(next)) return false;
                if (IsSolid(next + Vector3Int.down)) return down == 0 || !diagonal;
            }
            return false;
        }

        bool IsOpen(Vector3Int place, int height)
        {
            for (int up = 0; up < height; up++)
                if (IsSolid(place + Vector3Int.up * up)) return false;
            return true;
        }

        bool IsSolid(Vector3Int p) => world.IsSolid(p.x, p.y, p.z);

        static int Guess(Vector3Int a, Vector3Int b)
        {
            int x = Math.Abs(a.x - b.x), z = Math.Abs(a.z - b.z);
            return Math.Max(x, z) * StraightCost + Math.Min(x, z) * (DiagonalCost - StraightCost) + Math.Abs(a.y - b.y) * ClimbCost;
        }

        void Push(int cost, Vector3Int place)
        {
            open.Add((cost, place));
            for (int i = open.Count - 1; i > 0 && open[i].Cost < open[(i - 1) / 2].Cost; i = (i - 1) / 2) Swap(i, (i - 1) / 2);
        }

        Vector3Int Pop()
        {
            Vector3Int place = open[0].Place;
            open[0] = open[open.Count - 1];
            open.RemoveAt(open.Count - 1);
            for (int i = 0; ;)
            {
                int least = i;
                for (int child = i * 2 + 1; child <= i * 2 + 2 && child < open.Count; child++)
                    if (open[child].Cost < open[least].Cost) least = child;
                if (least == i) return place;
                Swap(i, least);
                i = least;
            }
        }

        void Swap(int a, int b) => (open[a], open[b]) = (open[b], open[a]);
    }
}
