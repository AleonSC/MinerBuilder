using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Sets the fog: as far away as the player likes, or blue and close while their eyes are under water.</summary>
    public sealed class UnderwaterView
    {
        static readonly Color Tint = new Color32(0x1F, 0x5C, 0x9E, 0xFF);
        const float FogStart = 0f, FogEnd = 24f;
        const string DistanceKey = "FogDistance";
        /// <summary>Where the fog ends, in blocks, at the lowest setting. The scene's own fog is the highest.</summary>
        const float NearestEnd = 32f;

        readonly Camera camera;
        readonly Color sky, fog;
        readonly float fogStart, fogEnd;
        bool shown;
        float shownDistance = -1f;

        /// <summary>How far away the fog is, from 0 to 1. Remembered between runs.</summary>
        public static float Distance
        {
            // The scene's fog hides the edge of the loaded chunks, so it can come closer but not go further.
            get => PlayerPrefs.GetFloat(DistanceKey, 1f);
            set => PlayerPrefs.SetFloat(DistanceKey, value);
        }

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
            float distance = Distance;
            if (underwater == shown && distance == shownDistance) return;
            shown = underwater;
            shownDistance = distance;
            float end = Mathf.Lerp(NearestEnd, fogEnd, distance);
            camera.backgroundColor = underwater ? Tint : sky;
            RenderSettings.fogColor = underwater ? Tint : fog;
            RenderSettings.fogStartDistance = underwater ? FogStart : fogStart * end / fogEnd;
            RenderSettings.fogEndDistance = underwater ? FogEnd : end;
        }
    }
}
