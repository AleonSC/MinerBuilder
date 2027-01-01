using UnityEngine;

namespace MinerBuilder
{
    /// <summary>How far the player can see. Land is loaded as far as the fog reaches, so further costs more.</summary>
    public static class FogSetting
    {
        /// <summary>Where the fog can end, in blocks.</summary>
        public const float Nearest = 32f, Furthest = 248f, Default = 136f;

        const string Key = "FogEnd";
        /// <summary>How many blocks of land are loaded behind the end of the fog.</summary>
        const float Margin = 8f;

        /// <summary>Where the fog ends, in blocks. Remembered between runs.</summary>
        public static float End
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat(Key, Default), Nearest, Furthest);
            set => PlayerPrefs.SetFloat(Key, value);
        }

        /// <summary>The same as a slider shows it, from 0 to 1.</summary>
        public static float Slider
        {
            get => Mathf.InverseLerp(Nearest, Furthest, End);
            set => End = Mathf.Lerp(Nearest, Furthest, value);
        }

        /// <summary>How many chunks to load in every direction for fog that ends this many blocks away.</summary>
        public static int ChunksFor(float end) => Mathf.CeilToInt((end + Margin) / Chunk.Size);
    }
}
