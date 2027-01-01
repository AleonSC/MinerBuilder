using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Works out when the player makes a sound in water, and how loud.</summary>
    public sealed class WaterSounds
    {
        // A step down into the water makes no splash. A jump into it makes half of one.
        const float SoftFall = 2f, HardFall = 16f;
        const float WadeLength = 1.5f, StrokeLength = 2.2f;

        bool started, swam;
        float lastDepth, gone;

        /// <summary>
        /// Call this once a frame with how the player moved and how much of the body is in the water now.
        /// Returns the sound to play, or null.
        /// </summary>
        public string Next(Vector3 moved, float depth, float bodyHeight, float seconds, out float volume, out float pitch)
        {
            volume = pitch = 1f;
            bool wasWet = lastDepth > 0f || !started;
            bool wasSwimming = swam;
            started = true;
            lastDepth = depth;
            swam = depth > 0f && (swam || Swimming.IsSwimming(depth));

            if (depth <= 0f)
            {
                gone = 0f;
                volume = 0.7f;
                return wasSwimming ? "water_out" : null;
            }

            float fall = seconds > 0f ? -moved.y / seconds : 0f;
            if (!wasWet && fall > SoftFall)
            {
                gone = 0f;
                float force = Mathf.InverseLerp(SoftFall, HardFall, fall);
                volume = Mathf.Lerp(0.3f, 1f, force);
                // The bigger, the deeper.
                pitch = Mathf.Lerp(1.2f, 0.8f, force);
                return "water_splash";
            }

            bool swimming = Swimming.IsSwimming(depth);
            // Sinking makes no sound, and neither does bobbing at the surface.
            moved.y = 0f;
            gone += moved.magnitude;
            if (gone < (swimming ? StrokeLength : WadeLength)) return null;
            gone = 0f;
            bool under = depth >= bodyHeight;
            volume = under ? 0.25f : 0.45f;
            pitch = under ? 0.7f : swimming ? 1f : 1.2f;
            return "water_swim";
        }
    }
}
