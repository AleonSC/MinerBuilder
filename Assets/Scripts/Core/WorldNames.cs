using System;
using System.Collections.Generic;

namespace MinerBuilder
{
    /// <summary>Which names a world can have. Each one is also a folder name, so the same rules hold on every system.</summary>
    public static class WorldNames
    {
        public const int MaxLength = 32;
        const string NotAllowed = "\\/:*?\"<>|";

        // Windows keeps these for devices, also with something after a dot.
        static readonly string[] Reserved =
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
        };

        public static bool IsAllowed(char letter) => !char.IsControl(letter) && NotAllowed.IndexOf(letter) < 0;

        /// <summary>Takes off spaces and dots at the ends, which Windows drops or which hide the folder.</summary>
        public static string Clean(string name) => name.Trim(' ', '.');

        /// <summary>Why a cleaned name can't be used, for the player to read. Empty if it can.</summary>
        public static string Problem(string name, IEnumerable<string> taken)
        {
            if (name == "") return "Give the world a name.";
            if (name.Length > MaxLength) return $"Use {MaxLength} letters or fewer.";
            foreach (char letter in name)
                if (!IsAllowed(letter)) return $"A name can't have any of these: {NotAllowed}";
            if (Has(Reserved, name.Split('.')[0].TrimEnd())) return "That name is reserved by Windows.";
            return Has(taken, name) ? "You already have a world with that name." : "";
        }

        /// <summary>The first of World 1, World 2 and so on that is free.</summary>
        public static string Free(IReadOnlyCollection<string> taken)
        {
            int number = 1;
            while (Has(taken, $"World {number}")) number++;
            return $"World {number}";
        }

        // Windows and macOS treat names that differ only in capitals as the same folder.
        static bool Has(IEnumerable<string> names, string name)
        {
            foreach (string other in names)
                if (string.Equals(other, name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
    }
}
