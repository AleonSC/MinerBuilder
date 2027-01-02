using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// Old mines: a room, and passages branching off from there, held up by wooden frames. Some of the dead ends
    /// have a chest. One kind has stairs up to the surface. The other is far below and has no stairs, so the way
    /// in is to dig, or to find a cave or a ravine that runs into it.
    /// </summary>
    public sealed class Mineshafts
    {
        // There is one mine of each kind at most in each square this big. Worlds from before mines sprawled have smaller ones.
        const int Cell = 208, OldCell = 160;
        // How far a mine gets from its middle in those older worlds. Now they fill their square, up to its edge.
        const int OldReach = 72;
        const int Edge = 5;
        // A mine's trees have to stay this far from a chunk to matter to it.
        const int Margin = 8;
        /// <summary>A mine stops growing when it has this many passages.</summary>
        const int MostPassages = 170, MostDeepPassages = 130;
        const int OldBranches = 5;
        const int LongestPassage = 30;
        const int Attempts = 20;
        const int LongestStairs = 64;
        const int LowestFloor = Caves.HighestLake + 6;
        // Deep mines stay below all others, and above the lava at the bottom.
        const int LowestDeepFloor = Caves.LavaLevel + 6, HighestDeepFloor = LowestFloor - 8;
        /// <summary>How much ground there is at least on top of a passage.</summary>
        const int Cover = 8;
        const int StairsHeight = 4;

        /// <summary>The top of the land in one column.</summary>
        public struct Ground
        {
            /// <summary>Y of the highest solid block.</summary>
            public int Y;
            /// <summary>True near water and open ravines, where stairs can't come out.</summary>
            public bool IsUnsafe;
        }

        /// <summary>A straight passage. Stairs go one block up or down with each step.</summary>
        struct Passage
        {
            /// <summary>The lowest open block in the middle of its start.</summary>
            public Vector3Int Start;
            public Vector3Int Forward;
            public int Length, Slope;
            /// <summary>How many blocks it is wide on each side of the middle, and how high.</summary>
            public int Side, Height;
            /// <summary>Numbers of the crossings at both ends, or -1 for none. Passages may only touch at one of those.</summary>
            public int From, To;
            public bool IsEntrance, HasChest;

            public Vector3Int At(int step) => Start + Forward * step + Vector3Int.up * (Slope * step);
            public Vector3Int End => At(Length - 1);
        }

        sealed class Mine
        {
            public bool IsDeep;
            public readonly List<Passage> Passages = new List<Passage>();
        }

        /// <summary>A spot where another passage can start.</summary>
        struct Opening
        {
            public Vector3Int Start, Forward;
            public int From;
        }

        readonly SeedNoise noise;
        readonly System.Func<int, int, Ground> groundAt;
        readonly bool sprawling;
        // Null where mines are held up by whole logs and planks.
        readonly MineSupports supports;
        readonly int cellSize;
        // By square, and with a Y of 1 for the deep ones.
        readonly Dictionary<Vector3Int, Mine> mines = new Dictionary<Vector3Int, Mine>();
        readonly List<Mine> near = new List<Mine>();
        // The mine being laid out.
        Vector3Int cell;
        int rolls, crossings;
        Vector3Int middle;
        // Passages have to end inside of this.
        Vector3Int lowest, highest;
        readonly List<Opening> openings = new List<Opening>();

        /// <summary>
        /// Worlds from before mines sprawled keep their smaller ones, and have none far below. Those from before supports
        /// were chiselled keep the ones made of whole blocks.
        /// </summary>
        public Mineshafts(int seed, bool sprawling, bool chiselled, System.Func<int, int, Ground> groundAt)
        {
            this.sprawling = sprawling;
            cellSize = sprawling ? Cell : OldCell;
            if (chiselled) supports = new MineSupports();
            noise = new SeedNoise(seed);
            this.groundAt = groundAt;
        }

        /// <summary>Gets the mines around a chunk ready. Call this before anything else for that chunk.</summary>
        public void Find(int originX, int originZ)
        {
            near.Clear();
            int reach = (sprawling ? 0 : OldReach) + Margin;
            for (int z = CellOf(originZ - reach); z <= CellOf(originZ + Chunk.Size + reach); z++)
            for (int x = CellOf(originX - reach); x <= CellOf(originX + Chunk.Size + reach); x++)
            for (int deep = 0; deep < (sprawling ? 2 : 1); deep++)
            {
                Mine mine = MineAt(new Vector3Int(x, deep, z));
                if (mine.Passages.Count > 0) near.Add(mine);
            }
        }

        int CellOf(int position) => Mathf.FloorToInt(position / (float)cellSize);

        Mine MineAt(Vector3Int key)
        {
            if (!mines.TryGetValue(key, out Mine mine)) mines.Add(key, mine = LayOut(key));
            return mine;
        }

        /// <summary>The foot of the stairs' last step at the surface, for the mine in a square. Null if it has none.</summary>
        public Vector3Int? EntranceOf(Vector2Int key)
        {
            foreach (Passage passage in MineAt(new Vector3Int(key.x, 0, key.y)).Passages)
                if (passage.IsEntrance) return passage.End;
            return null;
        }

        /// <summary>The middle of the first room of the deep mine in a square. Null if there is no mine.</summary>
        public Vector3Int? DeepRoomOf(Vector2Int key)
        {
            List<Passage> passages = sprawling ? MineAt(new Vector3Int(key.x, 1, key.y)).Passages : null;
            return passages == null || passages.Count == 0 ? (Vector3Int?)null : passages[0].At(passages[0].Length / 2);
        }

        /// <summary>True where a tree would stand in the way of someone coming out of a mine.</summary>
        public bool IsAtEntrance(int x, int z)
        {
            foreach (Mine mine in near)
            foreach (Passage passage in mine.Passages)
            {
                if (!passage.IsEntrance) continue;
                Vector3Int from = passage.At(Mathf.Max(passage.Length - 8, 0)), to = passage.End + passage.Forward * 5;
                if (x >= Mathf.Min(from.x, to.x) - 3 && x <= Mathf.Max(from.x, to.x) + 3
                    && z >= Mathf.Min(from.z, to.z) - 3 && z <= Mathf.Max(from.z, to.z) + 3) return true;
            }
            return false;
        }

        /// <summary>
        /// True if no stairs come up near a place, and no passage is less than this many blocks below its ground. The
        /// reach is to each side.
        /// </summary>
        public bool LeavesRoom(Vector3Int place, int reach, int below)
        {
            for (int z = CellOf(place.z - reach); z <= CellOf(place.z + reach); z++)
            for (int x = CellOf(place.x - reach); x <= CellOf(place.x + reach); x++)
            foreach (Passage passage in MineAt(new Vector3Int(x, 0, z)).Passages)
            {
                BoxOf(passage, out Vector3Int low, out Vector3Int high);
                if (high.y > place.y - below && low.x <= place.x + reach && high.x >= place.x - reach
                    && low.z <= place.z + reach && high.z >= place.z - reach) return false;
            }
            return true;
        }

        // Layout

        float Roll() => noise.Random01(cell.x, rolls++, cell.z, cell.y == 0 ? 110 : 113);

        Mine LayOut(Vector3Int key)
        {
            var mine = new Mine { IsDeep = key.y > 0 };
            cell = key;
            rolls = crossings = 0;
            // There is always one of each near the start.
            if (Roll() > (mine.IsDeep ? 0.8f : 0.65f) && (key.x != 0 || key.z != 0)) return mine;
            if (mine.IsDeep)
            {
                int y = LowestDeepFloor + 8 + (int)(Roll() * (HighestDeepFloor - LowestDeepFloor - 16));
                middle = new Vector3Int(PickInCell(key.x), y, PickInCell(key.z));
                lowest = new Vector3Int(key.x * cellSize + Edge, LowestDeepFloor, key.z * cellSize + Edge);
                highest = new Vector3Int((key.x + 1) * cellSize - Edge, HighestDeepFloor, (key.z + 1) * cellSize - Edge);
                AddRoom(mine);
                Sprawl(mine, -1, MostDeepPassages);
                return mine;
            }

            int entrance = -1;
            Passage stairs = default;
            // Water, ravines and cliffs can be in the way, so it tries other spots until stairs fit somewhere.
            for (int attempt = 0; attempt < Attempts && entrance < 0; attempt++)
            {
                PickMiddle();
                int turn = (int)(Roll() * 4f);
                for (int i = 0; i < 4 && entrance < 0; i++)
                    if (TryEntrance(DirectionOf(turn + i), out stairs)) entrance = (turn + i) % 4;
            }

            AddRoom(mine);
            if (entrance >= 0) mine.Passages.Add(stairs);
            if (sprawling)
            {
                lowest = new Vector3Int(key.x * cellSize + Edge, LowestFloor, key.z * cellSize + Edge);
                highest = new Vector3Int((key.x + 1) * cellSize - Edge, Chunk.Height, (key.z + 1) * cellSize - Edge);
                Sprawl(mine, entrance, MostPassages);
                return mine;
            }

            lowest = new Vector3Int(middle.x - OldReach + 4, LowestFloor, middle.z - OldReach + 4);
            highest = new Vector3Int(middle.x + OldReach - 4, Chunk.Height, middle.z + OldReach - 4);
            for (int i = 0; i < 4; i++)
                if (i != entrance) Branch(mine, middle + DirectionOf(i) * 4, DirectionOf(i), 0, 0);
            return mine;
        }

        void AddRoom(Mine mine) =>
            mine.Passages.Add(new Passage { Start = middle + Vector3Int.left * 3, Forward = Vector3Int.right, Length = 7, Side = 3, Height = 4 });

        /// <summary>A position away from the edges of a square, so stairs always end inside of it.</summary>
        int PickInCell(int square) => Mathf.FloorToInt((square + (sprawling ? 0.36f + Roll() * 0.28f : 0.3f + Roll() * 0.4f)) * cellSize);

        void PickMiddle()
        {
            int x = PickInCell(cell.x), z = PickInCell(cell.z);
            int lowest = groundAt(x, z).Y;
            for (int i = 2; i < 6; i++)
            {
                Vector3Int side = ChunkMesher.Directions[i] * 20;
                lowest = Mathf.Min(lowest, groundAt(x + side.x, z + side.z).Y);
            }
            middle = new Vector3Int(x, Mathf.Max(lowest - 24 - (int)(Roll() * 12f), LowestFloor), z);
        }

        static Vector3Int DirectionOf(int turn) => ChunkMesher.Directions[2 + turn % 4];

        /// <summary>Stairs from the room up to the open air. They need to come out at the foot of a slope or on even ground.</summary>
        bool TryEntrance(Vector3Int forward, out Passage stairs)
        {
            stairs = new Passage
            {
                Start = middle + forward * 4, Forward = forward, Slope = 1, Side = 1, Height = StairsHeight, IsEntrance = true, To = -1,
            };
            for (int step = 0; step < LongestStairs; step++)
            {
                Vector3Int at = stairs.At(step);
                Ground ground = groundAt(at.x, at.z);
                // Deep below a lake is fine, and so is crossing a ravine on the way up.
                if (ground.IsUnsafe && at.y + StairsHeight + Cover > ground.Y) return false;
                if (at.y <= ground.Y) continue;
                stairs.Length = step;
                return step > 8 && at.y <= ground.Y + 2;
            }
            return false;
        }

        /// <summary>Adds passages from the room's sides until there are enough or no more fit, and then the chests.</summary>
        void Sprawl(Mine mine, int entrance, int most)
        {
            openings.Clear();
            for (int i = 0; i < 4; i++)
                if (i != entrance) openings.Add(new Opening { Start = middle + DirectionOf(i) * 4, Forward = DirectionOf(i) });

            while (openings.Count > 0 && mine.Passages.Count < most)
            {
                // Mostly goes on from the newest ones, so it gets far before it fills the gaps.
                float back = Roll();
                int pick = openings.Count - 1 - (int)(back * back * openings.Count);
                Opening opening = openings[pick];
                openings.RemoveAt(pick);
                if (!TryAdd(mine, opening, out Passage passage) || passage.To < 0) continue;

                var right = new Vector3Int(passage.Forward.z, 0, -passage.Forward.x);
                Vector3Int beside = passage.At(passage.Side > 1 ? passage.Length / 2 : passage.Length - 1);
                float ahead = Roll(), toRight = Roll(), toLeft = Roll();
                if (ahead < 0.75f) Open(passage.End + passage.Forward, passage.Forward);
                if (toRight < 0.5f) Open(beside + right * (passage.Side + 1), right);
                if (toLeft < 0.5f) Open(beside - right * (passage.Side + 1), -right);
                void Open(Vector3Int start, Vector3Int forward) =>
                    openings.Add(new Opening { Start = start, Forward = forward, From = passage.To });
            }

            var leadsOn = new HashSet<int>();
            foreach (Passage passage in mine.Passages) leadsOn.Add(passage.From);
            for (int i = 1; i < mine.Passages.Count; i++)
            {
                Passage passage = mine.Passages[i];
                if (passage.To < 0 || passage.Slope != 0 || leadsOn.Contains(passage.To)) continue;
                passage.HasChest = Roll() < 0.4f;
                mine.Passages[i] = passage;
            }
        }

        /// <summary>Adds a passage, some stairs or a hall, whatever fits. It may also run into another passage and end there.</summary>
        bool TryAdd(Mine mine, in Opening opening, out Passage passage)
        {
            float kind = Roll(), length = Roll();
            passage = new Passage { Start = opening.Start, Forward = opening.Forward, From = opening.From, Side = 1, Height = 3 };
            if (kind < 0.2f)
            {
                passage.Slope = kind < 0.13f ? -1 : 1;
                passage.Length = 8;
                passage.Height = StairsHeight;
            }
            else if (kind < 0.27f)
            {
                passage.Length = 9;
                passage.Side = 3;
                passage.Height = 4;
            }
            else passage.Length = 10 + (int)(length * (LongestPassage - 9));

            bool fits = Fits(mine, passage);
            if (!fits)
            {
                passage.Slope = 0;
                passage.Side = 1;
                passage.Height = 3;
                if (TryJoin(mine, ref passage)) return true;
                passage.Length = 7;
                if (!Fits(mine, passage)) return false;
            }
            passage.To = ++crossings;
            mine.Passages.Add(passage);
            return true;
        }

        /// <summary>Makes a passage just long enough to run into the next one at its height, which gives the mine ways around.</summary>
        bool TryJoin(Mine mine, ref Passage passage)
        {
            int nearest = LongestPassage + 1, joined = -1;
            for (int i = 0; i < mine.Passages.Count; i++)
            {
                Passage other = mine.Passages[i];
                if (other.Slope != 0 || other.Start.y != passage.Start.y || other.To == passage.From || other.From == passage.From) continue;
                BoxOf(other, out Vector3Int low, out Vector3Int high);
                Vector3Int start = passage.Start, forward = passage.Forward;
                bool ahead = forward.x != 0 ? start.z >= low.z && start.z <= high.z : start.x >= low.x && start.x <= high.x;
                int gap = forward.x > 0 ? low.x - start.x : forward.x < 0 ? start.x - high.x : forward.z > 0 ? low.z - start.z : start.z - high.z;
                if (!ahead || gap < 3 || gap >= nearest) continue;
                nearest = gap;
                joined = i;
            }
            if (joined < 0) return false;
            passage.Length = nearest;
            passage.To = -1;
            if (!Fits(mine, passage, joined)) return false;
            mine.Passages.Add(passage);
            return true;
        }

        /// <summary>Adds a passage and everything that goes on from its end, for worlds from before mines sprawled.</summary>
        void Branch(Mine mine, Vector3Int start, Vector3Int forward, int from, int depth)
        {
            bool stairs = depth > 0 && Roll() < 0.22f;
            var passage = new Passage
            {
                Start = start, Forward = forward, From = from, Side = 1, Height = stairs ? StairsHeight : 3,
                Slope = stairs ? -1 : 0, Length = stairs ? 8 : 10 + (int)(Roll() * 16f),
            };
            if (!Fits(mine, passage))
            {
                passage.Slope = 0;
                passage.Height = 3;
                passage.Length = 7;
                if (!Fits(mine, passage)) return;
            }
            passage.To = ++crossings;
            int index = mine.Passages.Count, branches = 0;
            mine.Passages.Add(passage);

            if (depth < OldBranches)
            {
                var right = new Vector3Int(forward.z, 0, -forward.x);
                float ahead = Roll(), toRight = Roll(), toLeft = Roll();
                int before = mine.Passages.Count;
                if (ahead < 0.55f) Branch(mine, passage.End + forward, forward, passage.To, depth + 1);
                if (toRight < 0.45f) Branch(mine, passage.End + right * 2, right, passage.To, depth + 1);
                if (toLeft < 0.45f) Branch(mine, passage.End - right * 2, -right, passage.To, depth + 1);
                branches = mine.Passages.Count - before;
            }
            if (branches > 0 || passage.Slope != 0) return;
            passage.HasChest = Roll() < 0.5f;
            mine.Passages[index] = passage;
        }

        /// <param name="joined">Number of the passage that it runs into, if any.</param>
        bool Fits(Mine mine, in Passage passage, int joined = -1)
        {
            Vector3Int end = passage.End;
            if (Vector3Int.Max(end, lowest) != end || Vector3Int.Min(end, highest) != end) return false;
            BoxOf(passage, out Vector3Int low, out Vector3Int high);
            for (int i = 0; i < mine.Passages.Count; i++)
            {
                Passage other = mine.Passages[i];
                if (i == joined || other.To == passage.From || other.From == passage.From) continue;
                BoxOf(other, out Vector3Int otherLow, out Vector3Int otherHigh);
                // One block of rock stays between them, and two above and below.
                if (low.x <= otherHigh.x + 1 && high.x >= otherLow.x - 1 && low.z <= otherHigh.z + 1 && high.z >= otherLow.z - 1
                    && low.y <= otherHigh.y + 2 && high.y >= otherLow.y - 2) return false;
            }
            if (mine.IsDeep) return true;
            // The land may drop away above it.
            for (int step = 0; step < passage.Length + 3; step += 3)
            {
                Vector3Int at = passage.At(Mathf.Min(step, passage.Length - 1));
                if (groundAt(at.x, at.z).Y < at.y + passage.Height + Cover) return false;
            }
            return true;
        }

        static void BoxOf(in Passage passage, out Vector3Int low, out Vector3Int high)
        {
            Vector3Int a = passage.Start, b = passage.End;
            var side = new Vector3Int(Mathf.Abs(passage.Forward.z), 0, Mathf.Abs(passage.Forward.x)) * passage.Side;
            low = Vector3Int.Min(a, b) - side;
            high = Vector3Int.Max(a, b) + side + Vector3Int.up * (passage.Height - 1);
        }

        // Building

        /// <summary>Digs the mines out of a chunk and puts in their wood and chests. Everything else must be there already.</summary>
        public void Build(Chunk chunk, int originX, int originZ)
        {
            var corner = new Vector3Int(originX, 0, originZ);
            foreach (Mine mine in near)
            {
                // One after the other, so no passage fills in what another one dug.
                foreach (Passage passage in mine.Passages)
                    if (mine.IsDeep && IsNear(passage, corner)) Seal(chunk, corner, passage);
                foreach (Passage passage in mine.Passages)
                    if (IsNear(passage, corner)) Dig(chunk, corner, passage);
                foreach (Passage passage in mine.Passages)
                    if (IsNear(passage, corner)) Furnish(chunk, corner, passage, mine.IsDeep);
            }
        }

        static bool IsNear(in Passage passage, Vector3Int corner)
        {
            BoxOf(passage, out Vector3Int low, out Vector3Int high);
            // The roof over the stairs reaches a bit further out.
            int around = passage.IsEntrance ? 2 : 1;
            return high.x + around >= corner.x && low.x - around < corner.x + Chunk.Size
                && high.z + around >= corner.z && low.z - around < corner.z + Chunk.Size;
        }

        /// <summary>Holds back lava with rock where a passage runs into it. Caves stay open.</summary>
        static void Seal(Chunk chunk, Vector3Int corner, in Passage passage)
        {
            var right = new Vector3Int(passage.Forward.z, 0, -passage.Forward.x);
            int around = passage.Side + 1;
            for (int step = -1; step <= passage.Length; step++)
            for (int side = -around; side <= around; side++)
            for (int up = -1; up <= passage.Height; up++)
            {
                Vector3Int at = passage.At(step) + right * side + Vector3Int.up * up - corner;
                if (IsInside(at) && chunk[at.x, at.y, at.z] == Blocks.Lava) Set(chunk, at, Blocks.Stone);
            }
        }

        static void Dig(Chunk chunk, Vector3Int corner, in Passage passage)
        {
            var right = new Vector3Int(passage.Forward.z, 0, -passage.Forward.x);
            for (int step = 0; step < passage.Length; step++)
            for (int side = -passage.Side; side <= passage.Side; side++)
            for (int up = 0; up < passage.Height; up++)
                Set(chunk, passage.At(step) + right * side + Vector3Int.up * up - corner, Blocks.Air);
        }

        void Furnish(Chunk chunk, Vector3Int corner, in Passage passage, bool deep)
        {
            var right = new Vector3Int(passage.Forward.z, 0, -passage.Forward.x);
            // Planks where it crosses a cave or a ravine.
            for (int step = 0; step < passage.Length; step++)
            for (int side = -passage.Side; side <= passage.Side; side++)
            {
                Vector3Int below = passage.At(step) + right * side + Vector3Int.down - corner;
                if (IsInside(below) && Blocks.Get(chunk[below.x, below.y, below.z]).IsOpen) Set(chunk, below, Blocks.Planks);
            }

            if (passage.HasChest) AddChest(chunk, passage.End, corner, deep);
            if (supports != null)
            {
                AddSupports(chunk, corner, passage, right);
                return;
            }
            if (passage.Side > 1)
            {
                // A room has a post near each corner.
                for (int i = 0; i < 4; i++)
                for (int up = 0; up < passage.Height; up++)
                    Set(chunk, passage.At(i < 2 ? 1 : passage.Length - 2) + right * (i % 2 == 0 ? 2 : -2) + Vector3Int.up * up - corner, Blocks.Log);
                return;
            }

            int last = passage.IsEntrance ? passage.Length - 5 : passage.Length - 1;
            for (int step = 2; step < last; step += 5)
            {
                Vector3Int foot = passage.At(step);
                // Some have fallen down.
                if (noise.Random01(foot.x, foot.y, foot.z, 111) < 0.15f) continue;
                for (int side = -1; side <= 1; side++)
                for (int up = side == 0 ? passage.Height - 1 : 0; up < passage.Height; up++)
                    Set(chunk, foot + right * side + Vector3Int.up * up - corner, up == passage.Height - 1 ? Blocks.Planks : Blocks.Log);
            }

            if (passage.IsEntrance) AddPorch(chunk, corner, passage, right);
        }

        /// <summary>Puts in chiselled supports. They only fill what was dug, so the rock around them stays whole.</summary>
        void AddSupports(Chunk chunk, Vector3Int corner, in Passage passage, Vector3Int right)
        {
            if (passage.Side > 1)
            {
                Place(chunk, passage.Start - corner, supports.Hall(passage.Forward, passage.Length));
                return;
            }

            int last = passage.IsEntrance ? passage.Length - 5 : passage.Length - 1;
            for (int step = 2; step < last; step += 5)
            {
                Vector3Int foot = passage.At(step);
                float pick = noise.Random01(foot.x, foot.y, foot.z, 114);
                MineSupports.Piece piece;
                if (noise.Random01(foot.x, foot.y, foot.z, 111) < 0.15f)
                {
                    // On stairs and next to a chest, one that fell down is gone.
                    if (passage.Slope != 0 || step + 3 >= passage.Length) continue;
                    piece = supports.Fallen(passage.Forward, pick < 0.5f ? 0 : 1);
                }
                else piece = passage.Slope != 0 ? supports.StairsFrame(passage.Forward) : supports.Frame(passage.Forward, (int)(pick * MineSupports.Variants));
                Place(chunk, foot - corner, piece);
            }

            if (passage.IsEntrance) AddCarvedPorch(chunk, corner, passage, right);
        }

        static void Place(Chunk chunk, Vector3Int at, MineSupports.Piece piece)
        {
            foreach (KeyValuePair<Vector3Int, CarvedBlock> cell in piece.Cells)
            {
                Vector3Int spot = at + cell.Key;
                if (IsOpen(chunk, spot)) chunk.SetCarved(spot.x, spot.y, spot.z, cell.Value);
            }
        }

        /// <summary>A pitched roof on braced posts where the stairs come out.</summary>
        void AddCarvedPorch(Chunk chunk, Vector3Int corner, in Passage passage, Vector3Int right)
        {
            Vector3Int end = passage.End - corner, forward = passage.Forward;
            // It has to show in the side of a cliff too, so its front makes room for itself.
            MineSupports.Piece porch = supports.Porch(forward);
            foreach (KeyValuePair<Vector3Int, CarvedBlock> cell in porch.Cells)
            {
                Vector3Int spot = end + cell.Key;
                bool front = Vector3Int.Scale(cell.Key, forward) == Vector3Int.zero;
                if (front && IsInside(spot) || IsOpen(chunk, spot)) chunk.SetCarved(spot.x, spot.y, spot.z, cell.Value);
            }

            for (int i = 0; i < 4; i++)
            {
                Vector3Int post = end + right * (i % 2 == 0 ? 2 : -2) - forward * (i < 2 ? 0 : 3) + Vector3Int.up * 2;
                if (!IsInside(post)) continue;
                // Down to the ground, wherever that is.
                int lowest = post.y;
                while (lowest > end.y - 6 && IsOpen(chunk, new Vector3Int(post.x, lowest - 1, post.z))) lowest--;
                for (int y = post.y; y >= lowest; y--)
                    if (i < 2 && y > end.y || IsOpen(chunk, new Vector3Int(post.x, y, post.z)))
                        chunk.SetCarved(post.x, y, post.z, supports.PorchPost(y == lowest));
            }
        }

        static bool IsOpen(Chunk chunk, Vector3Int at) => IsInside(at) && Blocks.Get(chunk[at.x, at.y, at.z]).IsOpen;

        /// <summary>A little roof on posts where the stairs come out, which can be seen from far away.</summary>
        static void AddPorch(Chunk chunk, Vector3Int corner, in Passage passage, Vector3Int right)
        {
            int roof = passage.End.y + 4;
            for (int step = passage.Length - 4; step < passage.Length; step++)
            for (int side = -2; side <= 2; side++)
            {
                Vector3Int at = passage.At(step) + right * side;
                bool post = (side == 2 || side == -2) && (step == passage.Length - 1 || step == passage.Length - 4);
                for (int y = at.y; post && y < roof; y++) Set(chunk, new Vector3Int(at.x, y, at.z) - corner, Blocks.Log);
                Set(chunk, new Vector3Int(at.x, roof, at.z) - corner, Blocks.Planks);
            }
        }

        void AddChest(Chunk chunk, Vector3Int spot, Vector3Int corner, bool deep)
        {
            Vector3Int at = spot - corner;
            if (!IsInside(at)) return;
            chunk[at.x, at.y, at.z] = Blocks.Chest;
            Inventory chest = chunk.GetContainer(at.x, at.y, at.z);
            float Luck(int roll) => noise.Random01(spot.x, spot.y * 16 + roll, spot.z, 112);
            void Add(int roll, float chance, ushort id, int fewest, int most)
            {
                if (Luck(roll * 3) >= chance) return;
                int slot = (int)(Luck(roll * 3 + 1) * chest.Size);
                while (!chest[slot].IsEmpty) slot = (slot + 1) % chest.Size;
                chest.Set(slot, new ItemStack(id, fewest + (int)(Luck(roll * 3 + 2) * (most - fewest + 1))));
            }
            // Digging that far is worth it.
            Add(0, 1f, Blocks.CoalOre, deep ? 8 : 3, deep ? 24 : 12);
            Add(1, deep ? 1f : 0.8f, Blocks.IronIngot, deep ? 6 : 1, deep ? 16 : 5);
            Add(2, 0.5f, Blocks.Planks, 4, 16);
            Add(3, deep ? 0.5f : 0.25f, Blocks.IronPickaxe, 1, 1);
            Add(4, deep ? 0.35f : 0.15f, Blocks.IronChisel, 1, 1);
        }

        static bool IsInside(Vector3Int at) => ((at.x | at.z) & ~Chunk.Mask) == 0;

        static void Set(Chunk chunk, Vector3Int at, ushort id)
        {
            if (IsInside(at)) chunk[at.x, at.y, at.z] = id;
        }
    }
}
