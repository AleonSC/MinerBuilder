using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Crosshair, hotbar, mining bar and messages. Builds its own canvas.</summary>
    public sealed class Hud : MonoBehaviour
    {
        const float SlotSize = 72f;
        const float SlotGap = 6f;

        static readonly Color PanelColor = new Color32(0x1E, 0x24, 0x2C, 0xB4);
        static readonly Color SelectedColor = new Color32(0xF2, 0xB1, 0x34, 0xFF);
        static readonly Color TextColor = new Color32(0xF7, 0xF3, 0xE8, 0xFF);

        [SerializeField] WorldView worldView;
        [SerializeField] PlayerController player;
        [SerializeField] BlockInteractor interactor;

        readonly UnityEngine.UI.Image[] frames = new UnityEngine.UI.Image[BlockInteractor.HotbarSize];
        readonly UnityEngine.UI.RawImage[] icons = new UnityEngine.UI.RawImage[BlockInteractor.HotbarSize];
        readonly UnityEngine.UI.Text[] counts = new UnityEngine.UI.Text[BlockInteractor.HotbarSize];
        UnityEngine.UI.Text itemName;
        UnityEngine.UI.Text help;
        RectTransform miningBar;
        RectTransform miningFill;
        Font font;

        void Start()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildCanvas();
            interactor.Inventory.Changed += RefreshSlots;
            RefreshSlots();
        }

        void OnDestroy()
        {
            interactor.Inventory.Changed -= RefreshSlots;
        }

        void Update()
        {
            for (int i = 0; i < frames.Length; i++)
                frames[i].color = i == interactor.SelectedSlot ? SelectedColor : PanelColor;

            ItemStack held = interactor.Inventory[interactor.SelectedSlot];
            itemName.text = interactor.InventoryFull ? "Inventory full"
                : held.IsEmpty ? "" : Blocks.Get(held.Id).Name;

            miningBar.gameObject.SetActive(interactor.MiningProgress > 0f);
            miningFill.anchorMax = new Vector2(interactor.MiningProgress, 1f);
            help.enabled = !player.HasControl;
        }

        void RefreshSlots()
        {
            for (int i = 0; i < icons.Length; i++)
            {
                ItemStack stack = interactor.Inventory[i];
                icons[i].enabled = !stack.IsEmpty;
                counts[i].text = stack.IsEmpty ? "" : stack.Count.ToString();
                if (!stack.IsEmpty) icons[i].uvRect = ChunkMesher.TileRect(Blocks.Get(stack.Id).Side);
            }
        }

        void BuildCanvas()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = gameObject.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var center = new Vector2(0.5f, 0.5f);
            var bottom = new Vector2(0.5f, 0f);

            AddImage("Crosshair H", transform, center, Vector2.zero, new Vector2(22f, 3f), TextColor);
            AddImage("Crosshair V", transform, center, Vector2.zero, new Vector2(3f, 22f), TextColor);

            miningBar = AddImage("Mining Bar", transform, center, new Vector2(0f, -40f), new Vector2(120f, 10f), PanelColor).rectTransform;
            miningFill = AddImage("Fill", miningBar, center, Vector2.zero, Vector2.zero, SelectedColor).rectTransform;
            Stretch(miningFill, 0f);

            float step = SlotSize + SlotGap;
            for (int i = 0; i < frames.Length; i++)
            {
                float x = (i - (frames.Length - 1) / 2f) * step;
                frames[i] = AddImage($"Slot {i + 1}", transform, bottom, new Vector2(x, 60f), Vector2.one * SlotSize, PanelColor);
                Stretch(AddImage("Back", frames[i].transform, center, Vector2.zero, Vector2.zero, PanelColor).rectTransform, 4f);

                icons[i] = Add<UnityEngine.UI.RawImage>("Icon", frames[i].transform, center, Vector2.zero, Vector2.one * 48f);
                icons[i].texture = worldView.Atlas;
                counts[i] = AddText("Count", frames[i].transform, center, Vector2.zero, Vector2.zero, 22, TextAnchor.LowerRight);
                Stretch(counts[i].rectTransform, 6f);
            }

            itemName = AddText("Item Name", transform, bottom, new Vector2(0f, 125f), new Vector2(600f, 40f), 26, TextAnchor.MiddleCenter);
            help = AddText("Help", transform, center, new Vector2(0f, 200f), new Vector2(900f, 200f), 30, TextAnchor.MiddleCenter);
            help.text = "Click to play\n\nWASD move   Shift sprint   Space jump\nHold left mouse to mine   Right mouse to place\n1-9 or scroll to pick a block   Esc to free the mouse";
        }

        UnityEngine.UI.Text AddText(string label, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, int fontSize, TextAnchor alignment)
        {
            var text = Add<UnityEngine.UI.Text>(label, parent, anchor, position, size);
            text.font = font;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = TextColor;
            text.gameObject.AddComponent<UnityEngine.UI.Shadow>().effectDistance = new Vector2(2f, -2f);
            return text;
        }

        static UnityEngine.UI.Image AddImage(string label, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            var image = Add<UnityEngine.UI.Image>(label, parent, anchor, position, size);
            image.color = color;
            return image;
        }

        static T Add<T>(string label, Transform parent, Vector2 anchor, Vector2 position, Vector2 size) where T : UnityEngine.UI.Graphic
        {
            var child = new GameObject(label, typeof(RectTransform));
            child.transform.SetParent(parent, false);
            var graphic = child.AddComponent<T>();
            graphic.raycastTarget = false;
            graphic.rectTransform.anchorMin = graphic.rectTransform.anchorMax = anchor;
            graphic.rectTransform.anchoredPosition = position;
            graphic.rectTransform.sizeDelta = size;
            return graphic;
        }

        static void Stretch(RectTransform rect, float margin)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * margin;
            rect.offsetMax = Vector2.one * -margin;
        }
    }
}
