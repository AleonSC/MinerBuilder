using UnityEngine;

namespace MinerBuilder
{
    /// <summary>One texture holding every block tile: the built-in styles, items, then the player's own looks.</summary>
    public sealed class BlockAtlas
    {
        public const int TileSize = 16;
        // Down to one pixel per tile. Any further and neighbouring tiles would blend together.
        const int MipCount = 5;

        readonly Color32[][] tiles = new Color32[ChunkMesher.AtlasTiles * ChunkMesher.AtlasTiles][];

        public Texture2D Texture { get; }

        public BlockAtlas()
        {
            const int size = ChunkMesher.AtlasTiles * TileSize;
            Texture = new Texture2D(size, size, TextureFormat.RGBA32, MipCount, false)
            {
                name = "Block Atlas",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };

            for (int style = 0; style < BlockLooks.Styles.Length; style++)
            for (int texture = 0; texture < Blocks.Textures.Count; texture++)
                SetTile(BlockLooks.StyleTile(style, texture), LoadTile($"Blocks/{BlockLooks.Styles[style]}/{Blocks.Textures[texture]}"));
            for (int texture = 0; texture < Blocks.ItemTextures.Count; texture++)
                SetTile(BlockLooks.ItemTile(texture), LoadTile($"Items/{Blocks.ItemTextures[texture]}"));
        }

        public Color32[] GetTile(int tile) => tiles[tile];

        /// <summary>Changes a tile. Nothing shows until <see cref="Apply"/>.</summary>
        public void SetTile(int tile, Color32[] pixels)
        {
            tiles[tile] = pixels;
            int x = tile % ChunkMesher.AtlasTiles * TileSize;
            int y = tile / ChunkMesher.AtlasTiles * TileSize;
            Texture.SetPixels32(x, y, TileSize, TileSize, pixels);
        }

        public void SetLook(BlockLook look, Color32[] top, Color32[] side, Color32[] bottom)
        {
            SetTile(look.Top, top);
            SetTile(look.Side, side);
            SetTile(look.Bottom, bottom);
        }

        public void Apply() => Texture.Apply(updateMipmaps: true);

        static Color32[] LoadTile(string path)
        {
            var texture = Resources.Load<Texture2D>(path);
            if (texture != null && texture.isReadable && texture.width == TileSize && texture.height == TileSize)
                return texture.GetPixels32();

            Debug.LogError($"Texture '{path}' must be a readable {TileSize}x{TileSize} PNG in Assets/Resources.");
            var missing = new Color32[TileSize * TileSize];
            for (int i = 0; i < missing.Length; i++) missing[i] = new Color32(255, 0, 255, 255);
            return missing;
        }
    }
}
