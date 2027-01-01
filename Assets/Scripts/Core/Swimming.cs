using UnityEngine;

namespace MinerBuilder
{
    /// <summary>How the player goes up and down in water and lava. Depth is how much of the body is in it, in blocks.</summary>
    public static class Swimming
    {
        /// <summary>Walking becomes swimming when the water is deeper than this.</summary>
        const float MinDepth = 0.7f;
        /// <summary>How deep the body lies when it floats, with the head out.</summary>
        const float FloatDepth = 0.9f;
        const float Speed = 3.5f, SinkSpeed = 1.2f;
        /// <summary>How much slower the player gets around.</summary>
        public const float Slowdown = 0.65f;
        /// <summary>Lava is thick, so it is slower again.</summary>
        public const float LavaSlowdown = 0.5f;

        public static bool IsSwimming(float depth) => depth > MinDepth;

        /// <summary>True if going up should be a jump: from the bottom of shallow water, or out of it against the shore.</summary>
        public static bool CanJump(float depth, bool grounded, bool pushing) =>
            depth < FloatDepth + 0.3f && (grounded || pushing && depth > 0f);

        /// <summary>The next upward speed of someone swimming.</summary>
        public static float Rise(float speed, float depth, bool up, bool down, float gravity, float seconds)
        {
            float wanted = up ? Speed * Mathf.Clamp((depth - FloatDepth) * 2f, -1f, 1f) : down ? -Speed : -SinkSpeed;
            // Water stops a fast dive sooner.
            return Mathf.MoveTowards(speed, wanted, Mathf.Max(gravity, Mathf.Abs(speed - wanted) * 6f) * seconds);
        }
    }
}
