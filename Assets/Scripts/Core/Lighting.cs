using System;
using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// How bright every place in the world is, from 0 to 15. There are two kinds of light: daylight falls from the sky at
    /// 15 as far down as nothing is in its way, and blocks such as torches and lava shine by themselves. Both get one
    /// weaker with every block they go on from there. None of it is saved, because it follows from the blocks.
    /// </summary>
    public sealed class Lighting
    {
        /// <summary>The brightest there is.</summary>
        public const int Full = 15;
        /// <summary>The colour for things in broad daylight. See <see cref="ColorOf"/>.</summary>
        public static readonly Color32 Daylight = new Color32(255, 0, 0, 0);
        /// <summary>The colour for things that shine by themselves.</summary>
        public static readonly Color32 Shining = new Color32(255, 255, 0, 255);

        const int Columns = Chunk.Size * Chunk.Size, SectionLayers = 16;

        /// <summary>The light in one chunk.</summary>
        sealed class Area
        {
            public Vector2Int Coord;
            public Chunk Blocks;
            /// <summary>The chunks next to it that have light too: right, left, forward and back.</summary>
            public readonly Area[] Next = new Area[4];
            /// <summary>For each column the lowest place that sees the sky. From there up it is full daylight.</summary>
            public readonly int[] Open = new int[Columns];
            // Daylight in the lower half of each number, the light of blocks in the upper half. Most of the ground is
            // dark, and dark sections stay null.
            readonly byte[][] sections = new byte[Chunk.Height / SectionLayers][];

            public int Get(int index, int shift)
            {
                if (shift == Sky && index >> 8 >= Open[index & 255]) return Full;
                byte[] section = sections[index >> 12];
                return section == null ? 0 : (section[index & 4095] >> shift) & 15;
            }

            /// <summary>Both kinds at once.</summary>
            public int GetBoth(int index)
            {
                byte[] section = sections[index >> 12];
                int level = section == null ? 0 : section[index & 4095];
                return index >> 8 >= Open[index & 255] ? level | Full : level;
            }

            public void Set(int index, int shift, int level)
            {
                byte[] section = sections[index >> 12];
                if (section == null)
                {
                    if (level == 0) return;
                    section = sections[index >> 12] = new byte[Columns * SectionLayers];
                }
                section[index & 4095] = (byte)(section[index & 4095] & ~(15 << shift) | level << shift);
            }

            public bool IsDark(int y) => sections[y / SectionLayers] == null;
        }

        // Which half of the number each kind of light is in.
        const int Sky = 0, Glow = 4;

        readonly VoxelWorld world;
        readonly Dictionary<Vector2Int, Area> areas = new Dictionary<Vector2Int, Area>();
        readonly Queue<(Area Area, int Index)> spreading = new Queue<(Area, int)>();
        readonly Queue<(Area Area, int Index, int Level)> fading = new Queue<(Area, int, int)>();
        readonly HashSet<Vector2Int> changed = new HashSet<Vector2Int>();
        // The last one that was asked for, because the next question is mostly about the same one.
        Area last;

        /// <summary>Raised for each chunk where it got brighter or darker, or right next to it.</summary>
        public event Action<Vector2Int> Changed;

        public Lighting(VoxelWorld world)
        {
            this.world = world;
        }

        // Asking

        /// <summary>Works out the light in a chunk and the ones around it, so it is right inside this one.</summary>
        public void Prepare(Vector2Int coord)
        {
            for (int z = -1; z <= 1; z++)
            for (int x = -1; x <= 1; x++) Add(coord + new Vector2Int(x, z));
        }

        /// <summary>True if the light in a chunk is known, along with everything that could shine into it.</summary>
        public bool IsReady(Vector2Int coord)
        {
            for (int z = -1; z <= 1; z++)
            for (int x = -1; x <= 1; x++)
                if (!areas.ContainsKey(coord + new Vector2Int(x, z))) return false;
            return true;
        }

        /// <summary>How much daylight gets to a place. Full where the light isn't worked out yet.</summary>
        public int SkyAt(Vector3Int p) => Get(p, Sky);

        /// <summary>How much light from torches, lava and the like gets to a place.</summary>
        public int GlowAt(Vector3Int p) => Get(p, Glow);

        /// <summary>The light level of a place: the stronger of the two kinds.</summary>
        public int At(Vector3Int p) => Mathf.Max(SkyAt(p), GlowAt(p));

        int Get(Vector3Int p, int shift)
        {
            if (p.y < 0) return 0;
            if (p.y >= Chunk.Height || !TryFind(p.x, p.z, out Area area)) return shift == Sky ? Full : 0;
            return area.Get(IndexOf(p.x, p.y, p.z), shift);
        }

        bool TryFind(int x, int z, out Area area)
        {
            Vector2Int coord = VoxelWorld.ChunkOf(x, z);
            if (last == null || last.Coord != coord)
            {
                if (!areas.TryGetValue(coord, out Area found))
                {
                    area = null;
                    return false;
                }
                last = found;
            }
            area = last;
            return true;
        }

        // For drawing

        /// <summary>Light as the colour of a corner, which is how the shader gets it. Levels go from 0 to 15.</summary>
        public static Color32 ColorOf(float sky, float glow) =>
            new Color32((byte)(sky * 17f + 0.5f), (byte)(glow * 17f + 0.5f), 0, 0);

        /// <summary>The light at any point, blended between blocks so it doesn't jump when something moves.</summary>
        public Color32 Blend(Vector3 point)
        {
            Vector3 from = point - Vector3.one * 0.5f;
            Vector3Int cell = Vector3Int.FloorToInt(from);
            Vector3 part = from - cell;
            float sky = 0f, glow = 0f, total = 0f;
            for (int i = 0; i < 8; i++)
            {
                var step = new Vector3Int(i & 1, (i >> 1) & 1, i >> 2);
                Vector3Int p = cell + step;
                if (StopsLight(world.GetBlock(p))) continue;
                float weight = (step.x == 1 ? part.x : 1f - part.x) * (step.y == 1 ? part.y : 1f - part.y) * (step.z == 1 ? part.z : 1f - part.z);
                sky += SkyAt(p) * weight;
                glow += GlowAt(p) * weight;
                total += weight;
            }
            return total < 0.001f ? ColorOf(0f, 0f) : ColorOf(sky / total, glow / total);
        }

        /// <summary>
        /// The light on the four corners of a block's side, each from the up to four places that meet there.
        /// </summary>
        /// <param name="front">The place in front of the side.</param>
        /// <param name="up">The way from the first corner to the second.</param>
        /// <param name="right">The way from the first corner to the last.</param>
        public void Corners(Vector3Int front, Vector3Int up, Vector3Int right, Color32[] into)
        {
            int x = front.x & Chunk.Mask, z = front.z & Chunk.Mask;
            if (x > 0 && x < Chunk.Mask && z > 0 && z < Chunk.Mask && front.y > 0 && front.y < Chunk.Height - 1 && TryFind(front.x, front.z, out Area area))
            {
                // All nine are in this chunk, which is the case for most sides.
                int middle = IndexOf(front.x, front.y, front.z), upward = StepOf(up), across = StepOf(right);
                for (int i = 0; i < 9; i++) around[i] = Look(area, middle + upward * (i / 3 - 1) + across * (i % 3 - 1));
            }
            else
                for (int i = 0; i < 9; i++) around[i] = Look(front + up * (i / 3 - 1) + right * (i % 3 - 1));
            into[0] = Corner(3, 1, 0);
            into[1] = Corner(3, 7, 6);
            into[2] = Corner(5, 7, 8);
            into[3] = Corner(5, 1, 2);
        }

        // Like in an area, or -1 for a place inside something solid.
        readonly int[] around = new int[9];

        Color32 Corner(int side, int other, int across)
        {
            // Light doesn't get around a corner that is closed on both sides.
            bool closed = around[side] < 0 && around[other] < 0;
            int sky = 0, glow = 0, count = 0;
            for (int i = 0; i < 4; i++)
            {
                int level = around[i == 0 ? 4 : i == 1 ? side : i == 2 ? other : across];
                if (level < 0 || i == 3 && closed) continue;
                sky += level & 15;
                glow += level >> 4;
                count++;
            }
            return count == 0 ? default : new Color32((byte)(sky * 17 / count), (byte)(glow * 17 / count), 0, 0);
        }

        /// <summary>Both kinds of light at a place, or -1 if it is inside something solid.</summary>
        int Look(Vector3Int p)
        {
            if (p.y < 0) return -1;
            if (p.y >= Chunk.Height || !TryFind(p.x, p.z, out Area area)) return Full;
            return Look(area, IndexOf(p.x, p.y, p.z));
        }

        static int Look(Area area, int index)
        {
            int level = area.GetBoth(index);
            return level == 0 && StopsLight(area.Blocks.At(index)) ? -1 : level;
        }

        // Working it out

        static int IndexOf(int x, int y, int z) => (y << 8) | ((z & Chunk.Mask) << 4) | (x & Chunk.Mask);

        /// <summary>How much further on a place is in an area after this step, as long as it stays inside.</summary>
        static int StepOf(Vector3Int way) => way.y * 256 + way.z * 16 + way.x;

        static bool StopsLight(ushort id) => Blocks.Get(id).StopsLight;

        /// <summary>True if daylight falls straight through without getting weaker.</summary>
        static bool IsClear(ushort id) => id == Blocks.Air || !Blocks.Get(id).Opaque && !Blocks.Get(id).IsLiquid;

        static int FindOpen(Chunk blocks, int column)
        {
            int y = blocks.Layers;
            while (y > 0 && IsClear(blocks[column & Chunk.Mask, y - 1, column >> 4])) y--;
            return y;
        }

        void Add(Vector2Int coord)
        {
            if (areas.ContainsKey(coord)) return;
            var area = new Area { Coord = coord, Blocks = world.GetChunk(coord) };
            areas.Add(coord, area);
            for (int side = 0; side < 4; side++)
            {
                Vector3Int way = ChunkMesher.Directions[side + 2];
                if (!areas.TryGetValue(coord + new Vector2Int(way.x, way.z), out Area next)) continue;
                area.Next[side] = next;
                next.Next[side ^ 1] = area;
            }
            for (int column = 0; column < Columns; column++) area.Open[column] = FindOpen(area.Blocks, column);

            for (int column = 0; column < Columns; column++) AddDaylight(area, column);
            for (int side = 0; side < 4; side++) AddFromNext(area, side, Sky);
            Spread(Sky);

            AddGlowing(area);
            for (int side = 0; side < 4; side++) AddFromNext(area, side, Glow);
            Spread(Glow);

            // Nobody has seen this one yet.
            changed.Remove(coord);
            TellChanged();
        }

        /// <summary>Forgets the light in a chunk. What shines out of it stays, and is still right when the chunk comes back.</summary>
        internal void Remove(Vector2Int coord)
        {
            if (!areas.TryGetValue(coord, out Area area)) return;
            areas.Remove(coord);
            for (int side = 0; side < 4; side++)
                if (area.Next[side] != null) area.Next[side].Next[side ^ 1] = null;
            last = null;
        }

        /// <summary>Lets daylight on from one column into the ones beside it that are covered further up, and into what ends it.</summary>
        void AddDaylight(Area area, int column)
        {
            int from = area.Open[column], to = from + 1;
            for (int side = 0; side < 4; side++)
            {
                int beside = Step(area, column, side + 2, out Area next);
                if (next != null) to = Mathf.Max(to, next.Open[beside]);
            }
            for (int y = from; y < Mathf.Min(to, Chunk.Height); y++) spreading.Enqueue((area, (y << 8) | column));
        }

        /// <summary>Lets the light in from a chunk next door.</summary>
        void AddFromNext(Area area, int side, int shift)
        {
            Area next = area.Next[side];
            if (next == null) return;
            for (int i = 0; i < Chunk.Size; i++)
            {
                int column = side switch { 0 => i << 4, 1 => (i << 4) | Chunk.Mask, 2 => i, _ => (Chunk.Mask << 4) | i };
                // The daylight of a column that is open further down than the one on this side.
                if (shift == Sky) AddDaylight(next, column);
                int top = shift == Sky ? next.Open[column] : Chunk.Height;
                for (int y = 0; y < top; y++)
                {
                    if (next.IsDark(y)) y += SectionLayers - 1;
                    else if (next.Get((y << 8) | column, shift) > 1) spreading.Enqueue((next, (y << 8) | column));
                }
            }
        }

        /// <summary>Starts the light of every block that shines.</summary>
        void AddGlowing(Area area)
        {
            for (int y = 0; y < area.Blocks.Layers; y++)
            {
                if (area.Blocks.IsOpaque(y)) continue;
                for (int i = y << 8; i < (y + 1) << 8; i++)
                {
                    int own = area.Blocks.At(i) == Blocks.Air ? 0 : GlowOf(area, i);
                    if (own == 0) continue;
                    SetLevel(area, i, Glow, own);
                    spreading.Enqueue((area, i));
                }
            }
        }

        /// <summary>Works out the light around a block that changed.</summary>
        internal void Update(Vector3Int p)
        {
            if (!areas.TryGetValue(VoxelWorld.ChunkOf(p.x, p.z), out Area area)) return;
            int index = IndexOf(p.x, p.y, p.z), column = index & 255;
            int sky = area.Get(index, Sky), glow = area.Get(index, Glow);

            // Either the whole column down from here was open and isn't any more, or the other way around.
            int before = area.Open[column], now = area.Open[column] = FindOpen(area.Blocks, column);
            for (int y = before; y < now; y++)
            {
                MarkChanged(area, (y << 8) | column);
                fading.Enqueue((area, (y << 8) | column, Full));
            }
            for (int y = now; y < before; y++) MarkChanged(area, (y << 8) | column);
            // Places get full light from the sky without keeping it, so nothing old may be left there.
            for (int y = Mathf.Min(before, now); y < Mathf.Max(before, now); y++) area.Set((y << 8) | column, Sky, 0);
            if (p.y < now && p.y < before) Darken(area, index, Sky, sky);
            AddDaylight(area, column);
            Fade(Sky);
            AddAround(area, index);
            Spread(Sky);

            Darken(area, index, Glow, glow);
            Fade(Glow);
            int own = GlowOf(area, index);
            if (own > 0) SetLevel(area, index, Glow, own);
            spreading.Enqueue((area, index));
            AddAround(area, index);
            Spread(Glow);
            TellChanged();
        }

        void AddAround(Area area, int index)
        {
            for (int d = 0; d < 6; d++)
            {
                int beside = Step(area, index, d, out Area next);
                if (next != null) spreading.Enqueue((next, beside));
            }
        }

        void Darken(Area area, int index, int shift, int level)
        {
            if (level == 0) return;
            SetLevel(area, index, shift, 0);
            fading.Enqueue((area, index, level));
        }

        /// <summary>
        /// Takes away all light that came from places that lost theirs. Wherever that ends at light from somewhere else,
        /// that gets to spread again.
        /// </summary>
        void Fade(int shift)
        {
            while (fading.Count > 0)
            {
                (Area area, int index, int level) = fading.Dequeue();
                for (int d = 0; d < 6; d++)
                {
                    int beside = Step(area, index, d, out Area next);
                    if (next == null) continue;
                    int there = next.Get(beside, shift);
                    if (there == 0) continue;
                    if (there >= level) spreading.Enqueue((next, beside));
                    else
                    {
                        Darken(next, beside, shift, there);
                        int own = shift == Glow ? GlowOf(next, beside) : 0;
                        if (own == 0) continue;
                        SetLevel(next, beside, Glow, own);
                        spreading.Enqueue((next, beside));
                    }
                }
            }
        }

        void Spread(int shift)
        {
            while (spreading.Count > 0)
            {
                (Area area, int index) = spreading.Dequeue();
                int level = area.Get(index, shift) - 1;
                if (level <= 0) continue;
                ushort from = area.Blocks.At(index);
                for (int d = 0; d < 6; d++)
                {
                    int beside = Step(area, index, d, out Area next);
                    if (next == null || next.Get(beside, shift) >= level) continue;
                    ushort to = next.Blocks.At(beside);
                    if (to != Blocks.Air && IsClosed(next, beside, to, d ^ 1) || from == Blocks.Carved && IsClosed(area, index, from, d)) continue;
                    SetLevel(next, beside, shift, level);
                    spreading.Enqueue((next, beside));
                }
            }
        }

        /// <summary>The light that a block gives off by itself. Carved ones shine if any of their voxels do.</summary>
        static int GlowOf(Area area, int index)
        {
            ushort id = area.Blocks.At(index);
            return id == Blocks.Carved ? area.Blocks.GetCarved(index & Chunk.Mask, index >> 8, (index >> 4) & Chunk.Mask).Glow : Blocks.Get(id).Glow;
        }

        /// <summary>True if no light gets through this side of a block. Carved blocks may have holes in some sides only.</summary>
        static bool IsClosed(Area area, int index, ushort id, int direction) => id == Blocks.Carved
            ? area.Blocks.GetCarved(index & Chunk.Mask, index >> 8, (index >> 4) & Chunk.Mask).CoversSide(direction)
            : Blocks.Get(id).StopsLight;

        /// <summary>The place next to another one, which may be in the chunk next door. That one is null if it has no light yet.</summary>
        static int Step(Area area, int index, int direction, out Area next)
        {
            next = area;
            switch (direction)
            {
                case 0:
                    if (index >> 8 == Chunk.Height - 1) next = null;
                    return index + 256;
                case 1:
                    if (index < 256) next = null;
                    return index - 256;
                case 2:
                    if ((index & 15) != 15) return index + 1;
                    next = area.Next[0];
                    return index - 15;
                case 3:
                    if ((index & 15) != 0) return index - 1;
                    next = area.Next[1];
                    return index + 15;
                case 4:
                    if ((index & 240) != 240) return index + 16;
                    next = area.Next[2];
                    return index - 240;
                default:
                    if ((index & 240) != 0) return index - 16;
                    next = area.Next[3];
                    return index + 240;
            }
        }

        void SetLevel(Area area, int index, int shift, int level)
        {
            area.Set(index, shift, level);
            MarkChanged(area, index);
        }

        /// <summary>Remembers the chunks that look different now. A place at the border also lights the sides next door.</summary>
        void MarkChanged(Area area, int index)
        {
            int x = index & 15, z = (index >> 4) & 15;
            int right = x == 15 ? 1 : x == 0 ? -1 : 0, forward = z == 15 ? 1 : z == 0 ? -1 : 0;
            changed.Add(area.Coord);
            if (right != 0) changed.Add(area.Coord + new Vector2Int(right, 0));
            if (forward != 0) changed.Add(area.Coord + new Vector2Int(0, forward));
            if (right != 0 && forward != 0) changed.Add(area.Coord + new Vector2Int(right, forward));
        }

        void TellChanged()
        {
            foreach (Vector2Int coord in changed) Changed?.Invoke(coord);
            changed.Clear();
        }
    }
}
