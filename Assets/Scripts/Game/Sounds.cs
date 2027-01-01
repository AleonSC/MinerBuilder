using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// Plays the files in Assets/Resources/Sounds by name. Files that only differ in a number at the end,
    /// such as stone_step_1 and stone_step_2, are one sound, and one of them is picked at random each time.
    /// </summary>
    public static class Sounds
    {
        const string VolumeKey = "Volume";
        /// <summary>Most short sounds at once. After that the oldest one stops.</summary>
        const int Voices = 24;
        const float PitchSpread = 0.07f;
        // Full volume up to the first distance, silent from the second on.
        const float Near = 3f, Far = 24f;

        static readonly Dictionary<string, List<AudioClip>> clips = new Dictionary<string, List<AudioClip>>();
        static readonly Dictionary<string, int> lastPlayed = new Dictionary<string, int>();
        static readonly AudioSource[] voices = new AudioSource[Voices];
        static int nextVoice;

        /// <summary>How loud the whole game is, from 0 to 1. Remembered between runs.</summary>
        public static float Volume
        {
            get => PlayerPrefs.GetFloat(VolumeKey, 0.8f);
            set
            {
                PlayerPrefs.SetFloat(VolumeKey, value);
                // Ears hear halves, not steps, so this makes the slider feel even.
                AudioListener.volume = value * value;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Load()
        {
            clips.Clear();
            lastPlayed.Clear();
            foreach (AudioClip clip in Resources.LoadAll<AudioClip>("Sounds"))
            {
                string name = NameOf(clip.name);
                if (!clips.TryGetValue(name, out List<AudioClip> same)) clips.Add(name, same = new List<AudioClip>());
                same.Add(clip);
            }

            // Stays when the scene changes, so the click that opens a world isn't cut off.
            var owner = new GameObject("Sounds");
            Object.DontDestroyOnLoad(owner);
            for (int i = 0; i < Voices; i++) voices[i] = AddSource("Voice", owner.transform);
            AudioListener.volume = Volume * Volume;
            AudioListener.pause = false;
        }

        /// <summary>The name of a sound without the number of its file.</summary>
        public static string NameOf(string file) => file.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9').TrimEnd('_');

        /// <summary>Plays a sound that comes from no place, also while the game is paused.</summary>
        public static void Play(string name, float volume = 1f, float pitch = 1f) => Play(name, Vector3.zero, volume, pitch, inWorld: false);

        /// <summary>Plays a sound somewhere in the world.</summary>
        public static void PlayAt(string name, Vector3 position, float volume = 1f, float pitch = 1f) => Play(name, position, volume, pitch, inWorld: true);

        static void Play(string name, Vector3 position, float volume, float pitch, bool inWorld)
        {
            // The same sound twice at the same moment would only be too loud.
            if (lastPlayed.TryGetValue(name, out int frame) && frame == Time.frameCount) return;
            lastPlayed[name] = Time.frameCount;
            if (!clips.TryGetValue(name, out List<AudioClip> same))
            {
                Debug.LogWarning($"There is no sound called {name} in Resources/Sounds");
                return;
            }

            AudioSource voice = voices[nextVoice];
            nextVoice = (nextVoice + 1) % Voices;
            voice.Stop();
            voice.clip = same[Random.Range(0, same.Count)];
            voice.volume = volume;
            voice.pitch = pitch * Random.Range(1f - PitchSpread, 1f + PitchSpread);
            voice.spatialBlend = inWorld ? 1f : 0f;
            voice.ignoreListenerPause = !inWorld;
            voice.transform.position = position;
            voice.Play();
        }

        /// <summary>Starts a sound that goes on forever, silent at first. Returns null if there is no file for it.</summary>
        public static AudioSource AddLoop(string name, Transform owner, bool inWorld)
        {
            if (!clips.TryGetValue(name, out List<AudioClip> same)) return null;
            AudioSource source = AddSource(name, owner);
            source.clip = same[0];
            source.loop = true;
            source.volume = 0f;
            source.spatialBlend = inWorld ? 1f : 0f;
            source.Play();
            return source;
        }

        static AudioSource AddSource(string name, Transform owner)
        {
            var child = new GameObject(name);
            child.transform.SetParent(owner, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = Near;
            source.maxDistance = Far;
            return source;
        }
    }
}
