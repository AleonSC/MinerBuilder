using System;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>The drawing page of the look menu: a pixel grid, colours and a live cube.</summary>
    public sealed class LookEditor
    {
        static readonly string[] FaceNames = { "Top", "Side", "Bottom" };

        static readonly Color32[] Swatches =
        {
            Hex(0xFFFFFF), Hex(0xC4C9CF), Hex(0x8B9096), Hex(0x5A6068), Hex(0x33383F), Hex(0x15171A), Hex(0xF3D9B5), Hex(0xDCC88F),
            Hex(0xB98F58), Hex(0x8A5F3C), Hex(0x5C3A22), Hex(0xE5453B), Hex(0xF2762A), Hex(0xF2B134), Hex(0xF7E94B), Hex(0xA8D84A),
            Hex(0x6FA544), Hex(0x2F6B34), Hex(0x2FB59A), Hex(0x4FC3F0), Hex(0x2F6FD8), Hex(0x6A4BC8), Hex(0xB45BD6), Hex(0xF07FB2),
        };

        readonly GameObject root;
        readonly Texture2D texture;
        readonly PixelCanvas canvas;
        readonly BlockIcon preview;
        readonly UnityEngine.UI.Text title;
        readonly UnityEngine.UI.Text sameLabel;
        readonly UnityEngine.UI.Image colorBox;
        readonly UnityEngine.UI.Image drawButton, fillButton;
        readonly UnityEngine.UI.Image[] faceButtons = new UnityEngine.UI.Image[LookDraft.Faces];
        readonly UnityEngine.UI.Slider hue, strength, brightness;

        LookDraft draft;
        Action<LookDraft> save;
        Color32 color = Swatches[13];
        int face;
        bool filling;

        public LookEditor(Transform parent, Action cancel)
        {
            root = new GameObject("Editor", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            Transform page = root.transform;

            // Top, side and bottom next to each other.
            texture = new Texture2D(LookDraft.Size * LookDraft.Faces, LookDraft.Size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };

            title = Ui.AddText("Title", page, Ui.Center, new Vector2(-290f, 360f), new Vector2(560f, 50f), 34, TextAnchor.MiddleLeft);
            for (int i = 0; i < LookDraft.Faces; i++)
            {
                int index = i;
                faceButtons[i] = TextButton(FaceNames[i], page, new Vector2(-475f + i * 185f, 300f), new Vector2(175f, 48f), () => ShowFace(index));
            }

            canvas = Ui.Add<PixelCanvas>("Canvas", page, Ui.Center, new Vector2(-290f, -15f), Vector2.one * 560f);
            canvas.raycastTarget = true;
            canvas.texture = texture;
            canvas.Stroke += OnStroke;
            canvas.Pick += pixel => SetColor(draft[face, pixel.x, pixel.y]);
            Ui.AddText("Hint", page, Ui.Center, new Vector2(-290f, -325f), new Vector2(560f, 36f), 22, TextAnchor.MiddleLeft)
                .text = "Left mouse draws. Right mouse picks up a colour.";

            preview = Ui.Add<BlockIcon>("Preview", page, Ui.Center, new Vector2(145f, 220f), Vector2.one * 200f);
            preview.Show(texture, FaceUv(0), FaceUv(1));

            drawButton = TextButton("Draw", page, new Vector2(345f, 290f), new Vector2(130f, 48f), () => SetTool(false));
            fillButton = TextButton("Fill", page, new Vector2(485f, 290f), new Vector2(130f, 48f), () => SetTool(true));
            TextButton("Undo", page, new Vector2(415f, 230f), new Vector2(270f, 48f), Undo);
            sameLabel = Ui.AddTextButton("Same on all faces", page, new Vector2(415f, 170f), new Vector2(270f, 48f), Ui.Control, ToggleSame);

            for (int i = 0; i < Swatches.Length; i++)
            {
                Color32 swatch = Swatches[i];
                var position = new Vector2(76f + i % 8 * 62f, 75f - i / 8 * 58f);
                Ui.AddButton("Swatch", page, position, Vector2.one * 50f, swatch, () => SetColor(swatch));
            }

            colorBox = Ui.AddImage("Colour", page, Ui.Center, new Vector2(100f, -175f), new Vector2(98f, 130f), color);
            hue = AddColorSlider("Colour", -125f);
            strength = AddColorSlider("Strength", -175f);
            brightness = AddColorSlider("Brightness", -225f);

            Ui.AddTextButton("Save look", page, new Vector2(195f, -325f), new Vector2(280f, 60f), Ui.Accent, () => save(draft));
            Ui.AddTextButton("Cancel", page, new Vector2(455f, -325f), new Vector2(190f, 60f), Ui.Control, cancel);
            Close();
        }

        public void Open(string heading, LookDraft start, Action<LookDraft> onSave)
        {
            draft = start;
            save = onSave;
            title.text = heading;
            root.SetActive(true);
            SetTool(false);
            SetColor(color);
            // The side is what you mostly see, unless every face is the same anyway.
            ShowFace(1);
        }

        public void Close() => root.SetActive(false);

        public void Destroy() => UnityEngine.Object.Destroy(texture);

        void OnStroke(Vector2Int from, Vector2Int to, bool began)
        {
            if (began) draft.Remember();
            if (!filling) draft.DrawLine(face, from, to, color);
            else if (began) draft.Fill(face, to, color);
            Refresh();
        }

        void Undo()
        {
            draft.Undo();
            Refresh();
        }

        void ToggleSame()
        {
            draft.SetSameOnAllFaces(!draft.SameOnAllFaces, face);
            Refresh();
        }

        void ShowFace(int index)
        {
            face = index;
            canvas.uvRect = FaceUv(index);
            for (int i = 0; i < faceButtons.Length; i++) Highlight(faceButtons[i], i == index);
            Refresh();
        }

        void SetTool(bool fill)
        {
            filling = fill;
            Highlight(drawButton, !fill);
            Highlight(fillButton, fill);
        }

        void SetColor(Color32 value)
        {
            // Picking up a see-through pixel of a plant makes it an eraser.
            value.a = value.a < 128 ? (byte)0 : (byte)255;
            color = value;
            colorBox.color = value;
            Color.RGBToHSV(value, out float h, out float s, out float v);
            // Greys have no hue and black has no strength, so leave those sliders where they were.
            if (s > 0f && v > 0f) hue.SetValueWithoutNotify(h);
            if (v > 0f) strength.SetValueWithoutNotify(s);
            brightness.SetValueWithoutNotify(v);
        }

        void OnSlider(float _)
        {
            color = Color.HSVToRGB(hue.value, strength.value, brightness.value);
            colorBox.color = color;
        }

        void Refresh()
        {
            for (int i = 0; i < LookDraft.Faces; i++)
                texture.SetPixels32(i * LookDraft.Size, 0, LookDraft.Size, LookDraft.Size, draft.GetFace(i));
            texture.Apply();
            sameLabel.text = draft.SameOnAllFaces ? "Same on all faces: on" : "Same on all faces: off";
        }

        UnityEngine.UI.Slider AddColorSlider(string label, float y)
        {
            Ui.AddText(label + " Label", root.transform, Ui.Center, new Vector2(230f, y), new Vector2(130f, 36f), 22, TextAnchor.MiddleLeft).text = label;
            return Ui.AddSlider(label, root.transform, new Vector2(425f, y), new Vector2(240f, 22f), OnSlider);
        }

        static UnityEngine.UI.Image TextButton(string label, Transform parent, Vector2 position, Vector2 size, Action onClick) =>
            Ui.AddTextButton(label, parent, position, size, Ui.Control, onClick).transform.parent.GetComponent<UnityEngine.UI.Image>();

        static void Highlight(UnityEngine.UI.Image button, bool on)
        {
            button.color = on ? Ui.Accent : Ui.Control;
            button.GetComponentInChildren<UnityEngine.UI.Text>().color = on ? Ui.Dark : Ui.Light;
        }

        // Pulled in a hair so the cube's edges don't pick up the face next door.
        static Rect FaceUv(int index) => new Rect((index + 0.002f) / LookDraft.Faces, 0f, 0.996f / LookDraft.Faces, 1f);

        static Color32 Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }
}
