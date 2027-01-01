using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// Old mines: stairs down from the surface to a room, and passages branching off from there, held up by wooden
    /// frames. Some of the dead ends have a chest.
    /// </summary>
    public sealed class Mineshafts
    {
        /// <summary>There is one mine at most in each square this big.</summary>
        public const int Cell = 160;
        // How far a mine gets from its middle.
        const int Reach = 72;
        // A mine's trees have to stay this far from a chunk to matter to it.
        const int Margin = 8;
        const int MostBranches = 5;
        const int Attempts = 20;
        const int LowestFloor = Caves.HighestLake + 6;
        /// <summary>How much ground there is at least on top of a passage.</summary>
        const int Cover = 8;
        const int StairsHeight = 4;

        /// <summary>The top of the land in one column.</summary>
        public struct Ground
        {
            /// <summary>Y of the highest solid block.</summary>
            public int Y;
            public bool NearWater;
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
            /// <summary>Numbers of the crossings at both ends. Passages may only touch at one of those.</summary>
            public int From, To;
            public bool IsEntrance, HasChest;

            public Vector3Int At(int step) => Start + Forward * step + Vector3Int.up * (Slope * step);
            public Vector3Int End => At(Length - 1);
        }

        sealed class Mine
        {
            public readonly List<Passage> Passages = new List<Passage>();
        }

        readonly SeedNoise noise;
        readonly System.Func<int, int, Ground> groundAt;
        readonly Dictionary<Vector2Int, Mine> mines = new Dictionary<Vector2Int, Mine>();
        readonly List<Mine> near = new List<Mine>();
        // The mine being laid out.
        Vector2Int cell;
        int rolls, crossings;
        Vector3Int middle;

        public Mineshafts(int seed, System.Func<int, int, Ground> groundAt)
        {
            noise = new SeedNoise(seed);
            this.groundAt = groundAt;
        }

        /// <summary>Gets the mines around a chunk ready. Call this before anything else for that chunk.</summary>
        public void Find(int originX, int originZ)
        {
            near.Clear();
            int reach = Reach + Margin;
            for (int z = CellOf(originZ - reach); z <= CellOf(originZ + Chunk.Size + reach); z++)
            for (int x = CellOf(originX - reach); x <= CellOf(originX + Chunk.Size + reach); x++)
            {
                var key = new Vector2Int(x, z);
                if (!mines.TryGetValue(key, out Mine mine)) mines.Add(key, mine = LayOut(key));
                if (mine.Passages.Count > 0) near.Add(mine);
            }
        }

        static int CellOf(int position) => Mathf.FloorToInt(position / (float)Cell);

        /// <summary>The foot of the stairs' last step at the surface, for the mine in a cell. Null if it has none.</summary>
        public Vector3Int? EntranceOf(Vector2Int key)
        {
            if (!mines.TryGetValue(key, out Mine mine)) mines.Add(key, mine = LayOut(key));
            foreach (Passage passage in mine.Passages)
                if (passage.IsEntrance) return passage.End;
            return null;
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

        // Layout

        float Roll() => noise.Random01(cell.x, rolls++, cell.y, 110);

        Mine LayOut(Vector2Int key)
        {
            var mine = new Mine();
            cell = key;
            rolls = crossings = 0;
            // There is always one near the start.
            if (Roll() > 0.65f && key != Vector2Int.zero) return mine;

            int entrance = -1;
            Passage stairs = default;
            // Water and cliffs can be in the way, so it tries other spots until stairs fit somewhere.
            for (int attempt = 0; attempt < Attempts && entrance < 0; attempt++)
            {
                PickMiddle(key);
                int turn = (int)(Roll() * 4f);
                for (int i = 0; i < 4 && entrance < 0; i++)
                    if (TryEntrance(DirectionOf(turn + i), out stairs)) entrance = (turn + i) % 4;
            }

            mine.Passages.Add(new Passage { Start = middle + Vector3Int.left * 3, Forward = Vector3Int.right, Length = 7, Side = 3, Height = 4 });
            if (entrance >= 0) mine.Passages.Add(stairs);
            for (int i = 0; i < 4; i++)
                if (i != entrance) Branch(mine, middle + DirectionOf(i) * 4, DirectionOf(i), 0, 0);
            return mine;
        }

        void PickMiddle(Vector2Int key)
        {
            int x = Mathf.FloorToInt((key.x + 0.3f + Roll() * 0.4f) * Cell), z = Mathf.FloorToInt((key.y + 0.3f + Roll() * 0.4f) * Cell);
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
            for (int step = 0; step < Reach - 8; step++)
            {
                Vector3Int at = stairs.At(step);
                Ground ground = groundAt(at.x, at.z);
                // Deep below a lake is fine.
                if (ground.NearWater && at.y + StairsHeight + Cover > ground.Y) return false;
                if (at.y <= ground.Y) continue;
                stairs.Length = step;
                return step > 8 && at.y <= ground.Y + 2;
            }
            return false;
        }

        /// <summary>Adds a passage and everything that goes on from its end.</summary>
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

            if (depth < MostBranches)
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

        bool Fits(Mine mine, in Passage passage)
        {
            Vector3Int end = passage.End;
            if (end.y < LowestFloor) return false;
            if (Mathf.Max(Mathf.Abs(end.x - middle.x), Mathf.Abs(end.z - middle.z)) > Reach - 4) return false;
            BoxOf(passage, out Vector3Int low, out Vector3Int high);
            foreach (Passage other in mine.Passages)
            {
                if (other.To == passage.From || other.From == passage.From) continue;
                BoxOf(other, out Vector3Int otherLow, out Vector3Int otherHigh);
                // One block of rock stays between them, and two above and below.
                if (low.x <= otherHigh.x + 1 && high.x >= otherLow.x - 1 && low.z <= otherHigh.z + 1 && high.z >= otherLow.z - 1
                    && low.y <= otherHigh.y + 2 && high.y >= otherLow.y - 2) return false;
            }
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
                    if (IsNear(passage, corner)) Dig(chunk, corner, passage);
                foreach (Passage passage in mine.Passages)
                    if (IsNear(passage, corner)) Furnish(chunk, corner, passage);
            }
        }

        static bool IsNear(in Passage passage, Vector3Int corner)
        {
            BoxOf(passage, out Vector3Int low, out Vector3Int high);
            return high.x + 1 >= corner.x && low.x - 1 < corner.x + Chunk.Size && high.z + 1 >= corner.z && low.z - 1 < corner.z + Chunk.Size;
        }

        static void Dig(Chunk chunk, Vector3Int corner, in Passage passage)
        {
            var right = new Vector3Int(passage.Forward.z, 0, -passage.Forward.x);
            for (int step = 0; step < passage.Length; step++)
            for (int side = -passage.Side; side <= passage.Side; side++)
            for (int up = 0; up < passage.Height; up++)
                Set(chunk, passage.At(step) + right * side + Vector3Int.up * up - corner, Blocks.Air);
        }

        void Furnish(Chunk chunk, Vector3Int corner, in Passage passage)
        {
            var right = new Vector3Int(passage.Forward.z, 0, -passage.Forward.x);
            // Planks where it crosses a cave.
            for (int step = 0; step < passage.Length; step++)
            for (int side = -passage.Side; side <= passage.Side; side++)
            {
                Vector3Int below = passage.At(step) + right * side + Vector3Int.down - corner;
                if (IsInside(below) && Blocks.Get(chunk[below.x, below.y, below.z]).IsOpen) Set(chunk, below, Blocks.Planks);
            }

            if (passage.Side > 1)
            {
                // The room has a post near each corner.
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
            if (passage.HasChest) AddChest(chunk, passage.End, corner);
        }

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

        void AddChest(Chunk chunk, Vector3Int spot, Vector3Int corner)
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
            Add(0, 1f, Blocks.CoalOre, 3, 12);
            Add(1, 0.8f, Blocks.Iron, 1, 5);
            Add(2, 0.5f, Blocks.Planks, 4, 16);
            Add(3, 0.25f, Blocks.IronPickaxe, 1, 1);
            Add(4, 0.15f, Blocks.IronChisel, 1, 1);
        }

        static bool IsInside(Vector3Int at) => ((at.x | at.z) & ~Chunk.Mask) == 0;

        static void Set(Chunk chunk, Vector3Int at, ushort id)
        {
            if (IsInside(at)) chunk[at.x, at.y, at.z] = id;
        }
    }
}
