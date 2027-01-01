using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// Decides which biome is where. The world is split into areas of about <see cref="AreaSize"/> blocks with
    /// wavy borders. Each area gets a random biome, and the ground changes gradually from one to the next.
    /// </summary>
    public sealed class BiomeMap
    {
        const int AreaSize = 192;
        /// <summary>How far the ground of two areas mixes around their border. More than 36 would need a wider search in <see cref="At"/>.</summary>
        const float BlendWidth = 32f;
        const float Waviness = 16f;

        readonly SeedNoise noise;
        readonly IReadOnlyList<Biome> biomes;
        readonly float[] distances = new float[9];
        readonly Biome[] nearby = new Biome[9];

        public BiomeMap(int seed, IReadOnlyList<Biome> biomes)
        {
            noise = new SeedNoise(seed);
            this.biomes = biomes;
        }

        /// <summary>The biome of a column, and the shape of the ground there with nearby biomes mixed in.</summary>
        public Biome At(int x, int z, out Relief relief)
        {
            if (biomes.Count == 1)
            {
                relief = biomes[0].Relief;
                return biomes[0];
            }

            float px = x + (noise.Smooth(x / 64f, z / 64f, 11) * 2f - 1f) * Waviness;
            float pz = z + (noise.Smooth(x / 64f, z / 64f, 12) * 2f - 1f) * Waviness;
            int areaX = Mathf.FloorToInt(px / AreaSize), areaZ = Mathf.FloorToInt(pz / AreaSize);

            // A column belongs to the area with the nearest center.
            int nearest = 0;
            for (int i = 0; i < nearby.Length; i++)
            {
                int ax = areaX + i % 3 - 1, az = areaZ + i / 3 - 1;
                // Centers stay in the middle half of their square, so the nearest is always among these nine.
                float dx = (ax + 0.25f + noise.Random01(ax, 0, az, 10) * 0.5f) * AreaSize - px;
                float dz = (az + 0.25f + noise.Random01(ax, 1, az, 10) * 0.5f) * AreaSize - pz;
                distances[i] = Mathf.Sqrt(dx * dx + dz * dz);
                nearby[i] = biomes[(int)(noise.Random01(ax, 2, az, 10) * biomes.Count)];
                if (distances[i] < distances[nearest]) nearest = i;
            }

            relief = default;
            float total = 0f;
            for (int i = 0; i < nearby.Length; i++)
            {
                float weight = 1f - (distances[i] - distances[nearest]) / BlendWidth;
                if (weight <= 0f) continue;
                weight = weight * weight * (3f - 2f * weight);
                relief.Base += nearby[i].Relief.Base * weight;
                relief.Hills += nearby[i].Relief.Hills * weight;
                relief.Bumps += nearby[i].Relief.Bumps * weight;
                total += weight;
            }
            relief.Base /= total;
            relief.Hills /= total;
            relief.Bumps /= total;
            return nearby[nearest];
        }
    }
}
