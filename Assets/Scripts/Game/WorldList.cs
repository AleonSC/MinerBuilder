using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>The player's worlds. Each is a folder in Worlds inside the game's save folder.</summary>
    public static class WorldList
    {
        const string CurrentKey = "World";

        static string Root => Path.Combine(Application.persistentDataPath, "Worlds");

        /// <summary>The world to open when the scene loads.</summary>
        public static string Current
        {
            get => PlayerPrefs.GetString(CurrentKey, "World 1");
            set
            {
                PlayerPrefs.SetString(CurrentKey, value);
                PlayerPrefs.Save();
            }
        }

        public static string PathOf(string world) => Path.Combine(Root, world);

        /// <summary>Every saved world, plus the open one.</summary>
        public static List<string> All()
        {
            var names = new List<string>();
            if (Directory.Exists(Root))
                foreach (string folder in Directory.GetDirectories(Root)) names.Add(Path.GetFileName(folder));
            if (!names.Contains(Current)) names.Add(Current);

            // Shorter first puts World 2 before World 10.
            names.Sort((a, b) => a.Length != b.Length ? a.Length.CompareTo(b.Length) : string.Compare(a, b, StringComparison.OrdinalIgnoreCase));
            return names;
        }

        public static string NewName()
        {
            List<string> taken = All();
            int number = 1;
            while (taken.Contains($"World {number}")) number++;
            return $"World {number}";
        }
    }
}
