using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// Finds the place for the village of each region. Looking for it and building it takes a while, and what comes out
    /// never changes, so all generators of the same world share them.
    /// </summary>
    public sealed class Villages
    {
        /// <summary>What the finder needs to know about a column of the land without villages.</summary>
        public struct Site
        {
            public Village.Land Land;
            public Region Region;
            /// <summary>Y of the water in this region. Village ground stays above it.</summary>
            public int WaterLevel;
        }

        struct Candidate
        {
            public Vector3Int Center;
            public int Turn;
            public float Score;
        }

        // Places are looked at this far from the middle of a region, and this far apart.
        const int Search = 104, Step = 8;
        // The ground is looked at this far around a place.
        const int Around = 40, Near = 24;
        const int Width = (Search + Around) / Step * 2 + 1;
        // Nothing may be changed by more than this near the middle.
        const int MostDug = 15;
        // In the first region, the village is this far from where the player starts.
        const float NearestToStart = 58f, FarthestFromStart = 135f;
        const int MostChecked = 200;
        const int MostShared = 64;

        static readonly Dictionary<Vector3Int, Lazy<Village>> shared = new Dictionary<Vector3Int, Lazy<Village>>();

        readonly int seed;
        readonly SeedNoise noise;
        readonly Func<int, int, Site> siteAt;
        readonly Func<int, int, Vector2Int> middleOf;
        readonly Func<Vector3Int, bool> isFree;
        readonly Func<int, int, Village.Land> landAt;

        /// <param name="middleOf">Gives the middle of a region's cell.</param>
        /// <param name="isFree">Says if a village can be at a place, as far as arches and mines go.</param>
        public Villages(int seed, Func<int, int, Site> siteAt, Func<int, int, Vector2Int> middleOf, Func<Vector3Int, bool> isFree)
        {
            this.seed = seed;
            this.siteAt = siteAt;
            this.middleOf = middleOf;
            this.isFree = isFree;
            landAt = (x, z) => siteAt(x, z).Land;
            noise = new SeedNoise(seed);
        }

        /// <summary>Lists the villages that get closer than this to a rectangle. Both corners are included.</summary>
        public void Find(int x0, int z0, int x1, int z1, int distance, List<Village> into)
        {
            into.Clear();
            int reach = Village.Reach + distance, farthest = (int)FarthestFromStart + reach;
            int first = Mathf.FloorToInt((x0 - farthest) / (float)Landscape.RegionSize), last = Mathf.CeilToInt((x1 + farthest) / (float)Landscape.RegionSize);
            int firstZ = Mathf.FloorToInt((z0 - farthest) / (float)Landscape.RegionSize), lastZ = Mathf.CeilToInt((z1 + farthest) / (float)Landscape.RegionSize);
            for (int cellZ = firstZ; cellZ <= lastZ; cellZ++)
            for (int cellX = first; cellX <= last; cellX++)
            {
                // Most regions are too far away, so nothing has to be searched there.
                Vector2Int middle = middleOf(cellX, cellZ);
                if (!IsWithin(middle.x, middle.y, farthest)) continue;
                Village village = VillageOf(cellX, cellZ);
                if (village != null && IsWithin(village.Center.x, village.Center.z, reach)) into.Add(village);
            }
            bool IsWithin(int x, int z, int far) => x >= x0 - far && x <= x1 + far && z >= z0 - far && z <= z1 + far;
        }

        /// <summary>The village in a region's cell, or null if there is no room for one.</summary>
        public Village VillageOf(int cellX, int cellZ)
        {
            var key = new Vector3Int(cellX, seed, cellZ);
            Lazy<Village> village;
            lock (shared)
            {
                if (!shared.TryGetValue(key, out village))
                {
                    // Whoever still needs an old one holds on to it or finds it again.
                    if (shared.Count >= MostShared) shared.Clear();
                    shared.Add(key, village = new Lazy<Village>(() => Look(cellX, cellZ), LazyThreadSafetyMode.ExecutionAndPublication));
                }
            }
            return village.Value;
        }

        /// <summary>Puts all of a village that is inside a chunk there.</summary>
        public void Stamp(Village village, Chunk chunk, Vector2Int coord) => village.Stamp(chunk, coord, landAt);

        /// <summary>Gets to know where the villagers of a village can go.</summary>
        public void Prepare(Village village) => village.Prepare(landAt);

        Village Look(int cellX, int cellZ)
        {
            Vector2Int middle = middleOf(cellX, cellZ);
            var sites = new Site[Width * Width];
            for (int z = 0; z < Width; z++)
            for (int x = 0; x < Width; x++)
                sites[z * Width + x] = siteAt(middle.x + x * Step - Search - Around, middle.y + z * Step - Search - Around);

            bool isStart = cellX == 0 && cellZ == 0;
            Region region = sites[Width * Width / 2].Region;
            var candidates = new List<Candidate>();
            for (int z = Around / Step; z < Width - Around / Step; z++)
            for (int x = Around / Step; x < Width - Around / Step; x++)
            {
                int worldX = middle.x + x * Step - Search - Around, worldZ = middle.y + z * Step - Search - Around;
                float fromStart = Mathf.Sqrt((float)worldX * worldX + (float)worldZ * worldZ);
                if (fromStart < NearestToStart || isStart && fromStart > FarthestFromStart) continue;
                if (Judge(sites, x, z, region, out Candidate candidate))
                {
                    candidate.Center.x = worldX;
                    candidate.Center.z = worldZ;
                    candidates.Add(candidate);
                }
            }
            candidates.Sort((a, b) => a.Score != b.Score ? a.Score.CompareTo(b.Score)
                : a.Center.x != b.Center.x ? a.Center.x.CompareTo(b.Center.x) : a.Center.z.CompareTo(b.Center.z));

            int tried = 0;
            foreach (Candidate candidate in candidates)
            {
                if (tried++ == MostChecked) break;
                Vector3Int center = candidate.Center;
                int turn = (int)(noise.Random01(cellX, 0, cellZ, 130) * 4f);
                if (region == Region.Blossom && !FindRiver(ref center, out turn) || !isFree(center)) continue;
                return Village.Create(region, seed, center, turn, landAt);
            }
            return null;
        }

        /// <summary>Says how much would have to change for a village in the middle of these columns. Less is better.</summary>
        static bool Judge(Site[] sites, int atX, int atZ, Region region, out Candidate candidate)
        {
            candidate = default;
            bool isRiver = region == Region.Blossom;
            Site middle = sites[atZ * Width + atX];
            if (middle.Region != region || isRiver && middle.Land.Water == 0) return false;

            var heights = new List<int>();
            const int steps = Around / Step;
            int strange = 0, wet = 0;
            for (int z = -steps; z <= steps; z++)
            for (int x = -steps; x <= steps; x++)
            {
                if (x * x + z * z > steps * steps) continue;
                Site site = sites[(atZ + z) * Width + atX + x];
                if (site.Region != region) strange++;
                if (site.Land.Water > 0) wet++;
                heights.Add(site.Land.Ground);
            }
            if (strange > 6) return false;
            heights.Sort();
            int level = isRiver ? middle.WaterLevel + 2 : Math.Max(heights[heights.Count / 2], middle.WaterLevel + 2);

            float score = strange * 3f + (isRiver ? 0f : wet * 2f);
            for (int z = -steps; z <= steps; z++)
            for (int x = -steps; x <= steps; x++)
            {
                int away = x * x + z * z;
                if (away > steps * steps) continue;
                Village.Land land = sites[(atZ + z) * Width + atX + x].Land;
                // Villages at a river only dig.
                int change = isRiver ? Math.Max(land.Ground - level, 0) : Math.Abs(land.Ground - level);
                if (!isRiver && away * Step * Step <= Near * Near && change > MostDug) return false;
                score += change * change * 0.05f;
            }
            // Villages in the mountains look best in the snow.
            if (region == Region.Peaks && level < PeaksVillage.SnowLine) score += 60f;
            candidate = new Candidate { Center = new Vector3Int(0, level, 0), Score = score };
            return true;
        }

        /// <summary>Moves a place to the middle of the river and finds out which way that goes.</summary>
        bool FindRiver(ref Vector3Int center, out int turn)
        {
            Vector3Int start = center;
            int water = landAt(start.x, start.z).Water;
            for (turn = 0; turn < 2; turn++)
            {
                int way = turn;
                Village.Land LandAt(int x, int along) => landAt(start.x + (way == 0 ? x : along), start.z + (way == 0 ? along : -x));
                bool IsWet(int x, int along) => LandAt(x, along).Water > 0;
                // The bridge and the decks need banks that aren't far below the water.
                bool IsLow(int x, int along)
                {
                    Village.Land land = LandAt(x, along);
                    return land.Water == 0 && land.Ground < water - 1;
                }
                int middle = 0;
                if (!BlossomVillage.FindBanks(IsWet, 0, ref middle, out int west, out int east) || east - west < 7) continue;
                int from = middle;
                bool goesOn = true;
                for (int side = -1; side <= 1 && goesOn; side += 2)
                {
                    middle = from;
                    for (int step = 1; step <= BlossomVillage.River && goesOn; step++)
                        goesOn = BlossomVillage.FindBanks(IsWet, side * step, ref middle, out west, out east) && Math.Abs(middle - from) <= 18
                            && !IsLow(west - 4, side * step) && !IsLow(west - 12, side * step) && !IsLow(east + 4, side * step) && !IsLow(east + 12, side * step);
                }
                if (!goesOn) continue;
                center += turn == 0 ? new Vector3Int(from, 0, 0) : new Vector3Int(0, 0, -from);
                return true;
            }
            return false;
        }
    }
}
