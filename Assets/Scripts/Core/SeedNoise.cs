using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Random numbers that depend only on the seed and a position. Each use has its own salt, so none of them line up.</summary>
    public readonly struct SeedNoise
    {
        readonly int seed;

        public SeedNoise(int seed)
        {
            this.seed = seed;
        }

        /// <summary>Smooth noise from 0 to 1.</summary>
        public float Smooth(float x, float z, int salt)
        {
            int x0 = Mathf.FloorToInt(x), z0 = Mathf.FloorToInt(z);
            float tx = x - x0, tz = z - z0;
            tx = tx * tx * (3f - 2f * tx);
            tz = tz * tz * (3f - 2f * tz);
            float near = Mathf.Lerp(Random01(x0, 0, z0, salt), Random01(x0 + 1, 0, z0, salt), tx);
            float far = Mathf.Lerp(Random01(x0, 0, z0 + 1, salt), Random01(x0 + 1, 0, z0 + 1, salt), tx);
            return Mathf.Lerp(near, far, tz);
        }

        /// <summary>Smooth noise from 0 to 1 that also changes with height.</summary>
        public float Smooth(float x, float y, float z, int salt)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y), z0 = Mathf.FloorToInt(z);
            float tx = x - x0, ty = y - y0, tz = z - z0;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            tz = tz * tz * (3f - 2f * tz);
            float low = Mathf.Lerp(
                Mathf.Lerp(Random01(x0, y0, z0, salt), Random01(x0 + 1, y0, z0, salt), tx),
                Mathf.Lerp(Random01(x0, y0, z0 + 1, salt), Random01(x0 + 1, y0, z0 + 1, salt), tx), tz);
            float high = Mathf.Lerp(
                Mathf.Lerp(Random01(x0, y0 + 1, z0, salt), Random01(x0 + 1, y0 + 1, z0, salt), tx),
                Mathf.Lerp(Random01(x0, y0 + 1, z0 + 1, salt), Random01(x0 + 1, y0 + 1, z0 + 1, salt), tx), tz);
            return Mathf.Lerp(low, high, ty);
        }

        /// <summary>A fixed random number from 0 up to 1 for each position.</summary>
        public float Random01(int x, int y, int z, int salt)
        {
            unchecked
            {
                uint h = (uint)(seed + salt * 1013);
                h = (h ^ (uint)x) * 0x9E3779B1u; h ^= h >> 15;
                h = (h ^ (uint)y) * 0x85EBCA77u; h ^= h >> 13;
                h = (h ^ (uint)z) * 0xC2B2AE3Du; h ^= h >> 16;
                h *= 0x27D4EB2Fu; h ^= h >> 15;
                return (h >> 8) / 16777216f;
            }
        }
    }
}
