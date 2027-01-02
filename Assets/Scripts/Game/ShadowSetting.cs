using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MinerBuilder
{
    /// <summary>
    /// How good the sun's shadows look. Blocks are drawn again for every step of detail, so fewer steps that end
    /// sooner run faster. How dark caves are doesn't depend on this, see <see cref="Lighting"/>.
    /// </summary>
    public static class ShadowSetting
    {
        /// <summary>What makes shadows good and slow.</summary>
        public struct Detail
        {
            /// <summary>How many blocks away shadows end. 0 for none at all.</summary>
            public float Distance;
            /// <summary>Near shadows are sharper than far ones, in this many steps.</summary>
            public int Steps;
            /// <summary>Pixels along each edge of the picture that the shadows come from.</summary>
            public int Resolution;
        }

        /// <summary>From the fastest to the best looking.</summary>
        public static readonly string[] Names = { "Off", "Low", "Medium", "High" };
        public static int Best => Names.Length - 1;

        const string Key = "Shadows";

        static UniversalRenderPipelineAsset asset;
        // What is set in the project, which is also the best level.
        static Detail full;

        /// <summary>A place in <see cref="Names"/>. Remembered between runs.</summary>
        public static int Level
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(Key, Best), 0, Best);
            set
            {
                PlayerPrefs.SetInt(Key, Mathf.Clamp(value, 0, Best));
                Use(DetailOf(Level, full));
            }
        }

        /// <summary>What a level stands for. None is ever better than the best one.</summary>
        public static Detail DetailOf(int level, Detail best)
        {
            if (level >= Best) return best;
            Detail detail = level switch
            {
                2 => new Detail { Distance = 50f, Steps = 2, Resolution = 2048 },
                1 => new Detail { Distance = 30f, Steps = 1, Resolution = 1024 },
                _ => new Detail { Distance = 0f, Steps = 1, Resolution = 1024 },
            };
            detail.Distance = Mathf.Min(detail.Distance, best.Distance);
            detail.Steps = Mathf.Min(detail.Steps, best.Steps);
            detail.Resolution = Mathf.Min(detail.Resolution, best.Resolution);
            return detail;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Load()
        {
            asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset == null) return;
            full = new Detail { Distance = asset.shadowDistance, Steps = asset.shadowCascadeCount, Resolution = asset.mainLightShadowmapResolution };
            Application.quitting += Restore;
            Use(DetailOf(Level, full));
        }

        // In the editor the asset outlives the game, so it must not keep what the player picked.
        static void Restore()
        {
            Application.quitting -= Restore;
            Use(full);
        }

        static void Use(Detail detail)
        {
            if (asset == null) return;
            asset.shadowDistance = detail.Distance;
            asset.shadowCascadeCount = detail.Steps;
            asset.mainLightShadowmapResolution = detail.Resolution;
        }
    }
}
