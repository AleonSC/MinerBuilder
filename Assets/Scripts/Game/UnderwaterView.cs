using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Turns everything blue and hazy while the player's eyes are under water.</summary>
    public sealed class UnderwaterView
    {
        static readonly Color Tint = new Color32(0x1F, 0x5C, 0x9E, 0xFF);
        const float FogStart = 0f, FogEnd = 24f;

        readonly Camera camera;
        readonly Color sky, fog;
        readonly float fogStart, fogEnd;
        bool shown;

        public UnderwaterView(Camera camera)
        {
            this.camera = camera;
            sky = camera.backgroundColor;
            fog = RenderSettings.fogColor;
            fogStart = RenderSettings.fogStartDistance;
            fogEnd = RenderSettings.fogEndDistance;
        }

        public void Show(bool underwater)
        {
            if (underwater == shown) return;
            shown = underwater;
            camera.backgroundColor = underwater ? Tint : sky;
            RenderSettings.fogColor = underwater ? Tint : fog;
            RenderSettings.fogStartDistance = underwater ? FogStart : fogStart;
            RenderSettings.fogEndDistance = underwater ? FogEnd : fogEnd;
        }
    }
}
