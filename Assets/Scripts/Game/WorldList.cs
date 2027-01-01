using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MinerBuilder
{
    /// <summary>The player's worlds. Each is a folder in Worlds inside the game's save folder.</summary>
    public static class WorldList
    {
        const string CurrentKey = "World";
        const string GameScene = "Game";
        const string MenuScene = "MainMenu";

        static string Root => Path.Combine(Application.persistentDataPath, "Worlds");

        /// <summary>The world the game scene opens.</summary>
        public static string Current
        {
            get => PlayerPrefs.GetString(CurrentKey, "World 1");
            private set
            {
                PlayerPrefs.SetString(CurrentKey, value);
                PlayerPrefs.Save();
            }
        }

        public static string PathOf(string world) => Path.Combine(Root, world);

        /// <summary>Starts playing a world. A name that isn't saved yet makes a new one.</summary>
        public static void Open(string world)
        {
            Current = world;
            SceneManager.LoadScene(GameScene);
        }

        /// <summary>Goes back to the main menu. Save first.</summary>
        public static void Leave() => SceneManager.LoadScene(MenuScene);

        /// <summary>Every saved world, the last one played first.</summary>
        public static List<string> All()
        {
            var names = new List<string>();
            if (!Directory.Exists(Root)) return names;
            foreach (string folder in Directory.GetDirectories(Root)) names.Add(Path.GetFileName(folder));

            var played = new Dictionary<string, DateTime>();
            foreach (string name in names) played[name] = LastPlayed(name);
            names.Sort((a, b) => played[a] != played[b] ? played[b].CompareTo(played[a]) : string.Compare(a, b, StringComparison.OrdinalIgnoreCase));
            return names;
        }

        /// <summary>When the world was last saved.</summary>
        public static DateTime LastPlayed(string world) => WorldFolder.LastSaved(PathOf(world));

        /// <summary>Deletes a world for good. Returns false, with the reason in the console, if some of it is still there.</summary>
        public static bool Delete(string world)
        {
            try
            {
                Directory.Delete(PathOf(world), recursive: true);
                return true;
            }
            catch (Exception e) when (WorldFolder.IsFileProblem(e))
            {
                Debug.LogError($"Couldn't delete {world}: {e}");
                return false;
            }
        }
    }
}
