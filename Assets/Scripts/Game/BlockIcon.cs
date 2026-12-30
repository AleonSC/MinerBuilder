using UnityEngine;

namespace MinerBuilder
{
    /// <summary>A block drawn as a small cube in the UI.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BlockIcon : UnityEngine.UI.MaskableGraphic
    {
        Texture texture;
        Rect top, side;

        public override Texture mainTexture => texture != null ? texture : base.mainTexture;

        public void Show(Texture source, Rect topUv, Rect sideUv)
        {
            texture = source;
            top = topUv;
            side = sideUv;
            SetAllDirty();
        }

        public void Show(BlockAtlas atlas, BlockLook look) =>
            Show(atlas.Texture, ChunkMesher.TileRect(look.Top), ChunkMesher.TileRect(look.Side));

        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper vh)
        {
            vh.Clear();
            Rect area = GetPixelAdjustedRect();
            float h = Mathf.Min(area.width, area.height) / 2f;
            float w = h * 0.866f;
            Vector2 middle = area.center;
            Vector2 up = middle + new Vector2(0f, h), down = middle - new Vector2(0f, h);
            Vector2 leftUp = middle + new Vector2(-w, h / 2f), leftDown = middle + new Vector2(-w, -h / 2f);
            Vector2 rightUp = middle + new Vector2(w, h / 2f), rightDown = middle + new Vector2(w, -h / 2f);

            AddFace(vh, top, 1f, middle, leftUp, up, rightUp);
            AddFace(vh, side, 0.82f, leftDown, leftUp, middle, down);
            AddFace(vh, side, 0.62f, down, middle, rightUp, rightDown);
        }

        // Corners go bottom-left, top-left, top-right, bottom-right of the tile.
        void AddFace(UnityEngine.UI.VertexHelper vh, Rect uv, float light, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            int first = vh.currentVertCount;
            var shade = new Color(color.r * light, color.g * light, color.b * light, color.a);
            vh.AddVert(a, shade, new Vector2(uv.xMin, uv.yMin));
            vh.AddVert(b, shade, new Vector2(uv.xMin, uv.yMax));
            vh.AddVert(c, shade, new Vector2(uv.xMax, uv.yMax));
            vh.AddVert(d, shade, new Vector2(uv.xMax, uv.yMin));
            vh.AddTriangle(first, first + 1, first + 2);
            vh.AddTriangle(first, first + 2, first + 3);
        }
    }
}
