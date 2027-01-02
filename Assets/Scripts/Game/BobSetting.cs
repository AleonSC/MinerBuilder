using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Whether the view bobs while walking. Some people get sick from it, so it can be turned off.</summary>
    public static class BobSetting
    {
        /// <summary>Off comes first, as in other settings.</summary>
        public static readonly string[] Names = { "Off", "On" };

        const string Key = "HeadBob";

        /// <summary>Remembered between runs.</summary>
        public static bool On
        {
            get => PlayerPrefs.GetInt(Key, 1) != 0;
            set => PlayerPrefs.SetInt(Key, value ? 1 : 0);
        }
    }
}
