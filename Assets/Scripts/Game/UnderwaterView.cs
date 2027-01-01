using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Sets the fog: as far away as the player likes, or blue and close while their eyes are under water.</summary>
    public sealed class UnderwaterView
    {
        static readonly Color Tint = new Color32(0x1F, 0x5C, 0x9E, 0xFF);
        const float FogStart = 0f, FogEnd = 24f;

        readonly Camera camera;
        readonly Color sky, fog;
        /// <summary>Where the fog starts, as a part of the distance to its end.</summary>
        readonly float fogStart;
        readonly float farClip;
        bool shown;
        float shownEnd = -1f;

        public UnderwaterView(Camera camera)
        {
            this.camera = camera;
            sky = camera.backgroundColor;
            fog = RenderSettings.fogColor;
            fogStart = RenderSettings.fogStartDistance / RenderSettings.fogEndDistance;
            farClip = camera.farClipPlane;
        }

        public void Show(bool underwater)
        {
            float end = FogSetting.End;
            if (underwater == shown && end == shownEnd) return;
            shown = underwater;
            shownEnd = end;
            camera.farClipPlane = Mathf.Max(farClip, end);
            camera.backgroundColor = underwater ? Tint : sky;
            RenderSettings.fogColor = underwater ? Tint : fog;
            RenderSettings.fogStartDistance = underwater ? FogStart : fogStart * end;
            RenderSettings.fogEndDistance = underwater ? FogEnd : end;
        }
    }
}
