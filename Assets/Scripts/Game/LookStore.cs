using System;
using System.IO;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// Keeps the player's looks and choices between runs. Each look is a PNG in
    /// Looks/(block name) inside the game's save folder: 48x16 for top, side and bottom from left
    /// to right, or 16x16 to use one picture on every face.
    /// </summary>
    public static class LookStore
    {
        const int Size = BlockAtlas.TileSize;

        static string Folder(ushort block) =>
            Path.Combine(Application.persistentDataPath, "Looks", Blocks.Get(block).Name);

        static string ChoiceKey(ushort block) => "Look." + Blocks.Get(block).Name;

        /// <summary>Adds every saved look and puts back the look each kind of block was using.</summary>
        public static void Load(BlockLooks looks, BlockAtlas atlas)
        {
            for (ushort block = 1; block < Blocks.Count; block++)
            {
                if (Directory.Exists(Folder(block)))
                {
                    string[] files = Directory.GetFiles(Folder(block), "*.png");
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                    foreach (string file in files) LoadFile(looks, atlas, block, file);
                }

                int chosen = looks.IndexOf(block, PlayerPrefs.GetString(ChoiceKey(block), ""));
                if (chosen >= 0) looks.SetCurrent(block, chosen);
            }
        }

        public static void SaveChoices(BlockLooks looks)
        {
            for (ushort block = 1; block < Blocks.Count; block++)
                PlayerPrefs.SetString(ChoiceKey(block), looks.For(block)[looks.GetCurrent(block)].Name);
            PlayerPrefs.Save();
        }

        /// <summary>Writes a look to disk. Returns false, with the reason in the console, if that fails.</summary>
        public static bool SaveLook(ushort block, string name, LookDraft draft)
        {
            var image = new Texture2D(Size * LookDraft.Faces, Size, TextureFormat.RGBA32, false);
            try
            {
                for (int face = 0; face < LookDraft.Faces; face++)
                    image.SetPixels32(face * Size, 0, Size, Size, draft.GetFace(face));
                Directory.CreateDirectory(Folder(block));
                File.WriteAllBytes(Path.Combine(Folder(block), name + ".png"), image.EncodeToPNG());
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogError($"Couldn't save the look '{name}': {e.Message}");
                return false;
            }
            finally
            {
                UnityEngine.Object.Destroy(image);
            }
        }

        static void LoadFile(BlockLooks looks, BlockAtlas atlas, ushort block, string file)
        {
            string name = Path.GetFileNameWithoutExtension(file);
            var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            bool wide = image.LoadImage(File.ReadAllBytes(file)) && image.height == Size && image.width == Size * LookDraft.Faces;
            // Only plants and glass may have see-through pixels.
            bool holes = Blocks.Get(block).HasHoles;
            bool square = image.height == Size && image.width == Size;

            if (!wide && !square)
                Debug.LogWarning($"Skipped {file}: a look must be 48x16 or 16x16 pixels.");
            else if (looks.IndexOf(block, name) >= 0)
                Debug.LogWarning($"Skipped {file}: {Blocks.Get(block).Name} already has a look with that name.");
            else
            {
                int index = looks.AddCustom(block, name);
                if (index < 0) Debug.LogWarning($"Skipped {file}: there is no room for more looks.");
                else atlas.SetLook(looks.For(block)[index], Face(image, 0, holes), Face(image, wide ? 1 : 0, holes), Face(image, wide ? 2 : 0, holes));
            }
            UnityEngine.Object.Destroy(image);
        }

        static Color32[] Face(Texture2D image, int face, bool holes)
        {
            var pixels = new Color32[Size * Size];
            Color32[] all = image.GetPixels32();
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                Color32 color = all[y * image.width + face * Size + x];
                color.a = holes && color.a < 128 ? (byte)0 : (byte)255;
                pixels[y * Size + x] = color;
            }
            return pixels;
        }
    }
}
