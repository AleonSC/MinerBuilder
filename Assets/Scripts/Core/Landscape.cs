using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>A large area with its own ground, trees and colours.</summary>
    public enum Region { Meadow, Blossom, Autumn, Peaks, Canyon }

    /// <summary>
    /// Large regions, each with landforms of its own: meadows with cliffs and stone arches, blossom valleys full of
    /// rock pillars, autumn forests split by gorges, sharp peaks and red canyons. Every world starts in a meadow
    /// with the other four around it. There can be caves, ravines and old mines below.
    /// </summary>
    public sealed class Landscape : LandGenerator
    {
        public const int RegionSize = 384;
        const int RegionCount = 5;
        // How much further the next region may be while it still shapes the hills here.
        const float Blend = 90f;
        // How far a tree's leaves and fallen petals get from its trunk.
        const int TreeReach = 7;
        // Cliffs are found by comparing neighbours, which takes one more column on each side.
        const int Margin = 1;
        const int MapSize = Chunk.Size + Margin * 2;
        const int TreeCell = 7;
        const int PillarCell = 30;
        const int ArchCell = 112;
        const int ArchReach = 32;
        // Heights in here count from the bottom of the land. Plain ground goes on for this many blocks below it.
        const int Lift = TerrainGenerator.AddedDepth;
        const int LandHeight = 128;
        const int CanyonFloor = 22;
        // How far from the water the ground is shaped into a shore.
        const float Shore = 12f;
        // How high each step of the canyon's walls is and how wide the ledge between them.
        const int CanyonStep = 27;
        const float CanyonLedge = 14f;

        // Rock layers of the canyon from the bottom up, repeating.
        static readonly ushort[] Layers =
        {
            Blocks.RedRock, Blocks.RedRock, Blocks.OrangeRock, Blocks.RedRock, Blocks.PaleRock, Blocks.OrangeRock, Blocks.OrangeRock,
            Blocks.RedRock, Blocks.RedRock, Blocks.RedRock, Blocks.PaleRock, Blocks.RedRock, Blocks.OrangeRock,
        };
        // How many blocks each layer is worn back. Hard layers stick out over soft ones.
        static readonly float[] Worn = { 1f, 0.5f, 0f, 1.5f, 3f, 0.5f, 0f, 1f, 1.5f, 1f, 3f, 0.5f, 0f };

        /// <summary>
        /// The land in one column: solid up to Base, and from there to Top wherever it is far enough inside
        /// the cliff. That line moves with height, which makes overhangs.
        /// </summary>
        struct Column
        {
            public Region Region;
            public int Base, Top;
            /// <summary>Roughly how many blocks this is behind the cliff's edge. Negative in front of it.</summary>
            public float Inside;
            /// <summary>How far cliffs may be hollowed out here, from 0 to 1. Thin rocks stay whole.</summary>
            public float Hollow;
            /// <summary>Distance from the middle of a natural bridge.</summary>
            public float Bridge;
            /// <summary>Y of the highest solid block.</summary>
            public int Ground;
            /// <summary>Y of the highest water, or 0 away from lakes and rivers.</summary>
            public int Water;
            /// <summary>Roughly how many blocks this is away from the shore. Negative on land.</summary>
            public float Offshore;
            /// <summary>Levelled for a village, and maybe covered with snow for it.</summary>
            public bool InVillage, Snowy;
        }

        /// <summary>A stone arch: half an ellipse standing on the ground.</summary>
        struct Arch
        {
            public int X, Y, Z;
            public float Radius, Height, Cos, Sin;
        }

        struct Tree
        {
            /// <summary>The lowest trunk block. X and z count from the chunk's corner.</summary>
            public int X, Y, Z;
            public int WorldX, WorldZ;
            public Region Region;
        }

        // Both null if the ground is solid.
        readonly Caves caves;
        readonly Mineshafts mines;
        // Null in worlds from before there were any.
        readonly Ravines ravines;
        // Null if the land starts without tall grass.
        readonly GrassPatches grass;
        // Null if nobody lives there.
        readonly Villages villages;
        readonly List<Village> near = new List<Village>();
        readonly Region[] order = { Region.Meadow, Region.Blossom, Region.Autumn, Region.Peaks, Region.Canyon };
        readonly Column[] map = new Column[MapSize * MapSize];
        readonly List<Tree> trees = new List<Tree>();
        readonly List<Arch> arches = new List<Arch>();
        // By cell, and null for those without one.
        readonly Dictionary<Vector2Int, Arch?> allArches = new Dictionary<Vector2Int, Arch?>();
        readonly bool[] solid = new bool[LandHeight + 1];
        int cornerX, cornerZ;
        readonly float[] distances = new float[9];
        readonly float[] weights = new float[RegionCount];

        /// <param name="land">Which land of <see cref="LandGenerator"/> this is. Older ones have less below the ground.</param>
        public Landscape(int seed, byte land = Latest) : base(seed)
        {
            if (land >= HollowRegions)
            {
                if (land >= SplitGround) ravines = new Ravines(seed, SplitAt);
                caves = new Caves(seed, ravines);
                mines = new Mineshafts(seed, land >= SprawlingMines, land >= ChiselledMines, GroundAt);
            }
            if (land >= TallGrass) grass = new GrassPatches(seed);
            // The meadow stays first, so that is where the player starts.
            for (int i = RegionCount - 1; i > 1; i--)
            {
                int other = 1 + (int)(Random01(i, 0, 0, 20) * i);
                (order[i], order[other]) = (order[other], order[i]);
            }
            if (land >= LandGenerator.Villages) villages = new Villages(seed, SiteAt, MiddleOf, IsFree);
        }

        /// <summary>The region a column belongs to.</summary>
        public Region RegionAt(int x, int z) => ColumnAt(x, z).Region;

        public override string PlaceName(int x, int z)
        {
            Region region = RegionAt(x, z);
            return region switch
            {
                Region.Blossom => "Blossom valley",
                Region.Autumn => "Autumn forest",
                _ => region.ToString(),
            };
        }

        /// <summary>The old mines in this land, or null if it has none.</summary>
        public Mineshafts Mines => mines;

        /// <summary>The ravines in this land, or null if it has none.</summary>
        public Ravines Ravines => ravines;

        /// <summary>The villages in this land, or null if it has none.</summary>
        public Villages Settlements => villages;

        public override void Generate(Chunk chunk, Vector2Int coord)
        {
            int originX = coord.x * Chunk.Size;
            int originZ = coord.y * Chunk.Size;
            cornerX = originX;
            cornerZ = originZ;
            villages?.Find(originX, originZ, originX + Chunk.Mask, originZ + Chunk.Mask, TreeReach + Margin, near);
            for (int z = 0; z < MapSize; z++)
            for (int x = 0; x < MapSize; x++)
                map[z * MapSize + x] = SettledAt(originX + x - Margin, originZ + z - Margin);

            mines?.Find(originX, originZ);
            FindArches(originX, originZ);
            FindTrees(originX, originZ);
            if (caves != null)
            {
                int top = 0;
                foreach (Column column in map) top = Mathf.Max(top, Lift + column.Ground);
                caves.Fill(originX, originZ, top);
            }
            for (int z = 0; z < Chunk.Size; z++)
            for (int x = 0; x < Chunk.Size; x++)
                FillColumn(chunk, x, z, originX + x, originZ + z);
            mines?.Build(chunk, originX, originZ);
            foreach (Tree tree in trees) PlaceTree(chunk, tree);
            foreach (Village village in near) villages.Stamp(village, chunk, coord);
            grass?.Plant(chunk, coord);
        }

        // Ground

        /// <summary>A column, counted from the chunk's corner. Those further out are worked out again each time.</summary>
        Column Map(int x, int z) =>
            x >= -Margin && z >= -Margin && x < Chunk.Size + Margin && z < Chunk.Size + Margin
                ? map[(z + Margin) * MapSize + x + Margin]
                : SettledAt(cornerX + x, cornerZ + z);

        /// <summary>A column near the chunk, levelled where a village is.</summary>
        Column SettledAt(int x, int z)
        {
            Column column = ColumnAt(x, z);
            foreach (Village village in near)
            {
                int ground = village.GroundAt(x, z, LandOf(column), out float share) - Lift;
                if (share <= 0f) continue;
                column.Ground = column.Base = column.Top = ground;
                column.Bridge = float.MaxValue;
                column.InVillage = true;
                if (share < 0.5f || ground < column.Water) continue;
                column.Offshore = -Shore;
                column.Snowy = village.IsSnowy;
            }
            return column;
        }

        /// <summary>A column of the land as it is without villages.</summary>
        Column ColumnAt(int x, int z)
        {
            // Bending the grid makes the borders wind.
            float px = (x + (Hills(x, z, 110f, 21) - 0.5f) * 190f) / RegionSize;
            float pz = (z + (Hills(x, z, 110f, 24) - 0.5f) * 190f) / RegionSize;
            int cellX = Mathf.RoundToInt(px), cellZ = Mathf.RoundToInt(pz);

            float nearest = float.MaxValue, nearestRagged = float.MaxValue;
            var column = new Column();
            for (int i = 0; i < 9; i++)
            {
                int cx = cellX + i % 3 - 1, cz = cellZ + i / 3 - 1;
                float dx = px - cx, dz = pz - cz;
                // The start keeps its place, so the player is always well inside it.
                if (cx != 0 || cz != 0)
                {
                    dx -= (Random01(cx, 0, cz, 27) - 0.5f) * 0.5f;
                    dz -= (Random01(cx, 1, cz, 27) - 0.5f) * 0.5f;
                }
                float distance = Mathf.Sqrt(dx * dx + dz * dz) * RegionSize;
                distances[i] = distance;
                nearest = Mathf.Min(nearest, distance);

                // Mixes the ground of two regions where they meet.
                float ragged = distance + Random01(x, i, z, 28) * 14f;
                if (ragged >= nearestRagged) continue;
                nearestRagged = ragged;
                column.Region = RegionOf(cx, cz);
            }

            for (int i = 0; i < RegionCount; i++) weights[i] = 0f;
            for (int i = 0; i < 9; i++)
            {
                float weight = 1f - (distances[i] - nearest) / Blend;
                if (weight > 0f) weights[(int)RegionOf(cellX + i % 3 - 1, cellZ + i / 3 - 1)] += weight * weight;
            }

            float height = 0f, total = 0f;
            int main = 0;
            for (int i = 0; i < RegionCount; i++)
            {
                if (weights[i] == 0f) continue;
                height += weights[i] * BaseHeight((Region)i, x, z);
                total += weights[i];
                if (weights[i] > weights[main]) main = i;
            }
            column.Base = Mathf.Clamp(Mathf.FloorToInt(height / total), 8, LandHeight - 8);
            // Cliffs and water belong to one region and shrink to nothing at its border.
            float rise = Smooth(0.5f, 0.9f, weights[main] / total);
            column.Offshore = -Shore;
            if (rise > 0f) AddWater(ref column, (Region)main, x, z, rise);
            column.Top = column.Base;
            if (rise > 0f) AddCliffs(ref column, (Region)main, x, z, rise);

            column.Ground = column.Top;
            while (!IsSolid(column, x, column.Ground, z)) column.Ground--;
            return column;
        }

        // Numbered this way, a cell and the four next to it are always five different regions.
        Region RegionOf(int cellX, int cellZ)
        {
            int index = (cellX + cellZ * 2) % RegionCount;
            return order[index < 0 ? index + RegionCount : index];
        }

        /// <summary>The height of the low ground.</summary>
        float BaseHeight(Region region, int x, int z)
        {
            switch (region)
            {
                case Region.Blossom:
                {
                    // A winding valley between round hills.
                    float side = Mathf.Abs(Hills(x, z, 130f, 30) * 2f - 1f);
                    return 26f + Smooth(0.02f, 0.5f, side) * 18f + Noise(x / 24f, z / 24f, 33) * 4f;
                }
                case Region.Autumn:
                    // The floor of the gorges, which climbs to the forest in places.
                    return 24f + Noise(x / 18f, z / 18f, 36) * 3f + Smooth(0.5f, 0.75f, Noise(x / 70f, z / 70f, 35)) * 26f;
                case Region.Peaks:
                {
                    // Sharp where the noise crosses its middle, which makes long ridges with smaller ones on them.
                    float ridge = 1f - Mathf.Abs(Hills(x, z, 150f, 37) * 2f - 1f);
                    float spur = 1f - Mathf.Abs(Noise(x / 34f, z / 34f, 40) * 2f - 1f);
                    return 28f + Mathf.Pow(ridge, 3.5f) * (58f + spur * spur * 26f) + Noise(x / 9f, z / 9f, 41) * 5f * ridge;
                }
                case Region.Canyon:
                    return CanyonFloor - 2f + Noise(x / 20f, z / 20f, 44) * 3f;
                default:
                    return 30f + Hills(x, z, 100f, 45) * 13f;
            }
        }

        static int WaterLevelOf(Region region) => region switch
        {
            Region.Blossom => 28,
            Region.Autumn => 27,
            Region.Peaks => 38,
            Region.Canyon => 20,
            _ => 34,
        };

        /// <summary>Digs the region's lakes or rivers. All water in a region is level, so the shore around it must be higher.</summary>
        void AddWater(ref Column column, Region region, int x, int z, float share)
        {
            int level = WaterLevelOf(region);
            float offshore;
            switch (region)
            {
                case Region.Blossom:
                    // A river along the bottom of the valley.
                    offshore = (0.085f - Mathf.Abs(Hills(x, z, 130f, 30) * 2f - 1f)) * 65f;
                    break;
                case Region.Autumn:
                    // Rivers in the gorges, up to where their floor climbs.
                    offshore = -Inside(region, x, z) - 3f - Smooth(0.5f, 0.75f, Noise(x / 70f, z / 70f, 35)) * 60f;
                    break;
                case Region.Peaks:
                    // Lakes in the hollows between the ridges.
                    offshore = (Mathf.Abs(Hills(x, z, 150f, 37) * 2f - 1f) - 0.36f) * 75f;
                    break;
                case Region.Canyon:
                    offshore = (0.09f - Mathf.Abs(Hills(x, z, 130f, 89) * 2f - 1f)) * 65f;
                    break;
                default:
                    offshore = (0.42f - Hills(x, z, 100f, 45)) * 100f;
                    // The player starts on dry land.
                    offshore -= Mathf.Max(0f, 40f - Mathf.Sqrt((float)x * x + (float)z * z));
                    break;
            }
            offshore -= (1f - share) * 60f;
            if (offshore <= -Shore) return;

            column.Offshore = offshore;
            if (offshore > 0f)
            {
                column.Water = level;
                column.Base = Mathf.Max(level - 1 - Mathf.FloorToInt(Mathf.Min(offshore * 0.6f, 9f)), 4);
            }
            else column.Base = Mathf.Clamp(column.Base, level, level + Mathf.FloorToInt(-offshore));
        }

        /// <summary>Puts the region's high ground on top of a column. <paramref name="share"/> makes it lower.</summary>
        void AddCliffs(ref Column column, Region region, int x, int z, float share)
        {
            float rise = 0f;
            column.Inside = Inside(region, x, z);
            column.Bridge = float.MaxValue;
            switch (region)
            {
                case Region.Meadow:
                    // The cliffs sink into the hills here and there, so there is a way up.
                    rise = 26f * Smooth(0.25f, 0.6f, Noise(x / 60f, z / 60f, 48));
                    break;
                case Region.Blossom:
                    rise = PillarAt(x, z, out column.Inside);
                    break;
                case Region.Autumn:
                    rise = Mathf.Max(0f, 52f + Hills(x, z, 75f, 34) * 14f - column.Base);
                    column.Bridge = Mathf.Abs(Hills(x, z, 130f, 71) * 2f - 1f) * 65f;
                    break;
                case Region.Canyon:
                    // The upper step stands back from the lower one.
                    rise = column.Inside > CanyonLedge ? CanyonStep * 2f : CanyonStep;
                    break;
            }
            // Round off the edge at the top.
            rise = rise * share - Mathf.Clamp(3f - column.Inside, 0f, 3f);
            column.Top = Mathf.Clamp(column.Base + Mathf.RoundToInt(rise), column.Base, LandHeight - 20);

            column.Hollow = 1f;
            float edge = region == Region.Canyon && column.Inside > CanyonLedge - 4f ? CanyonLedge : 0f;
            if (region == Region.Blossom || column.Inside < edge - 4f || column.Inside > edge + 14f) return;

            // Look further in: only hollow out a cliff that has enough rock behind it.
            float dx = Inside(region, x + 2, z) - column.Inside, dz = Inside(region, x, z + 2) - column.Inside;
            float scale = 12f / Mathf.Max(Mathf.Sqrt(dx * dx + dz * dz), 0.001f);
            float behind = Inside(region, x + Mathf.RoundToInt(dx * scale), z + Mathf.RoundToInt(dz * scale));
            column.Hollow = Mathf.Clamp01((behind - edge - 8f) / 4f);
        }

        float Inside(Region region, int x, int z)
        {
            switch (region)
            {
                case Region.Meadow: return (Hills(x, z, 90f, 74) - 0.56f) * 100f;
                case Region.Autumn: return (Mathf.Abs(Hills(x, z, 120f, 77) * 2f - 1f) - 0.15f) * 70f;
                case Region.Canyon: return (Hills(x, z, 90f, 80) - 0.47f) * 100f;
                default: return float.MinValue;
            }
        }

        /// <summary>The height of the rock pillar nearest to a column, and how far inside it the column is.</summary>
        float PillarAt(int x, int z, out float inside)
        {
            inside = float.MinValue;
            float height = 0f;
            int cellX = Mathf.FloorToInt(x / (float)PillarCell), cellZ = Mathf.FloorToInt(z / (float)PillarCell);
            for (int cz = cellZ - 1; cz <= cellZ + 1; cz++)
            for (int cx = cellX - 1; cx <= cellX + 1; cx++)
            {
                // Pillars stand in clusters.
                if (Random01(cx, 0, cz, 83) > Smooth(0.3f, 0.6f, Noise(cx / 3.5f, cz / 3.5f, 84)) * 0.85f) continue;
                float size = Random01(cx, 1, cz, 83);
                float dx = x - (cx + 0.2f + Random01(cx, 2, cz, 83) * 0.6f) * PillarCell;
                float dz = z - (cz + 0.2f + Random01(cx, 3, cz, 83) * 0.6f) * PillarCell;
                float here = 7.5f + size * 6f - Mathf.Sqrt(dx * dx + dz * dz);
                if (here <= inside) continue;
                inside = here;
                height = 24f + size * 20f + Random01(cx, 4, cz, 83) * 16f;
            }
            return height;
        }

        bool IsSolid(in Column column, int x, int y, int z)
        {
            if (y <= column.Base) return true;
            if (!IsRock(column, x, y, z)) return false;
            // The layers of the canyon are thin. Anywhere else, one or two blocks on their own would be floating crumbs.
            if (column.Region == Region.Canyon) return true;
            bool under = IsRock(column, x, y - 1, z), over = IsRock(column, x, y + 1, z);
            return under && over || under && IsRock(column, x, y - 2, z) || over && IsRock(column, x, y + 2, z);
        }

        bool IsRock(in Column column, int x, int y, int z)
        {
            if (y <= column.Base) return true;
            if (y > column.Top) return false;

            // Bridges get thicker towards the walls they join.
            if (column.Bridge < 5f && y > column.Top - 5f - Mathf.Max(0f, column.Inside + 7f)) return true;

            float up = (y - column.Base) / (float)(column.Top - column.Base);
            float edge, rough, step = 0f;
            switch (column.Region)
            {
                case Region.Blossom:
                    // Wide at the foot, narrow above it and wide again at the top.
                    edge = 2f * Mathf.Sin(up * Mathf.PI) - 3f * (1f - up) * (1f - up) * (1f - up);
                    rough = 2f;
                    break;
                case Region.Canyon:
                    edge = Worn[y % Layers.Length] + 4f * Mathf.Clamp01(1f - (y - column.Base) / 7f);
                    if (y > column.Base + CanyonStep) step = CanyonLedge;
                    rough = 1.5f;
                    break;
                default:
                    edge = 6f * (1f - up);
                    rough = 2.5f;
                    break;
            }
            float inside = column.Inside - step - edge * column.Hollow;
            if (inside >= rough) return true;
            if (inside <= -rough) return false;
            float bumps = Noise((x + z) * 0.08f, y * 0.11f, 85) + Noise((x - z) * 0.08f, y * 0.11f, 86) - 1f;
            return inside + bumps * rough > 0f;
        }

        void FillColumn(Chunk chunk, int x, int z, int wx, int wz)
        {
            Column column = Map(x, z);
            ushort top = Blocks.Grass, below = Blocks.Dirt;
            // Bare rock starts right under the grass on a cliff.
            int soil = Drop(x, z) >= 2 ? 1 : 4;
            switch (column.Region)
            {
                case Region.Meadow:
                    top = MeadowGround(wx, wz);
                    break;
                case Region.Blossom:
                    if (HasPetals(x, z, wx, wz)) top = Blocks.PetalGrass;
                    break;
                case Region.Autumn:
                    top = Blocks.GoldenGrass;
                    break;
                case Region.Peaks:
                    if (IsSteep(x, z)) soil = 0;
                    else if (column.Snowy || column.Ground > 50 + Noise(wx / 9f, wz / 9f, 50) * 9f) top = below = Blocks.Snow;
                    break;
                case Region.Canyon:
                    top = below = Blocks.Sand;
                    break;
            }

            ushort archTop = top;
            bool wet = column.Ground < column.Water;
            if (wet || column.Region == Region.Meadow && column.Offshore > -2.5f && column.Ground == column.Base) top = below = Blocks.Sand;
            // The only green in the canyon is along its river.
            else if (column.Region == Region.Canyon && column.Offshore > -6f) top = Blocks.Grass;

            int highest = column.Ground;
            for (int y = 0; y < solid.Length; y++) solid[y] = y <= column.Ground && IsSolid(column, wx, y, wz);
            foreach (Arch arch in arches)
            {
                int end = Mathf.Min(arch.Y + Mathf.CeilToInt(arch.Height) + 6, LandHeight - 1);
                for (int y = arch.Y - 8; y <= end; y++)
                {
                    if (y < 1 || solid[y] || !IsInArch(arch, wx, y, wz)) continue;
                    solid[y] = true;
                    highest = Mathf.Max(highest, y);
                }
            }

            int bend = column.Region == Region.Canyon ? (int)(Noise(wx / 40f, wz / 40f, 51) * 3f) : 0;
            for (int y = column.Base + 1; y <= column.Water; y++)
                if (!solid[y]) chunk.SetWater(x, Lift + y, z, y == column.Water ? Water.Still : Water.Full);

            int roof = caves == null ? 0 : CaveRoof(column, wx, wz);
            int depth = 0;
            for (int y = highest; y > 0; y--)
            {
                if (!solid[y])
                {
                    depth = 0;
                    continue;
                }
                // Cave floors stay bare, so this still counts as part of the ground above it.
                depth++;
                if (Lift + y <= roof && caves[x, Lift + y, z] != Caves.Place.Rock) continue;
                bool rock = column.Region == Region.Canyon && y > column.Base;
                // Arches are bare rock with a thin cover.
                int cover = y > column.Ground ? Mathf.Min(soil, 1) : soil;
                if (depth <= cover && !rock) chunk[x, Lift + y, z] = depth > 1 ? below : y > column.Ground ? archTop : top;
                else if (rock || column.Region == Region.Canyon && y > CanyonFloor - 8) chunk[x, Lift + y, z] = Layers[(y + bend) % Layers.Length];
                else chunk[x, Lift + y, z] = Underground(wx, Lift + y, wz);
            }
            for (int y = Lift; y > 0; y--)
            {
                Caves.Place place = y <= roof ? caves[x, y, z] : Caves.Place.Rock;
                if (place != Caves.Place.Open) chunk[x, y, z] = place == Caves.Place.Lava ? Blocks.Lava : Underground(wx, y, wz);
            }
            chunk[x, 0, z] = Blocks.Bedrock;
        }

        // Caves

        /// <summary>Y of the highest block in a column that a cave may take away.</summary>
        int CaveRoof(in Column column, int x, int z)
        {
            if (column.InVillage) return Lift + column.Ground - 8;
            // Lakes and rivers keep their bed and their banks.
            if (column.Offshore > -6f) return Lift + column.Base - 6;
            // Nothing digs through rocks that stand on a narrow foot, or through bridges.
            if (column.Region == Region.Blossom || column.Region == Region.Autumn && column.Bridge < 10f) return Lift + column.Base - 5;
            // The surface is open at ravines and in some areas, and never where the player starts. Cliffs can have caves in their side anywhere.
            bool open = x * x + z * z > 30 * 30 && (Noise(x / 45f, z / 45f, 109) > 0.6f || ravines != null && ravines.IsOpenAt(x, z));
            return Lift + column.Ground - (open ? 0 : 5);
        }

        /// <summary>True if a cave took away the ground a tree would stand on.</summary>
        bool IsUndermined(in Column column, int x, int z)
        {
            int ground = Lift + column.Ground;
            return caves != null && CaveRoof(column, x, z) >= ground && caves.IsOpen(x, ground, z);
        }

        Mineshafts.Ground GroundAt(int x, int z)
        {
            Column column = ColumnAt(x, z);
            bool isSplit = ravines != null && ravines.IsOpenAt(x, z, 6f);
            return new Mineshafts.Ground { Y = Lift + column.Ground, IsUnsafe = column.Offshore > -5f || isSplit };
        }

        // Nothing here may ask the ravines, which are only being laid out.
        Ravines.Ground SplitAt(int x, int z)
        {
            Column column = ColumnAt(x, z);
            bool isFirm = column.Offshore <= -8f && column.Region != Region.Blossom && (column.Region != Region.Autumn || column.Bridge >= 14f);
            return new Ravines.Ground
            {
                Y = Lift + column.Ground, CanOpen = isFirm && x * x + z * z > 45 * 45 && !IsNearArch(x, z),
            };
        }

        // Villages

        static Village.Land LandOf(in Column column) =>
            new Village.Land { Ground = Lift + column.Ground, Water = column.Ground < column.Water ? Lift + column.Water : 0 };

        Villages.Site SiteAt(int x, int z)
        {
            Column column = ColumnAt(x, z);
            return new Villages.Site { Land = LandOf(column), Region = column.Region, WaterLevel = Lift + WaterLevelOf(column.Region) };
        }

        Vector2Int MiddleOf(int cellX, int cellZ)
        {
            if (cellX == 0 && cellZ == 0) return Vector2Int.zero;
            return new Vector2Int(
                Mathf.RoundToInt((cellX + (Random01(cellX, 0, cellZ, 27) - 0.5f) * 0.5f) * RegionSize),
                Mathf.RoundToInt((cellZ + (Random01(cellX, 1, cellZ, 27) - 0.5f) * 0.5f) * RegionSize));
        }

        /// <summary>True if no arch stands in the way of a village, no ravine is open there and no mine comes up into it.</summary>
        bool IsFree(Vector3Int center)
        {
            const float reach = ArchReach + Village.Radius;
            for (int cz = Mathf.FloorToInt((center.z - reach) / ArchCell); cz <= Mathf.FloorToInt((center.z + reach) / ArchCell); cz++)
            for (int cx = Mathf.FloorToInt((center.x - reach) / ArchCell); cx <= Mathf.FloorToInt((center.x + reach) / ArchCell); cx++)
            {
                if (!(ArchIn(cx, cz) is Arch arch)) continue;
                float dx = arch.X - center.x, dz = arch.Z - center.z, apart = Village.Radius + arch.Radius + 12f;
                if (dx * dx + dz * dz < apart * apart) return false;
            }
            if (ravines != null && ravines.IsOpenWithin(center.x, center.z, Village.Reach)) return false;
            return mines == null || mines.LeavesRoom(center, Village.Reach, 7);
        }

        // Arches

        /// <summary>Lists the arches that can reach into the chunk.</summary>
        void FindArches(int originX, int originZ)
        {
            arches.Clear();
            int firstX = Mathf.FloorToInt((originX - ArchReach) / (float)ArchCell), lastX = Mathf.FloorToInt((originX + Chunk.Size + ArchReach) / (float)ArchCell);
            int firstZ = Mathf.FloorToInt((originZ - ArchReach) / (float)ArchCell), lastZ = Mathf.FloorToInt((originZ + Chunk.Size + ArchReach) / (float)ArchCell);
            for (int cz = firstZ; cz <= lastZ; cz++)
            for (int cx = firstX; cx <= lastX; cx++)
            {
                Arch? arch = ArchIn(cx, cz);
                if (arch != null) arches.Add(arch.Value);
            }
        }

        /// <summary>The arch in a cell, if it has one.</summary>
        Arch? ArchIn(int cellX, int cellZ)
        {
            var key = new Vector2Int(cellX, cellZ);
            if (allArches.TryGetValue(key, out Arch? known)) return known;
            Arch? found = null;
            // There is always room for one near the start.
            bool any = Random01(cellX, 0, cellZ, 87) <= 0.5f || cellX == 0 && cellZ == 0;
            for (int attempt = 0; any && found == null && attempt < 6; attempt++)
                if (TryArch(cellX, cellZ, attempt * 5, out Arch arch)) found = arch;
            allArches.Add(key, found);
            return found;
        }

        /// <summary>True where a ravine could take away the ground under an arch.</summary>
        bool IsNearArch(int x, int z)
        {
            for (int cz = Mathf.FloorToInt((z - ArchReach) / (float)ArchCell); cz <= Mathf.FloorToInt((z + ArchReach) / (float)ArchCell); cz++)
            for (int cx = Mathf.FloorToInt((x - ArchReach) / (float)ArchCell); cx <= Mathf.FloorToInt((x + ArchReach) / (float)ArchCell); cx++)
            {
                if (!(ArchIn(cx, cz) is Arch arch)) continue;
                float dx = x - arch.X, dz = z - arch.Z, reach = arch.Radius + 10f;
                if (dx * dx + dz * dz < reach * reach) return true;
            }
            return false;
        }

        bool TryArch(int cellX, int cellZ, int roll, out Arch arch)
        {
            int x = Mathf.FloorToInt((cellX + 0.25f + Random01(cellX, roll + 1, cellZ, 87) * 0.5f) * ArchCell);
            int z = Mathf.FloorToInt((cellZ + 0.25f + Random01(cellX, roll + 2, cellZ, 87) * 0.5f) * ArchCell);
            float size = Random01(cellX, roll + 3, cellZ, 87), angle = Random01(cellX, roll + 4, cellZ, 87) * Mathf.PI;
            arch = new Arch
            {
                X = x, Z = z, Radius = 13f + size * 9f, Height = 17f + size * 12f, Cos = Mathf.Cos(angle), Sin = Mathf.Sin(angle),
            };
            Column middle = ColumnAt(x, z);
            if (middle.Region != Region.Meadow && middle.Region != Region.Canyon) return false;

            int footX = Mathf.RoundToInt(arch.Cos * arch.Radius), footZ = Mathf.RoundToInt(arch.Sin * arch.Radius);
            int one = ColumnAt(x + footX, z + footZ).Ground, other = ColumnAt(x - footX, z - footZ).Ground;
            arch.Y = Mathf.Min(one, other);
            // Anything higher would bury it in a hill or a cliff.
            return Mathf.Max(Mathf.Max(one, other), middle.Ground) <= arch.Y + 7;
        }

        bool IsInArch(in Arch arch, int x, int y, int z)
        {
            float dx = x - arch.X, dz = z - arch.Z;
            float along = dx * arch.Cos + dz * arch.Sin, across = dz * arch.Cos - dx * arch.Sin;
            if (Mathf.Abs(across) > 9f || Mathf.Abs(along) > arch.Radius + 8f) return false;

            float u = along / arch.Radius, v = Mathf.Max(0f, (y - arch.Y) / arch.Height);
            float offset = (Mathf.Sqrt(u * u + v * v) - 1f) * arch.Radius;
            float thick = 2.6f + 2.8f * Mathf.Clamp01(1f - v) + Noise((x + z) * 0.15f, y * 0.2f, 88) * 1.5f;
            across /= 1.4f;
            return offset * offset + across * across < thick * thick;
        }

        ushort MeadowGround(int x, int z)
        {
            float roll = Random01(x, 0, z, 52);
            if (roll < 0.85f && Hills(x, z, 50f, 61) > 0.57f) return Blocks.LavenderGrass;
            if (roll < 0.6f && Hills(x, z, 34f, 64) > 0.5f) return Blocks.DaisyGrass;
            return Blocks.Grass;
        }

        bool HasPetals(int x, int z, int wx, int wz)
        {
            foreach (Tree tree in trees)
            {
                if (tree.Region != Region.Blossom) continue;
                float dx = tree.X - x, dz = tree.Z - z;
                float near = 1f - Mathf.Sqrt(dx * dx + dz * dz) / TreeReach;
                if (Random01(wx, 0, wz, 55) < near * 1.5f) return true;
            }
            return false;
        }

        bool IsCliff(int x, int z) => Drop(x, z) >= 3;

        /// <summary>Too steep for snow or trees on a mountain.</summary>
        bool IsSteep(int x, int z) => Drop(x, z) >= 4;

        /// <summary>How far down it is to the lowest column next to this one.</summary>
        int Drop(int x, int z) => Map(x, z).Ground - Mathf.Min(
            Mathf.Min(Map(x - 1, z).Ground, Map(x + 1, z).Ground), Mathf.Min(Map(x, z - 1).Ground, Map(x, z + 1).Ground));

        // Trees

        /// <summary>Lists every tree that can reach into the chunk, always in the same order for neighbouring chunks.</summary>
        void FindTrees(int originX, int originZ)
        {
            trees.Clear();
            int firstX = CellOf(originX - TreeReach), lastX = CellOf(originX + Chunk.Size - 1 + TreeReach);
            int firstZ = CellOf(originZ - TreeReach), lastZ = CellOf(originZ + Chunk.Size - 1 + TreeReach);
            for (int cz = firstZ; cz <= lastZ; cz++)
            for (int cx = firstX; cx <= lastX; cx++)
            {
                // One tree at most in each cell, away from its edge, keeps trunks from touching.
                int wx = cx * TreeCell + 1 + (int)(Random01(cx, 1, cz, 56) * (TreeCell - 2));
                int wz = cz * TreeCell + 1 + (int)(Random01(cx, 2, cz, 56) * (TreeCell - 2));
                int x = wx - originX, z = wz - originZ;
                if (x < -TreeReach || z < -TreeReach || x >= Chunk.Size + TreeReach || z >= Chunk.Size + TreeReach) continue;
                // The player starts at 0, 0 and should see the sky.
                if (wx * wx + wz * wz < 100) continue;

                Column column = Map(x, z);
                if (Random01(cx, 0, cz, 56) >= TreeChance(column, wx, wz) || IsCliff(x, z) || IsUnderArch(wx, wz) || column.Ground < column.Water) continue;
                if (IsUndermined(column, wx, wz) || mines != null && mines.IsAtEntrance(wx, wz)) continue;
                if (near.Exists(village => village.KeepsTreesAway(wx, wz))) continue;
                trees.Add(new Tree { X = x, Y = column.Ground + 1, Z = z, WorldX = wx, WorldZ = wz, Region = column.Region });
            }
        }

        bool IsUnderArch(int x, int z)
        {
            foreach (Arch arch in arches)
            {
                float dx = x - arch.X, dz = z - arch.Z;
                if (Mathf.Abs(dz * arch.Cos - dx * arch.Sin) < 11f && Mathf.Abs(dx * arch.Cos + dz * arch.Sin) < arch.Radius + 9f) return true;
            }
            return false;
        }

        static int CellOf(int position) => Mathf.FloorToInt(position / (float)TreeCell);

        float TreeChance(Column column, int x, int z)
        {
            // Trees stand in groups with open ground between them.
            float group = Smooth(0.35f, 0.6f, Hills(x, z, 60f, 67));
            switch (column.Region)
            {
                case Region.Meadow: return 0.02f + group * 0.12f;
                case Region.Blossom: return 0.1f + group * 0.45f;
                case Region.Autumn: return 0.12f + group * 0.75f;
                case Region.Peaks: return column.Ground > 72 ? 0f : 0.05f + group * 0.6f;
                default: return 0f;
            }
        }

        void PlaceTree(Chunk chunk, Tree tree)
        {
            float size = Random01(tree.WorldX, 0, tree.WorldZ, 58);
            switch (tree.Region)
            {
                case Region.Meadow when size > 0.6f:
                    PlaceWideTree(chunk, tree, 8, Blocks.Leaves, 4.2f, 3.2f);
                    break;
                case Region.Meadow:
                    PlaceTrunk(chunk, tree, 5);
                    PlaceCrown(chunk, tree, 0, 5, 0, 3f, 2.6f, Blocks.Leaves);
                    break;
                case Region.Blossom:
                    PlaceWideTree(chunk, tree, 5 + (int)(size * 3f), Blocks.BlossomLeaves, 3.6f, 2f);
                    break;
                case Region.Autumn:
                {
                    int trunk = 5 + (int)(size * 4f);
                    ushort leaves = Random01(tree.WorldX, 1, tree.WorldZ, 58) < 0.35f ? Blocks.RedLeaves : Blocks.OrangeLeaves;
                    PlaceTrunk(chunk, tree, trunk);
                    PlaceCrown(chunk, tree, 0, trunk, 0, 2.9f, 3.6f, leaves);
                    break;
                }
                case Region.Peaks:
                    PlacePine(chunk, tree, 9 + (int)(size * 5f));
                    break;
            }
        }

        /// <summary>A tree with a main crown and three smaller ones around it.</summary>
        void PlaceWideTree(Chunk chunk, Tree tree, int trunk, ushort leaves, float radius, float height)
        {
            PlaceTrunk(chunk, tree, trunk);
            PlaceCrown(chunk, tree, 0, trunk, 0, radius, height, leaves);
            float turn = Random01(tree.WorldX, 2, tree.WorldZ, 58) * Mathf.PI * 2f;
            for (int i = 0; i < 3; i++)
            {
                float angle = turn + i * Mathf.PI * 2f / 3f;
                int dx = Mathf.RoundToInt(Mathf.Cos(angle) * 3f), dz = Mathf.RoundToInt(Mathf.Sin(angle) * 3f);
                PlaceCrown(chunk, tree, dx, trunk - 1 - i % 2, dz, radius * 0.75f, height * 0.75f, leaves);
            }
        }

        void PlacePine(Chunk chunk, Tree tree, int height)
        {
            // Pines further up the mountain have snow on them.
            float snow = Smooth(38f, 62f, tree.Y) * 0.6f;
            for (int up = 2; up <= height; up++)
            {
                float radius = 3.4f * (1f - (up - 2f) / (height - 1f)) + (up % 2 == 0 ? 0.6f : -0.3f);
                int reach = Mathf.CeilToInt(radius);
                for (int dz = -reach; dz <= reach; dz++)
                for (int dx = -reach; dx <= reach; dx++)
                {
                    if (dx * dx + dz * dz > radius * radius) continue;
                    ushort leaves = Random01(tree.WorldX + dx, tree.Y + up, tree.WorldZ + dz, 59) < snow ? Blocks.Snow : Blocks.PineLeaves;
                    SetIfInside(chunk, tree.X + dx, Lift + tree.Y + up, tree.Z + dz, leaves, onlyAir: true);
                }
            }
            PlaceTrunk(chunk, tree, height - 1);
        }

        static void PlaceTrunk(Chunk chunk, Tree tree, int height)
        {
            for (int up = 0; up < height; up++)
                SetIfInside(chunk, tree.X, Lift + tree.Y + up, tree.Z, Blocks.Log, onlyAir: false);
        }

        /// <summary>A round clump of leaves with a ragged edge, its middle given from the foot of the tree.</summary>
        void PlaceCrown(Chunk chunk, Tree tree, int x, int up, int z, float radius, float height, ushort leaves)
        {
            int reach = Mathf.CeilToInt(radius), rise = Mathf.CeilToInt(height);
            for (int dy = -rise; dy <= rise; dy++)
            for (int dz = -reach; dz <= reach; dz++)
            for (int dx = -reach; dx <= reach; dx++)
            {
                float edge = (dx * dx + dz * dz) / (radius * radius) + dy * dy / (height * height);
                if (edge > 1f - Random01(tree.WorldX + x + dx, tree.Y + up + dy, tree.WorldZ + z + dz, 60) * 0.35f) continue;
                SetIfInside(chunk, tree.X + x + dx, Lift + tree.Y + up + dy, tree.Z + z + dz, leaves, onlyAir: true);
            }
        }

        // Numbers

        /// <summary>Noise with two finer layers on top, from 0 to 1. Also uses the next two salts.</summary>
        float Hills(float x, float z, float scale, int salt)
        {
            x /= scale;
            z /= scale;
            // Each layer is turned a little, or the noise's square grid would show in the land.
            float x2 = x * 1.6f + z * 1.2f, z2 = z * 1.6f - x * 1.2f;
            float x3 = x2 * 1.6f + z2 * 1.2f, z3 = z2 * 1.6f - x2 * 1.2f;
            return Noise(x, z, salt) * 0.56f + Noise(x2, z2, salt + 1) * 0.29f + Noise(x3, z3, salt + 2) * 0.15f;
        }

        static float Smooth(float from, float to, float value)
        {
            float t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }
    }
}
