using System;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// Where tall grass grows, when it comes up and how tall it gets. All of it follows from the seed, the place and the
    /// age of the world, so land that nobody changed can be made again at any age without saving it.
    /// </summary>
    public sealed class GrassPatches
    {
        /// <summary>How many seconds patches take to reach their full size, and how many pass between two stages of a plant.</summary>
        const double SpreadSeconds = 5400;
        const float FastestStage = 180f, SlowestStage = 420f;

        const float PatchSize = 13f;
        // Patches are where smooth noise is above a level. That level goes down from the first to the second of these.
        const float StartLevel = 0.6f, EndLevel = 0.38f;
        // How much chance frays the edge of a patch.
        const float Ragged = 0.24f;
        // The part of the ground inside a patch that stays open.
        const float Gaps = 0.25f;

        readonly SeedNoise noise;

        public GrassPatches(int seed) => noise = new SeedNoise(seed);

        /// <summary>The plant that grows on a kind of ground, or air if none does.</summary>
        public static ushort PlantOn(ushort ground)
        {
            switch (ground)
            {
                case Blocks.Grass:
                case Blocks.DaisyGrass:
                case Blocks.LavenderGrass:
                case Blocks.PetalGrass: return Blocks.TallGrass;
                case Blocks.TilledSoil:
                case Blocks.GoldenGrass: return Blocks.GoldenTallGrass;
                default: return Blocks.Air;
            }
        }

        /// <summary>Puts the grass on fresh land that is there from the start, each in a stage of its own.</summary>
        public void Plant(Chunk chunk, Vector2Int coord)
        {
            for (int column = 0; column < Chunk.Size * Chunk.Size; column++)
            {
                Vector2Int spot = SpotOf(coord, column);
                if (SproutsAt(spot, out int tallest) > 0) continue;
                if (!FindGround(chunk, column, out Vector3Int place, out ushort plant) || chunk[place.x, place.y, place.z] != Blocks.Air) continue;
                chunk.SetPlant(place.x, place.y, place.z, plant, 1 + (int)(noise.Random01(spot.x, 0, spot.y, 124) * tallest));
            }
        }

        /// <summary>
        /// Lets the plants of a chunk grow from the age they have to another one. Doing that in one go or in many small
        /// steps comes to the same. Returns true if anything changed.
        /// </summary>
        public bool Grow(Chunk chunk, Vector2Int coord, double age)
        {
            double from = chunk.GrownUntil;
            if (age <= from) return false;
            chunk.GrownUntil = age;
            bool changed = false;
            for (int column = 0; column < Chunk.Size * Chunk.Size; column++)
            {
                Vector2Int spot = SpotOf(coord, column);
                // Mostly there is nothing to do yet, so that is found out first.
                if (Steps(spot, from, age) == 0) continue;
                double sprouts = SproutsAt(spot, out int tallest);
                if (!FindGround(chunk, column, out Vector3Int place, out ushort plant)) continue;
                // Fields grow everywhere, and to their full height.
                if (chunk[place.x, place.y - 1, place.z] == Blocks.TilledSoil) (sprouts, tallest) = (0, Growth.Stages);
                if (sprouts >= age) continue;

                int stage = chunk.GetStage(place.x, place.y, place.z);
                if (stage == 0 && chunk[place.x, place.y, place.z] != Blocks.Air || stage >= tallest) continue;
                long steps = stage > 0 ? Steps(spot, from, age) : Steps(spot, Math.Max(from, sprouts), age);
                if (steps == 0) continue;
                chunk.SetPlant(place.x, place.y, place.z, plant, (int)Math.Min(stage + steps, tallest));
                changed = true;
            }
            return changed;
        }

        static Vector2Int SpotOf(Vector2Int coord, int column) =>
            new Vector2Int(coord.x * Chunk.Size + (column & Chunk.Mask), coord.y * Chunk.Size + (column >> Chunk.Bits));

        /// <summary>How many times a plant at a spot takes its next step between two ages.</summary>
        long Steps(Vector2Int spot, double from, double to)
        {
            double seconds = Mathf.Lerp(FastestStage, SlowestStage, noise.Random01(spot.x, 0, spot.y, 120));
            double start = noise.Random01(spot.x, 0, spot.y, 121);
            return (long)Math.Floor(to / seconds + start) - (long)Math.Floor(from / seconds + start);
        }

        /// <summary>The age of the world from which grass comes up at a spot: 0 if it starts out there and endless if it never does.</summary>
        double SproutsAt(Vector2Int spot, out int tallest)
        {
            tallest = 0;
            if (noise.Random01(spot.x, 0, spot.y, 122) < Gaps) return double.PositiveInfinity;
            float level = noise.Smooth(spot.x / PatchSize, spot.y / PatchSize, 123) + (noise.Random01(spot.x, 1, spot.y, 122) - 0.5f) * Ragged;
            if (level < EndLevel) return double.PositiveInfinity;
            // The tallest stand in the middle of a patch.
            float inside = Mathf.Clamp01((level - EndLevel) / 0.4f);
            tallest = Mathf.Clamp(1 + (int)(inside * 3f + noise.Random01(spot.x, 2, spot.y, 122) * 2.5f), 1, Growth.Stages);
            return Math.Max(0, (StartLevel - level) / (StartLevel - EndLevel) * SpreadSeconds);
        }

        /// <summary>
        /// Finds the place on top of the highest ground in a column, if something grows there. Leaves let enough light
        /// through, but nothing grows under a roof.
        /// </summary>
        static bool FindGround(Chunk chunk, int column, out Vector3Int place, out ushort plant)
        {
            place = new Vector3Int(column & Chunk.Mask, 0, column >> Chunk.Bits);
            plant = Blocks.Air;
            for (int y = chunk.Layers - 1; y >= 0; y--)
            {
                ushort id = chunk.At((y << (Chunk.Bits * 2)) | column);
                if (id == Blocks.Air) continue;
                BlockType block = Blocks.Get(id);
                if (block.IsLiquid) return false;
                if (!block.StopsLight) continue;
                place.y = y + 1;
                plant = PlantOn(id);
                return plant != Blocks.Air && place.y < Chunk.Height;
            }
            return false;
        }
    }
}
