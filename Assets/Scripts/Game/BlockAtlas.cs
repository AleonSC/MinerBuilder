using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Packs the PNGs in Resources/Blocks into one texture for the block material.</summary>
    public static class BlockAtlas
    {
        const int TileSize = 16;
        // Down to one pixel per tile. Any further and neighbouring tiles would blend together.
        const int MipCount = 5;

        public static Texture2D Build()
        {
            const int size = ChunkMesher.AtlasTiles * TileSize;
            var atlas = new Texture2D(size, size, TextureFormat.RGBA32, MipCount, false)
            {
                name = "Block Atlas",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };

            for (int tile = 0; tile < Blocks.Textures.Count; tile++)
            {
                int x = tile % ChunkMesher.AtlasTiles * TileSize;
                int y = tile / ChunkMesher.AtlasTiles * TileSize;
                atlas.SetPixels32(x, y, TileSize, TileSize, LoadTile(Blocks.Textures[tile]));
            }

            atlas.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            return atlas;
        }

        static Color32[] LoadTile(string name)
        {
            var texture = Resources.Load<Texture2D>("Blocks/" + name);
            if (texture != null && texture.isReadable && texture.width == TileSize && texture.height == TileSize)
                return texture.GetPixels32();

            Debug.LogError($"Block texture '{name}' must be a readable {TileSize}x{TileSize} PNG in Assets/Resources/Blocks.");
            var missing = new Color32[TileSize * TileSize];
            for (int i = 0; i < missing.Length; i++) missing[i] = new Color32(255, 0, 255, 255);
            return missing;
        }
    }
}
