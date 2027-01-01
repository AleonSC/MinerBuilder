using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Draws the picture behind the main menu: a slice through a little world, made of the game's own blocks.</summary>
    public static class MenuLandscape
    {
        const int Width = 20, Height = 12;
        const int Tile = BlockAtlas.TileSize;

        static readonly Color32 Sky = new Color32(0x9C, 0xC8, 0xEA, 0xFF);
        // How many blocks are filled in each column.
        static readonly int[] Ground = { 5, 5, 5, 5, 6, 6, 5, 4, 4, 3, 3, 3, 3, 4, 4, 5, 5, 5, 6, 6 };
        static readonly Vector2Int[] Coal = { new Vector2Int(1, 1), new Vector2Int(2, 1), new Vector2Int(2, 0), new Vector2Int(14, 1), new Vector2Int(15, 1) };
        static readonly Vector2Int[] Iron = { new Vector2Int(6, 0), new Vector2Int(7, 0), new Vector2Int(18, 2), new Vector2Int(18, 1) };
        static readonly int[] Trees = { 2, 16 };

        /// <summary>The caller destroys the texture when done with it.</summary>
        public static Texture2D Draw()
        {
            var picture = new Texture2D(Width * Tile, Height * Tile, TextureFormat.RGBA32, false)
            {
                name = "Menu Landscape",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            var pixels = new Color32[picture.width * picture.height];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Sky;
            picture.SetPixels32(pixels);

            for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
            {
                string block = BlockAt(x, y);
                if (block == null) continue;
                var tile = Resources.Load<Texture2D>($"Blocks/{BlockLooks.Styles[0]}/{block}");
                picture.SetPixels32(x * Tile, y * Tile, Tile, Tile, tile.GetPixels32());
            }
            picture.Apply();
            return picture;
        }

        static string BlockAt(int x, int y)
        {
            int depth = Ground[x] - 1 - y;
            if (depth < 0) return TreeAt(x, y);
            if (depth == 0) return "grass_side";
            if (depth <= 1) return "dirt";
            var place = new Vector2Int(x, y);
            return System.Array.IndexOf(Coal, place) >= 0 ? "coal_ore" : System.Array.IndexOf(Iron, place) >= 0 ? "iron_ore" : "stone";
        }

        static string TreeAt(int x, int y)
        {
            foreach (int trunk in Trees)
            {
                int up = y - Ground[trunk], side = Mathf.Abs(x - trunk);
                if (side == 0 && up < 3) return "log_side";
                if ((up == 2 || up == 3) && side <= 2 || up == 4 && side <= 1) return "leaves";
            }
            return null;
        }
    }
}
