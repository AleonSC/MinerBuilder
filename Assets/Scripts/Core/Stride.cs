using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// Counts the steps of someone walking, and how the head bobs along: lowest when a foot comes down, and over
    /// to the side of the foot it stands on in between.
    /// </summary>
    public sealed class Stride
    {
        /// <summary>How far one step goes, in blocks.</summary>
        public const float Length = 2.1f;
        /// <summary>The furthest the head bobs at walking speed, in blocks. Faster bobs more, up to <see cref="MaxStrength"/> times this.</summary>
        public const float Dip = 0.05f, Sway = 0.03f;
        public const float MaxStrength = 1.3f;

        const float WalkSpeed = 4.5f;
        /// <summary>How fast the bob comes and goes, in strength per second.</summary>
        const float Fade = 6f;
        // The first step comes soon after setting off.
        const float Start = Length * 0.6f;

        float walked = Start, strength;
        float side = 1f;

        /// <summary>How far the head is from where it rests: to the right, and up. It never goes above its rest.</summary>
        public Vector2 Bob
        {
            get
            {
                float step = walked / Length;
                return new Vector2(
                    side * Sway * Mathf.Sin(step * Mathf.PI),
                    -Dip * 0.5f * (1f + Mathf.Cos(step * 2f * Mathf.PI))) * strength;
            }
        }

        /// <summary>Moves on by this many blocks over the ground. Returns true when a foot comes down.</summary>
        public bool Tick(float moved, bool grounded, float seconds)
        {
            if (seconds <= 0f) return false;
            float wanted = grounded ? Mathf.Min(moved / seconds / WalkSpeed, MaxStrength) : 0f;
            strength = Mathf.MoveTowards(strength, wanted, Fade * seconds);
            // Starts over only once the bob is gone, so nothing jumps. Coming down after a while in the air is a step.
            if (strength <= 0f) walked = grounded ? Start : 0f;
            if (!grounded) return false;

            walked += moved;
            if (walked < Length) return false;
            walked -= Length;
            side = -side;
            return true;
        }
    }
}
