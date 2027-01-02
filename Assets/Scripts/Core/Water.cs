using System;
using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// Moves the water of a world. Every block of water holds an amount, and none is made or lost when it flows: what
    /// runs into one place is taken off the top of the body of water it came from. Water that hangs in the air falls.
    /// The rest forms pools, which even out until their whole surface is level, also through tunnels and up shafts.
    /// Only water near a change is worked on.
    /// </summary>
    public sealed class Water
    {
        /// <summary>The most that fits into a block.</summary>
        public const int Full = 240;
        /// <summary>What the top of a lake holds, so its surface lies a bit below the shore.</summary>
        public const int Still = Full * 14 / 16;

        const float StepSeconds = 0.1f;
        const int FallsPerStep = 2;
        /// <summary>The least that runs on over flat ground, and over an edge. Any less stays where it is.</summary>
        const int LeastToSpread = 32, LeastToSpill = 12;
        /// <summary>The least and most that runs into one place in a step.</summary>
        const int SlowestFill = 8, FastestFill = 200;
        /// <summary>How many blocks of water a pool moves in a step. Big ones have more force.</summary>
        const int LeastMoved = 8, MostMoved = 64, ColumnsPerMoved = 16;
        /// <summary>Of a pool only the nearest of this many columns count. Once more than the second were looked at, the rest waits.</summary>
        const int MostColumns = 40000, ColumnsPerStep = 60000;
        /// <summary>Puddles lose a little every this many steps.</summary>
        const int StepsToDry = 3;
        const int LightsPerTick = 60;
        const int PushRounds = 4;

        /// <summary>Water on top of each other in one column, full up to the top one.</summary>
        struct Run
        {
            public int X, Z, Bottom, Top, Amount;
            /// <summary>How much of the amount can be taken. A bit stays where a stream comes down, so that doesn't break off.</summary>
            public int Spare;
            public int Head => Top * Full + Amount;
        }

        /// <summary>A place that a pool can run into.</summary>
        struct Target
        {
            public Vector3Int Place;
            public int Amount, Most;
            public int Head => Place.y * Full + Amount;
        }

        /// <summary>A chunk, with marks for what was already looked at in this step.</summary>
        sealed class Area
        {
            const int Words = Chunk.Height / 64;

            public Vector2Int Coord;
            public Chunk Blocks;
            /// <summary>One bit for this chunk and each around it that has to be drawn again. None if nothing flowed here.</summary>
            public int Redraw;
            /// <summary>How many places here the light still has to hear about.</summary>
            public int Unlit;
            // Only chunks where water moves need these.
            ulong[] runs, targets;
            int step;

            public void Prepare(int now)
            {
                if (step == now) return;
                step = now;
                if (runs != null) Array.Clear(runs, 0, runs.Length);
                if (targets != null) Array.Clear(targets, 0, targets.Length);
            }

            public bool MarkRun(int column, int y) => Mark(ref runs, column, y);
            public bool MarkTarget(int column, int y) => Mark(ref targets, column, y);

            /// <summary>Two pools may run into the same place.</summary>
            public void UnmarkTarget(int column, int y)
            {
                if (targets != null) targets[column * Words + (y >> 6)] &= ~(1UL << (y & 63));
            }

            static bool Mark(ref ulong[] marks, int column, int y)
            {
                marks ??= new ulong[Words << 8];
                int word = column * Words + (y >> 6);
                ulong bit = 1UL << (y & 63);
                if ((marks[word] & bit) != 0) return false;
                marks[word] |= bit;
                return true;
            }
        }

        readonly VoxelWorld world;
        readonly Dictionary<Vector2Int, Area> areas = new Dictionary<Vector2Int, Area>();
        Area last;

        // Water that may have to move.
        HashSet<Vector3Int> active = new HashSet<Vector3Int>(), before = new HashSet<Vector3Int>();
        readonly List<Vector3Int> falling = new List<Vector3Int>();
        readonly HashSet<Vector3Int> moved = new HashSet<Vector3Int>();
        readonly List<Vector3Int> seeds = new List<Vector3Int>();
        // Puddles that are drying up.
        readonly HashSet<Vector3Int> puddles = new HashSet<Vector3Int>();
        readonly List<Vector3Int> dried = new List<Vector3Int>();

        // The pool that is being worked on.
        readonly List<Run> runs = new List<Run>();
        readonly List<Target> targets = new List<Target>();

        // What others have to hear about: places for the light, and chunks for the view and the save.
        readonly Queue<Vector3Int> lights = new Queue<Vector3Int>();
        readonly List<Area> touched = new List<Area>();
        readonly HashSet<Vector2Int> changed = new HashSet<Vector2Int>();
        float wait;
        int step, steps, looked;

        /// <summary>Raised when the water of a chunk has to be drawn again.</summary>
        public event Action<Vector2Int> Changed;

        /// <summary>True while any water is still moving.</summary>
        public bool IsMoving => active.Count > 0 || puddles.Count > 0;

        internal Water(VoxelWorld world) => this.world = world;

        /// <summary>The amount of water at a place, from 0 to <see cref="Full"/>.</summary>
        public int AmountAt(Vector3Int p) => p.y >= 0 && p.y < Chunk.Height && TryFind(p.x, p.z, out Area area) ? AmountAt(area, IndexOf(p)) : 0;

        /// <summary>True if there is water right beside or above a place, so it runs in once that is open.</summary>
        public bool RunsInto(Vector3Int p)
        {
            for (int side = 0; side < 6; side++)
                if (side != 1 && AmountAt(p + ChunkMesher.Directions[side]) > 0) return true;
            return false;
        }

        static int AmountAt(Area area, int index) => area.Blocks.At(index) == Blocks.Water ? area.Blocks.WaterAt(index) : 0;

        static int IndexOf(Vector3Int p) => (p.y << 8) | ColumnOf(p.x, p.z);
        static int ColumnOf(int x, int z) => ((z & Chunk.Mask) << 4) | (x & Chunk.Mask);

        /// <summary>Returns false for chunks that aren't there yet. To water, those are a wall.</summary>
        bool TryFind(int x, int z, out Area area)
        {
            Vector2Int coord = VoxelWorld.ChunkOf(x, z);
            if (last == null || coord != last.Coord)
            {
                if (!areas.TryGetValue(coord, out Area found))
                {
                    area = null;
                    return false;
                }
                last = found;
            }
            area = last;
            area.Prepare(step);
            return true;
        }

        // Starting

        /// <summary>Takes in a new chunk and starts whatever water in it, or next to it, can't stay as it is.</summary>
        internal void Add(Vector2Int coord, Chunk chunk)
        {
            var area = new Area { Coord = coord, Blocks = chunk };
            areas.Add(coord, area);
            chunk.FillWater();
            Vector3Int corner = new Vector3Int(coord.x * Chunk.Size, 0, coord.y * Chunk.Size);
            if (chunk.WaterCount > 0)
                for (int column = 0; column < 256; column++) StartColumn(area, corner.x + (column & Chunk.Mask), corner.z + (column >> 4));
            for (int side = 2; side < 6; side++)
            {
                Vector3Int way = ChunkMesher.Directions[side];
                if (!areas.TryGetValue(coord + new Vector2Int(way.x, way.z), out Area next) || next.Blocks.WaterCount == 0) continue;
                for (int i = 0; i < Chunk.Size; i++)
                {
                    int x = way.x == 0 ? i : way.x > 0 ? Chunk.Size : -1, z = way.z == 0 ? i : way.z > 0 ? Chunk.Size : -1;
                    StartColumn(next, corner.x + x, corner.z + z);
                }
            }
        }

        /// <summary>False while the light around a chunk doesn't fit its water yet.</summary>
        internal bool CanRemove(Vector2Int coord) => areas[coord].Unlit == 0;

        /// <summary>Forgets a chunk. Water that was still moving there goes on when the chunk comes back.</summary>
        internal void Remove(Vector2Int coord)
        {
            areas.Remove(coord);
            last = null;
        }

        void StartColumn(Area area, int x, int z)
        {
            int column = ColumnOf(x, z);
            for (int y = area.Blocks.Layers - 1; y >= 0; y--)
                if (area.Blocks.At((y << 8) | column) == Blocks.Water && !IsSettled(area, new Vector3Int(x, y, z))) active.Add(new Vector3Int(x, y, z));
        }

        bool IsSettled(Area area, Vector3Int p)
        {
            int index = IndexOf(p), amount = area.Blocks.WaterAt(index);
            if (p.y > 0 && HasRoom(area, index - 256)) return false;
            bool covered = p.y + 1 < Chunk.Height && area.Blocks.At(index + 256) == Blocks.Water;
            // A puddle that was drying up.
            if (!covered && amount < LeastToSpread && (p.y == 0 || area.Blocks.At(index - 256) != Blocks.Water)) return false;
            for (int side = 2; side < 6; side++)
            {
                Vector3Int next = p + ChunkMesher.Directions[side];
                if (!TryFind(next.x, next.z, out Area beside)) continue;
                int there = IndexOf(next);
                ushort id = beside.Blocks.At(there);
                if (IsOpen(id) && (covered || amount >= LeastToEnter(beside, there))) return false;
                if (id == Blocks.Water && beside.Blocks.WaterAt(there) < amount - 1) return false;
            }
            return true;
        }

        /// <summary>Water washes torches and plants away.</summary>
        static bool IsOpen(ushort id) => id == Blocks.Air || id == Blocks.Torch || Blocks.Get(id).IsPlant;

        static bool HasRoom(Area area, int index)
        {
            ushort id = area.Blocks.At(index);
            return IsOpen(id) || id == Blocks.Water && area.Blocks.WaterAt(index) < Full;
        }

        /// <summary>How much water there has to be next to an open place to run into it.</summary>
        static int LeastToEnter(Area area, int index) => index >= 256 && HasRoom(area, index - 256) ? LeastToSpill : LeastToSpread;

        /// <summary>Lets the water at and around a place move if it can.</summary>
        internal void Wake(Vector3Int p)
        {
            if (AmountAt(p) > 0) active.Add(p);
            foreach (Vector3Int side in ChunkMesher.Directions)
                if (AmountAt(p + side) > 0) active.Add(p + side);
        }

        /// <summary>Fills a place with water, as if it had always been there.</summary>
        internal void Place(Vector3Int p)
        {
            Set(p, AmountAt(p + Vector3Int.up) > 0 ? Full : Still);
            if (AmountAt(p + Vector3Int.down) > 0) Set(p + Vector3Int.down, Full);
            Wake(p);
        }

        /// <summary>Puts water that was pushed out of a place into what is next to it, which rises.</summary>
        internal void Push(Vector3Int p, int amount)
        {
            foreach (Vector3Int side in ChunkMesher.Directions)
            {
                Vector3Int next = p + side;
                // Once the surface is full there is room on top of it.
                for (int i = 0; i < PushRounds && amount > 0; i++)
                {
                    step++;
                    if (!FindPool(next)) break;
                    Limit(Full);
                    int placed = Mathf.Min(amount, Room(int.MaxValue));
                    if (placed == 0) break;
                    Fill(placed, 0, Chunk.Height * Full);
                    amount -= placed;
                    active.Add(next);
                }
            }
            Tell();
        }

        // Moving

        /// <summary>Lets time pass. Everything that flows does so in steps.</summary>
        public void Tick(float seconds)
        {
            for (int i = 0; i < LightsPerTick && lights.Count > 0; i++)
            {
                Vector3Int p = lights.Dequeue();
                if (TryFind(p.x, p.z, out Area area)) area.Unlit--;
                world.Light.Update(p);
            }

            wait += seconds;
            if (wait < StepSeconds) return;
            // After a hitch it goes on from there instead of catching up.
            wait = Mathf.Min(wait - StepSeconds, StepSeconds);
            step++;
            looked = 0;
            if (active.Count > 0) Flow();
            if (++steps % StepsToDry == 0 && puddles.Count > 0) Dry();
            Tell();
        }

        void Tell()
        {
            if (touched.Count == 0) return;
            foreach (Area area in touched)
            {
                world.MarkUnsaved(area.Coord);
                for (int i = 0; i < 9; i++)
                    if ((area.Redraw & (1 << i)) != 0) changed.Add(area.Coord + new Vector2Int(i % 3 - 1, i / 3 - 1));
                area.Redraw = 0;
            }
            touched.Clear();
            foreach (Vector2Int coord in changed) Changed?.Invoke(coord);
            changed.Clear();
        }

        void Flow()
        {
            (before, active) = (active, before);
            active.Clear();
            falling.Clear();
            seeds.Clear();
            foreach (Vector3Int p in before)
                if (AmountAt(p) > 0) (IsHeld(p) ? seeds : falling).Add(p);

            for (int i = 0; i < FallsPerStep && falling.Count > 0; i++) Fall();
            foreach (Vector3Int p in falling) active.Add(p);

            foreach (Vector3Int seed in seeds)
            {
                // The rest has its turn in the next step.
                if (looked > ColumnsPerStep) active.Add(seed);
                else if (FindPool(seed)) Level(seed);
            }
        }

        /// <summary>True if the water at a place, and all below it, has something to rest on.</summary>
        bool IsHeld(Vector3Int p) => TryFind(p.x, p.z, out Area area) && IsHeld(area, IndexOf(p), out _);

        static bool IsHeld(Area area, int index, out int bottom)
        {
            while (index >= 256 && area.Blocks.At(index - 256) == Blocks.Water && area.Blocks.WaterAt(index - 256) == Full) index -= 256;
            bottom = index >> 8;
            return index < 256 || !HasRoom(area, index - 256);
        }

        /// <summary>Moves everything that hangs in the air down by a block.</summary>
        void Fall()
        {
            // The lowest first, so each makes room for the next.
            falling.Sort((a, b) => a.y.CompareTo(b.y));
            moved.Clear();
            foreach (Vector3Int p in falling)
            {
                int amount = AmountAt(p);
                if (amount == 0) continue;
                if (IsHeld(p))
                {
                    seeds.Add(p);
                    continue;
                }
                Vector3Int below = p + Vector3Int.down;
                moved.Add(p);
                moved.Add(below);
                int there = AmountAt(below);
                // Some of it lags behind, so a stream doesn't break up into drops.
                int part = Mathf.Min(amount > LeastToSpill ? amount - amount / 3 : amount, Full - there);
                if (part == 0) continue;
                Set(p, amount - part);
                Set(below, there + part);
                for (int side = 0; side < 6; side++)
                {
                    Vector3Int next = p + ChunkMesher.Directions[side];
                    if (side == 1 || AmountAt(next) == 0) continue;
                    if (side == 0) moved.Add(next);
                    else if (IsHeld(next)) seeds.Add(next);
                }
            }
            falling.Clear();
            falling.AddRange(moved);
        }

        /// <summary>Finds all water that is joined to a place, and every open place it could run into. Returns false if that was done already.</summary>
        bool FindPool(Vector3Int seed)
        {
            runs.Clear();
            foreach (Target target in targets)
                if (TryFind(target.Place.x, target.Place.z, out Area old)) old.UnmarkTarget(ColumnOf(target.Place.x, target.Place.z), target.Place.y);
            targets.Clear();
            if (!TryFind(seed.x, seed.z, out Area area) || area.Blocks.At(IndexOf(seed)) != Blocks.Water || !IsHeld(area, IndexOf(seed), out int bottom)) return false;
            if (!AddRun(area, seed.x, seed.z, bottom, out _)) return false;
            for (int i = 0; i < runs.Count && runs.Count < MostColumns; i++) LookAround(runs[i]);
            looked += runs.Count;
            return true;
        }

        bool AddRun(Area area, int x, int z, int bottom, out int top)
        {
            int column = ColumnOf(x, z);
            top = bottom;
            while (top + 1 < Chunk.Height && area.Blocks.WaterAt((top << 8) | column) == Full && area.Blocks.At(((top + 1) << 8) | column) == Blocks.Water) top++;
            if (!area.MarkRun(column, bottom)) return false;
            int amount = area.Blocks.WaterAt((top << 8) | column);
            bool isHit = amount < Full && top + 1 < Chunk.Height && area.Blocks.At(((top + 1) << 8) | column) == Blocks.Water;
            runs.Add(new Run { X = x, Z = z, Bottom = bottom, Top = top, Amount = amount, Spare = isHit ? Mathf.Max(0, amount - LeastToSpill) : amount });
            if (amount < Full) targets.Add(new Target { Place = new Vector3Int(x, top, z), Amount = amount });
            else if (top + 1 < Chunk.Height && IsOpen(area.Blocks.At(((top + 1) << 8) | column)) && area.MarkTarget(column, top + 1))
                targets.Add(new Target { Place = new Vector3Int(x, top + 1, z) });
            return true;
        }

        void LookAround(Run run)
        {
            if (!TryFind(run.X, run.Z, out Area own)) return;
            for (int side = 2; side < 6; side++)
            {
                int dx = side == 2 ? 1 : side == 3 ? -1 : 0, dz = side == 4 ? 1 : side == 5 ? -1 : 0;
                int x = run.X + dx, z = run.Z + dz;
                Area area = own;
                bool isNextDoor = (((run.X & Chunk.Mask) + dx | (run.Z & Chunk.Mask) + dz) & ~Chunk.Mask) != 0;
                if (isNextDoor && !TryFind(x, z, out area)) continue;
                int column = ColumnOf(x, z);
                for (int y = run.Bottom; y <= run.Top; y++)
                {
                    int index = (y << 8) | column;
                    ushort id = area.Blocks.At(index);
                    int amount = 0;
                    if (id == Blocks.Water)
                    {
                        if (IsHeld(area, index, out int bottom))
                        {
                            AddRun(area, x, z, bottom, out int top);
                            y = top;
                            continue;
                        }
                        amount = area.Blocks.WaterAt(index);
                        if (amount == Full) continue;
                    }
                    else if (!IsOpen(id) || y == run.Top && run.Amount < LeastToEnter(area, index)) continue;
                    if (area.MarkTarget(column, y)) targets.Add(new Target { Place = new Vector3Int(x, y, z), Amount = amount });
                }
            }
        }

        /// <summary>Moves water of the pool from where it stands highest to where it is lowest.</summary>
        void Level(Vector3Int seed)
        {
            int highest = 0, lowest = int.MaxValue;
            foreach (Run run in runs) highest = Mathf.Max(highest, run.Head);
            foreach (Target target in targets) lowest = Mathf.Min(lowest, target.Head);
            // The deeper it lies below the surface, the faster a place fills.
            for (int i = 0; i < targets.Count; i++)
            {
                Target target = targets[i];
                target.Most = Mathf.Min(Full - target.Amount, Mathf.Clamp((highest - target.Head) / 2, SlowestFill, FastestFill));
                targets[i] = target;
            }

            // The highest level at which the water above it is enough to fill everything below it.
            int low = Mathf.Min(lowest, highest), high = highest;
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                if (Room(middle) <= Above(middle)) low = middle;
                else high = middle - 1;
            }
            // Or what stands above the next level, if that is more. Otherwise a thin column would never sink into a wide pool.
            int amount = Mathf.Max(Room(low), Above(low + 1));
            amount = Mathf.Min(amount, Mathf.Clamp(runs.Count / ColumnsPerMoved, LeastMoved, MostMoved) * Full);
            FindPuddle(isStill: amount == 0);
            if (amount == 0) return;
            Fill(amount, lowest, low + 1);
            Take(amount, low, highest);
            active.Add(seed);
        }

        void Limit(int most)
        {
            for (int i = 0; i < targets.Count; i++)
            {
                Target target = targets[i];
                target.Most = Mathf.Min(Full - target.Amount, most);
                targets[i] = target;
            }
        }

        /// <summary>How much fits into the targets before they reach a level.</summary>
        int Room(int level)
        {
            long sum = 0;
            foreach (Target target in targets) sum += RoomIn(target, level);
            return (int)Math.Min(sum, int.MaxValue);
        }

        static int RoomIn(Target target, int level) => Mathf.Clamp(level - target.Head, 0, target.Most);

        /// <summary>How much water stands above a level, in the top block of each column.</summary>
        int Above(int level)
        {
            long sum = 0;
            foreach (Run run in runs) sum += AboveIn(run, level);
            return (int)Math.Min(sum, int.MaxValue);
        }

        static int AboveIn(Run run, int level) => Mathf.Clamp(run.Head - level, 0, run.Spare);

        /// <summary>Puts water into the lowest targets, which reach a level between the two given then.</summary>
        void Fill(int amount, int low, int high)
        {
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                if (Room(middle) <= amount) low = middle;
                else high = middle - 1;
            }
            int left = amount - Room(low);
            foreach (Target target in targets)
            {
                int part = RoomIn(target, low);
                if (left > 0 && RoomIn(target, low + 1) > part)
                {
                    part++;
                    left--;
                }
                if (part == 0) continue;
                Set(target.Place, target.Amount + part);
                if (!IsHeld(target.Place)) active.Add(target.Place);
            }
        }

        /// <summary>Takes water off the highest places, which sink to a level between the two given then.</summary>
        void Take(int amount, int low, int high)
        {
            while (low < high)
            {
                int middle = (low + high) / 2;
                if (Above(middle) <= amount) high = middle;
                else low = middle + 1;
            }
            int left = amount - Above(low);
            foreach (Run run in runs)
            {
                int part = AboveIn(run, low);
                if (left > 0 && AboveIn(run, low - 1) > part)
                {
                    part++;
                    left--;
                }
                if (part == 0) continue;
                var place = new Vector3Int(run.X, run.Top, run.Z);
                Set(place, run.Amount - part);
                // The pool may fall into parts here, and each goes on by itself.
                if (part == run.Amount) Wake(place);
            }
        }

        /// <summary>Changes the amount at a place. Where it would touch lava, that and the water turn to stone.</summary>
        void Set(Vector3Int p, int amount)
        {
            if (!TryFind(p.x, p.z, out Area area)) return;
            int index = IndexOf(p);
            ushort before = area.Blocks.At(index);
            if (before != Blocks.Water)
            {
                if (TouchesLava(p))
                {
                    world.SetBlock(p, Blocks.Stone);
                    return;
                }
                if (before != Blocks.Air) world.SetBlock(p, Blocks.Air);
                if (before == Blocks.Torch)
                {
                    world.Drops.Add(new ItemStack(Blocks.Torch, 1), p + new Vector3(0.5f, 0.3f, 0.5f), Vector3.zero);
                }
            }
            area.Blocks.SetWater(p.x & Chunk.Mask, p.y, p.z & Chunk.Mask, amount);
            if (before != Blocks.Water || amount == 0)
            {
                lights.Enqueue(p);
                area.Unlit++;
            }

            // The surface slopes towards what is beside it, also in the next chunk.
            if (area.Redraw == 0) touched.Add(area);
            int x = p.x & Chunk.Mask, z = p.z & Chunk.Mask;
            int across = x == 0 ? 0b011 : x == Chunk.Mask ? 0b110 : 0b010;
            area.Redraw |= across << 3;
            if (z == 0) area.Redraw |= across;
            if (z == Chunk.Mask) area.Redraw |= across << 6;
        }

        bool TouchesLava(Vector3Int p)
        {
            foreach (Vector3Int side in ChunkMesher.Directions)
            {
                Vector3Int next = p + side;
                if (next.y >= 0 && next.y < Chunk.Height && TryFind(next.x, next.z, out Area area) && area.Blocks.At(IndexOf(next)) == Blocks.Lava) return true;
            }
            return false;
        }

        // Puddles

        /// <summary>Water that came to rest too thin to run anywhere starts to dry up.</summary>
        void FindPuddle(bool isStill)
        {
            if (!isStill && puddles.Count == 0) return;
            bool isThin = isStill;
            for (int i = 0; i < runs.Count && isThin; i++) isThin = runs[i].Top == runs[i].Bottom && runs[i].Amount < LeastToSpread;
            if (!isThin && puddles.Count == 0) return;
            foreach (Run run in runs)
            {
                var place = new Vector3Int(run.X, run.Top, run.Z);
                if (isThin) puddles.Add(place);
                else puddles.Remove(place);
            }
        }

        void Dry()
        {
            dried.Clear();
            dried.AddRange(puddles);
            foreach (Vector3Int p in dried)
            {
                int amount = AmountAt(p);
                // More water came, or it is gone.
                bool isPuddle = amount > 0 && amount < LeastToSpread && AmountAt(p + Vector3Int.up) == 0;
                if (isPuddle) Set(p, amount - 1);
                else puddles.Remove(p);
            }
        }
    }
}
