using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// Sets the fog and the light for where the player's eyes are: as far away as the player likes outside, darker
    /// below the ground, blue and close under water, and nearly blind in lava.
    /// </summary>
    public sealed class AirView
    {
        static readonly Color WaterTint = new Color32(0x1F, 0x5C, 0x9E, 0xFF), LavaTint = new Color32(0xE0, 0x56, 0x10, 0xFF);
        static readonly Color CaveTint = new Color32(0x0B, 0x0B, 0x10, 0xFF);
        const float WaterFogEnd = 24f, LavaFogEnd = 2.5f;
        /// <summary>How much of the light from the sky is left deep below. Enough to find the way.</summary>
        const float CaveLight = 0.3f;
        const float FadePerSecond = 0.8f, LookInterval = 0.2f;

        readonly Camera camera;
        readonly Light sun;
        readonly Color sky, fog, above, side, below;
        readonly float sunlight;
        /// <summary>Where the fog starts, as a part of the distance to its end.</summary>
        readonly float fogStart;
        readonly float farClip;
        ushort shownLiquid;
        float shownEnd = -1f, shownDarkness;
        float darkness, wait;
        bool started;

        public AirView(Camera camera)
        {
            this.camera = camera;
            sun = RenderSettings.sun;
            sunlight = sun != null ? sun.intensity : 0f;
            sky = camera.backgroundColor;
            fog = RenderSettings.fogColor;
            above = RenderSettings.ambientSkyColor;
            side = RenderSettings.ambientEquatorColor;
            below = RenderSettings.ambientGroundColor;
            fogStart = RenderSettings.fogStartDistance / RenderSettings.fogEndDistance;
            farClip = camera.farClipPlane;
        }

        /// <summary>Call this once a frame.</summary>
        public void Show(VoxelWorld world, Vector3 eyes, float seconds)
        {
            wait -= seconds;
            if (wait <= 0f || !started)
            {
                wait = LookInterval;
                darkness = Underground.Darkness(world, eyes);
            }
            // Eyes need a moment to get used to it, but not when the game starts.
            float dark = started ? Mathf.MoveTowards(shownDarkness, darkness, FadePerSecond * seconds) : darkness;
            started = true;

            float end = FogSetting.End;
            ushort liquid = VoxelPhysics.LiquidAt(world, eyes);
            if (liquid == shownLiquid && end == shownEnd && dark == shownDarkness) return;
            shownLiquid = liquid;
            shownEnd = end;
            shownDarkness = dark;

            camera.farClipPlane = Mathf.Max(farClip, end);
            Color Shade(Color bright) => liquid == Blocks.Water ? Color.Lerp(WaterTint, WaterTint * 0.3f, dark)
                : liquid == Blocks.Lava ? LavaTint : Color.Lerp(bright, CaveTint, dark);
            camera.backgroundColor = Shade(sky);
            RenderSettings.fogColor = Shade(fog);
            RenderSettings.fogStartDistance = liquid == Blocks.Air ? fogStart * end : 0f;
            RenderSettings.fogEndDistance = liquid == Blocks.Water ? WaterFogEnd : liquid == Blocks.Lava ? LavaFogEnd : end;

            float light = Mathf.Lerp(1f, CaveLight, dark);
            RenderSettings.ambientSkyColor = above * light;
            RenderSettings.ambientEquatorColor = side * light;
            RenderSettings.ambientGroundColor = below * light;
            // Shadows end a little way off, and behind that the sun would shine on cave walls.
            if (sun != null) sun.intensity = sunlight * (1f - dark);
        }
    }
}
