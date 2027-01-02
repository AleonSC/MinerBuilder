using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>A block drawn as a small cube in the UI, bits as a little heap and an item as its picture.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BlockIcon : UnityEngine.UI.MaskableGraphic
    {
        static readonly Vector3 TowardViewer = new Vector3(1f, 1f, -1f);

        Texture texture;
        Rect top, side;
        // Set for things that aren't full cubes: their surface, in the space from 0 to 1, and the look it was made with.
        MeshData shape;
        bool flat;
        BlockLook shapeLook;
        ushort shapeBlock;

        public override Texture mainTexture => texture != null ? texture : base.mainTexture;

        public void Show(Texture source, Rect topUv, Rect sideUv)
        {
            texture = source;
            top = topUv;
            side = sideUv;
            shape = null;
            flat = false;
            SetAllDirty();
        }

        public void Show(BlockAtlas atlas, ushort block, BlockLook look)
        {
            MeshData before = shape;
            Show(atlas.Texture, ChunkMesher.TileRect(look.Top), ChunkMesher.TileRect(look.Side));
            BlockType type = Blocks.Get(block);
            flat = type.IsPicture || type.IsPlant;
            if (!type.IsPipe && !type.IsBits && !type.IsTorch) return;
            if (before != null && shapeLook == look && shapeBlock == block)
            {
                shape = before;
                return;
            }
            shapeLook = look;
            shapeBlock = block;
            shape = new MeshData();
            if (type.IsBits)
            {
                ChunkMesher.AddBits(shape, look);
                return;
            }
            if (type.IsTorch)
            {
                ChunkMesher.AddShape(shape, TorchShapes.Get(1), look);
                return;
            }
            // A straight piece with a ring at both ends.
            const int leftAndRight = (1 << 2) | (1 << 3);
            ChunkMesher.AddShape(shape, new PipeShapes().Frame(leftAndRight, leftAndRight, leftAndRight, type.IsSorter), look);
        }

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

            if (flat)
            {
                Vector2 x = new Vector2(h, 0f), y = new Vector2(0f, h);
                AddFace(vh, side, 1f, middle - x - y, middle - x + y, middle + x + y, middle + x - y);
                return;
            }
            if (shape != null)
            {
                AddShape(vh, leftDown, new Vector2(w, -h / 2f), new Vector2(0f, h), new Vector2(w, h / 2f));
                return;
            }
            AddFace(vh, top, 1f, middle, leftUp, up, rightUp);
            AddFace(vh, side, 0.82f, leftDown, leftUp, middle, down);
            AddFace(vh, side, 0.62f, down, middle, rightUp, rightDown);
        }

        // Seen from the right (+x), the front (-z) and above. The arguments are where the corner and axes end up.
        void AddShape(UnityEngine.UI.VertexHelper vh, Vector2 origin, Vector2 x, Vector2 y, Vector2 z)
        {
            var faces = new List<int>();
            for (int i = 0; i < shape.Vertices.Count; i += 4)
                if (Vector3.Dot(shape.Normals[i], TowardViewer) > 0f) faces.Add(i);
            // Farthest first, so nearer faces cover them.
            float Depth(int face) => Vector3.Dot(shape.Vertices[face] + shape.Vertices[face + 2], TowardViewer);
            faces.Sort((a, b) => Depth(a).CompareTo(Depth(b)));

            foreach (int face in faces)
            {
                Vector2 Place(int corner)
                {
                    Vector3 v = shape.Vertices[face + corner];
                    return origin + x * v.x + y * v.y + z * v.z;
                }
                Vector3 normal = shape.Normals[face];
                Rect uv = Rect.MinMaxRect(shape.Uvs[face].x, shape.Uvs[face].y, shape.Uvs[face + 2].x, shape.Uvs[face + 2].y);
                AddFace(vh, uv, normal.y > 0f ? 1f : normal.z < 0f ? 0.82f : 0.62f, Place(0), Place(1), Place(2), Place(3));
            }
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
