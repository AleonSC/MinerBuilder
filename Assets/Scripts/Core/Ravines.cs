using System;
using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// Long, narrow and very deep cracks in the ground. One kind is open to the sky. The other is somewhere below,
    /// some of them with lava along the bottom. Caves and mineshafts run into both.
    /// </summary>
    public sealed class Ravines
    {
        // There is one ravine of each kind at most in each square this big.
        const int Cell = 176;
        const float OpenChance = 0.7f, BuriedChance = 0.6f;
        // Ravines are made of this many straight pieces at most on each side of their middle.
        const int MostPieces = 14, FewestPieces = 6;
        const int PieceLength = 4;
        // How many blocks a ravine is wide on each side of its line, in the middle of it.
        const float Narrowest = 4f, Widest = 7.5f;
        // How far the walls go in and out, as a share of the width and in blocks.
        const float Ledges = 0.3f, Bumps = 2f;
        const int Reach = MostPieces * PieceLength + 10;
        // Cliffs and mountains make it look for another spot if the land goes up or down more than this along it.
        const int MostSlope = 14;
        const int Attempts = 60, AttemptsAtStart = 400;

        /// <summary>The land where a ravine could be open.</summary>
        public struct Ground
        {
            /// <summary>Y of the highest solid block.</summary>
            public int Y;
            /// <summary>False near water, arches and the start, and on rocks that would fall over.</summary>
            public bool CanOpen;
        }

        sealed class Ravine
        {
            public bool IsOpen;
            public readonly List<Vector2> Line = new List<Vector2>();
            /// <summary>The ends of its box, with its walls.</summary>
            public Vector2 Low, High;
            public int Floor, Top;
            public float Width;
            /// <summary>Gives each ravine ledges of its own.</summary>
            public int Id;
        }

        /// <summary>A ravine in one column.</summary>
        public readonly struct Slice
        {
            /// <summary>Y of the lowest and the highest place that could be hollow.</summary>
            public readonly int Floor, Highest;
            readonly float away, width;
            readonly int top, id, x, z;
            readonly bool isOpen;

            internal Slice(int id, bool isOpen, int floor, int top, float away, float width, int x, int z)
            {
                this.id = id;
                this.isOpen = isOpen;
                this.top = top;
                Floor = floor;
                // Land next to the line can be a bit higher, and is split as well.
                Highest = isOpen ? top + MostSlope : top;
                this.away = away;
                this.width = width;
                this.x = x;
                this.z = z;
            }

            internal bool IsHollow(in SeedNoise noise, int y)
            {
                if (y < Floor || y > Highest) return false;
                float up = (y - Floor) / (float)(top - Floor);
                // Narrow at the bottom, and below ground also at the top.
                float share = Mathf.Lerp(0.45f, 1f, up / 0.4f);
                if (isOpen) share -= 0.2f * Mathf.Clamp01((up - 0.6f) / 0.4f);
                else if (up > 0.6f) share = Mathf.Sqrt(Mathf.Clamp01(1f - (up - 0.6f) * (up - 0.6f) / 0.16f));
                // Every few blocks up, the walls stand back or stick out.
                share *= 1f - Ledges / 2f + (noise.Random01(id, y >> 1, 0, 132) - 0.5f) * Ledges;
                float bump = (noise.Smooth(x / 7f, y / 6f, z / 7f, 133) - 0.5f) * Mathf.Min(Bumps, width);
                return away < width * share + bump;
            }
        }

        readonly SeedNoise noise;
        readonly Func<int, int, Ground> groundAt;
        // By square, and with a Y of 1 for the ones below ground. Null where there is none.
        readonly Dictionary<Vector3Int, Ravine> ravines = new Dictionary<Vector3Int, Ravine>();
        readonly List<Slice> slices = new List<Slice>();

        public Ravines(int seed, Func<int, int, Ground> groundAt)
        {
            noise = new SeedNoise(seed);
            this.groundAt = groundAt;
        }

        /// <summary>Lists the ravines in a column. The list is used again for the next one.</summary>
        public List<Slice> At(int x, int z)
        {
            slices.Clear();
            for (int cz = CellOf(z - Reach); cz <= CellOf(z + Reach); cz++)
            for (int cx = CellOf(x - Reach); cx <= CellOf(x + Reach); cx++)
            for (int buried = 0; buried < 2; buried++)
            {
                Ravine ravine = RavineAt(new Vector3Int(cx, buried, cz));
                if (ravine != null && TrySlice(ravine, x, z, out Slice slice)) slices.Add(slice);
            }
            return slices;
        }

        /// <summary>True if a place anywhere in the world is inside a ravine.</summary>
        public bool IsHollow(int x, int y, int z)
        {
            foreach (Slice slice in At(x, z))
                if (slice.IsHollow(noise, y)) return true;
            return false;
        }

        /// <summary>True if a slice has a place hollow.</summary>
        public bool IsHollow(in Slice slice, int y) => slice.IsHollow(noise, y);

        /// <summary>True on top of a ravine that is open to the sky, or up to some blocks away from its walls.</summary>
        public bool IsOpenAt(int x, int z, float around = 0f) => IsOpen(x, z, around, Reach);

        /// <summary>The same for a larger distance, which needs to look at more squares.</summary>
        public bool IsOpenWithin(int x, int z, int distance) => IsOpen(x, z, distance, Reach + distance);

        bool IsOpen(int x, int z, float around, int reach)
        {
            for (int cz = CellOf(z - reach); cz <= CellOf(z + reach); cz++)
            for (int cx = CellOf(x - reach); cx <= CellOf(x + reach); cx++)
            {
                Ravine ravine = RavineAt(new Vector3Int(cx, 0, cz));
                if (ravine != null && DistanceTo(ravine, x, z, Bumps + around, out _) < ravine.Width + Bumps / 2f + around) return true;
            }
            return false;
        }

        /// <summary>The line along the bottom of a square's ravine, from one end to the other. Null if it has none.</summary>
        public IReadOnlyList<Vector3Int> LineOf(Vector2Int square, bool buried)
        {
            Ravine ravine = RavineAt(new Vector3Int(square.x, buried ? 1 : 0, square.y));
            if (ravine == null) return null;
            var line = new List<Vector3Int>();
            foreach (Vector2 point in ravine.Line)
            {
                int x = Mathf.RoundToInt(point.x), z = Mathf.RoundToInt(point.y);
                if (TrySlice(ravine, x, z, out Slice slice)) line.Add(new Vector3Int(x, slice.Floor, z));
            }
            return line;
        }

        static int CellOf(int position) => Mathf.FloorToInt(position / (float)Cell);

        /// <summary>The distance to a ravine's line, and how far along it that is from 0 to 1.</summary>
        static float DistanceTo(Ravine ravine, int x, int z, float around, out float along)
        {
            along = 0f;
            if (x < ravine.Low.x - around || z < ravine.Low.y - around || x > ravine.High.x + around || z > ravine.High.y + around) return float.MaxValue;
            var spot = new Vector2(x, z);
            float nearest = float.MaxValue;
            for (int i = 0; i + 1 < ravine.Line.Count; i++)
            {
                Vector2 piece = ravine.Line[i + 1] - ravine.Line[i], to = spot - ravine.Line[i];
                float part = Mathf.Clamp01(Vector2.Dot(to, piece) / piece.sqrMagnitude);
                float distance = (to - piece * part).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                along = (i + part) / (ravine.Line.Count - 1);
            }
            return Mathf.Sqrt(nearest);
        }

        bool TrySlice(Ravine ravine, int x, int z, out Slice slice)
        {
            slice = default;
            float away = DistanceTo(ravine, x, z, Bumps, out float along);
            if (away > ravine.Width + Bumps) return false;
            // It gets narrow towards its ends, and its floor comes up.
            float middle = Mathf.Sin(along * Mathf.PI);
            float width = ravine.Width * Mathf.Sqrt(Mathf.Max(middle, 0f));
            float rise = (1f - middle) * (1f - middle) * 0.5f + (noise.Smooth(x / 11f, z / 11f, 134) - 0.5f) * 0.1f;
            int floor = Mathf.Max(ravine.Floor + Mathf.RoundToInt(rise * (ravine.Top - ravine.Floor)), Caves.Lowest);
            slice = new Slice(ravine.Id, ravine.IsOpen, floor, ravine.Top, away, width, x, z);
            return true;
        }

        // Layout

        Ravine RavineAt(Vector3Int key)
        {
            if (!ravines.TryGetValue(key, out Ravine ravine)) ravines.Add(key, ravine = LayOut(key));
            return ravine;
        }

        Ravine LayOut(Vector3Int key)
        {
            bool isOpen = key.y == 0, atStart = key.x == 0 && key.z == 0;
            int rolls = 0;
            float Roll() => noise.Random01(key.x, rolls++, key.z, isOpen ? 130 : 131);
            // It tries harder near the start, where nearly every world has one of each.
            if (Roll() > (isOpen ? OpenChance : BuriedChance) && !atStart) return null;

            int attempts = !isOpen ? 1 : atStart ? AttemptsAtStart : Attempts;
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                var ravine = new Ravine { IsOpen = isOpen, Id = key.x * 7919 + key.z * 4 + key.y, Width = Mathf.Lerp(Narrowest, Widest, Roll()) };
                // Away from the edges of its square, so it seldom runs into the next one. The start takes any spot in the end.
                float edge = atStart ? 0.2f * (1f - attempt / (float)attempts) : 0.2f;
                var middle = new Vector2(key.x + Mathf.Lerp(edge, 1f - edge, Roll()), key.z + Mathf.Lerp(edge, 1f - edge, Roll())) * Cell;
                float heading = Roll() * Mathf.PI * 2f, bend = (Roll() - 0.5f) * 0.12f;
                // Shorter ones fit in more places, so those come last.
                int most = (int)Mathf.Lerp(MostPieces, FewestPieces, (float)attempt / attempts);
                int pieces = FewestPieces + (int)(Roll() * (most - FewestPieces + 1));
                float deep = Roll(), tall = Roll();

                // From the middle out to both ends.
                ravine.Line.Add(middle);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 at = middle;
                    float turn = heading;
                    for (int i = 0; i < pieces; i++)
                    {
                        turn += side * bend + (Roll() - 0.5f) * 0.45f;
                        at += new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * (side * PieceLength);
                        ravine.Line.Insert(side < 0 ? 0 : ravine.Line.Count, at);
                    }
                }
                ravine.Low = ravine.High = middle;
                foreach (Vector2 point in ravine.Line)
                {
                    ravine.Low = Vector2.Min(ravine.Low, point);
                    ravine.High = Vector2.Max(ravine.High, point);
                }
                ravine.Low -= Vector2.one * ravine.Width;
                ravine.High += Vector2.one * ravine.Width;

                if (isOpen)
                {
                    if (!CanOpen(ravine, out int lowest, out int highest)) continue;
                    // Deep enough to run into the mines below.
                    ravine.Floor = lowest - 34 - (int)(deep * 24f);
                    ravine.Top = highest;
                }
                else
                {
                    // From the lava at the bottom of the world up to just below the surface.
                    ravine.Floor = Caves.LavaLevel - 4 + (int)(deep * deep * 75f);
                    ravine.Top = ravine.Floor + 28 + (int)(tall * 22f);
                }
                return ravine;
            }
            return null;
        }

        /// <summary>True if the whole line of a ravine is on land that it can split.</summary>
        bool CanOpen(Ravine ravine, out int lowest, out int highest)
        {
            lowest = int.MaxValue;
            highest = int.MinValue;
            for (int i = 0; i < ravine.Line.Count; i++)
            {
                Vector2 point = ravine.Line[i], piece = ravine.Line[Mathf.Max(i, 1)] - ravine.Line[Mathf.Max(i, 1) - 1];
                var beside = new Vector2(-piece.y, piece.x) * (ravine.Width / PieceLength);
                for (int side = -1; side <= 1; side++)
                {
                    Ground ground = groundAt(Mathf.RoundToInt(point.x + beside.x * side), Mathf.RoundToInt(point.y + beside.y * side));
                    lowest = Mathf.Min(lowest, ground.Y);
                    highest = Mathf.Max(highest, ground.Y);
                    if (!ground.CanOpen || highest - lowest > MostSlope) return false;
                }
            }
            return true;
        }
    }
}
