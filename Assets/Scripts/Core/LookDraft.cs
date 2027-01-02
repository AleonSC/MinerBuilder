using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>A block look being drawn: top, side and bottom pixels, with undo.</summary>
    public sealed class LookDraft
    {
        public const int Size = 16;
        public const int Faces = 3;
        const int MaxUndo = 100;

        struct Snapshot
        {
            public Color32[] Pixels;
            public bool SameOnAllFaces;
        }

        readonly Color32[] pixels = new Color32[Size * Size * Faces];
        readonly List<Snapshot> undo = new List<Snapshot>();

        /// <summary>While true, drawing on one face draws on all of them.</summary>
        public bool SameOnAllFaces { get; private set; }

        public LookDraft(Color32[] top, Color32[] side, Color32[] bottom)
        {
            top.CopyTo(pixels, 0);
            side.CopyTo(pixels, Size * Size);
            bottom.CopyTo(pixels, Size * Size * 2);

            SameOnAllFaces = true;
            for (int i = 0; i < Size * Size; i++)
                if (!Same(top[i], side[i]) || !Same(top[i], bottom[i])) SameOnAllFaces = false;
        }

        public Color32 this[int face, int x, int y] => pixels[Index(face, x, y)];

        public Color32[] GetFace(int face)
        {
            var result = new Color32[Size * Size];
            System.Array.Copy(pixels, face * Size * Size, result, 0, result.Length);
            return result;
        }

        /// <summary>Call before a change, so that <see cref="Undo"/> comes back to here.</summary>
        public void Remember()
        {
            if (undo.Count == MaxUndo) undo.RemoveAt(0);
            undo.Add(new Snapshot { Pixels = (Color32[])pixels.Clone(), SameOnAllFaces = SameOnAllFaces });
        }

        public void Undo()
        {
            if (undo.Count == 0) return;
            Snapshot last = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
            last.Pixels.CopyTo(pixels, 0);
            SameOnAllFaces = last.SameOnAllFaces;
        }

        /// <summary>Turning this on copies <paramref name="face"/> over the other two.</summary>
        public void SetSameOnAllFaces(bool same, int face)
        {
            Remember();
            SameOnAllFaces = same;
            if (!same) return;
            Color32[] source = GetFace(face);
            for (int i = 0; i < Faces; i++) source.CopyTo(pixels, i * Size * Size);
        }

        /// <summary>Draws a one-pixel line, so quick mouse strokes leave no gaps.</summary>
        public void DrawLine(int face, Vector2Int from, Vector2Int to, Color32 color)
        {
            int steps = Mathf.Max(Mathf.Abs(to.x - from.x), Mathf.Abs(to.y - from.y));
            for (int i = 0; i <= steps; i++)
            {
                float t = steps == 0 ? 0f : i / (float)steps;
                int x = Mathf.FloorToInt(Mathf.Lerp(from.x, to.x, t) + 0.5f);
                int y = Mathf.FloorToInt(Mathf.Lerp(from.y, to.y, t) + 0.5f);
                Set(face, x, y, color);
            }
        }

        /// <summary>Recolours the connected area of matching pixels.</summary>
        public void Fill(int face, Vector2Int start, Color32 color)
        {
            Color32 old = this[face, start.x, start.y];
            if (Same(old, color)) return;

            var open = new Stack<Vector2Int>();
            open.Push(start);
            while (open.Count > 0)
            {
                Vector2Int p = open.Pop();
                if (p.x < 0 || p.y < 0 || p.x >= Size || p.y >= Size || !Same(this[face, p.x, p.y], old)) continue;
                Set(face, p.x, p.y, color);
                open.Push(p + Vector2Int.right);
                open.Push(p + Vector2Int.left);
                open.Push(p + Vector2Int.up);
                open.Push(p + Vector2Int.down);
            }
        }

        void Set(int face, int x, int y, Color32 color)
        {
            if (!SameOnAllFaces) pixels[Index(face, x, y)] = color;
            else for (int i = 0; i < Faces; i++) pixels[Index(i, x, y)] = color;
        }

        static int Index(int face, int x, int y) => (face * Size + y) * Size + x;

        static bool Same(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a;
    }
}
