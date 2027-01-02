using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace MinerBuilder
{
    /// <summary>Colours and small builders shared by the HUD and the menus.</summary>
    public static class Ui
    {
        public static readonly Color Panel = new Color32(0x1E, 0x24, 0x2C, 0xB4);
        public static readonly Color SolidPanel = new Color32(0x1E, 0x24, 0x2C, 0xF5);
        public static readonly Color Control = new Color32(0x3A, 0x44, 0x50, 0xFF);
        public static readonly Color Accent = new Color32(0xF2, 0xB1, 0x34, 0xFF);
        public static readonly Color Danger = new Color32(0xB8, 0x3A, 0x34, 0xFF);
        public static readonly Color Light = new Color32(0xF7, 0xF3, 0xE8, 0xFF);
        public static readonly Color Dark = new Color32(0x1E, 0x24, 0x2C, 0xFF);

        public static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
        public static readonly Vector2 Bottom = new Vector2(0.5f, 0f);

        /// <summary>Buttons need one of these in the scene to notice the mouse.</summary>
        public static void EnsureEventSystem()
        {
            if (EventSystem.current == null)
                new GameObject("Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        public static Canvas AddCanvas(GameObject owner, int order)
        {
            var canvas = owner.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = owner.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        public static T Add<T>(string label, Transform parent, Vector2 anchor, Vector2 position, Vector2 size) where T : UnityEngine.UI.Graphic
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

        public static UnityEngine.UI.Image AddImage(string label, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            var image = Add<UnityEngine.UI.Image>(label, parent, anchor, position, size);
            image.color = color;
            return image;
        }

        public static UnityEngine.UI.Text AddText(string label, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, int fontSize, TextAnchor alignment)
        {
            var text = Add<UnityEngine.UI.Text>(label, parent, anchor, position, size);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = Light;
            return text;
        }

        /// <summary>Text with a shadow, so it stays readable over the world.</summary>
        public static UnityEngine.UI.Text AddShadowText(string label, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, int fontSize, TextAnchor alignment)
        {
            UnityEngine.UI.Text text = AddText(label, parent, anchor, position, size, fontSize, alignment);
            text.gameObject.AddComponent<UnityEngine.UI.Shadow>().effectDistance = new Vector2(2f, -2f);
            return text;
        }

        public static UnityEngine.UI.Button AddButton(string label, Transform parent, Vector2 position, Vector2 size, Color color, Action onClick)
        {
            UnityEngine.UI.Image image = AddImage(label, parent, Center, position, size, color);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = image;
            // Keyboard focus would let Space, the jump key, press the last button again.
            button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                Sounds.Play("click");
                onClick();
            });
            return button;
        }

        public static UnityEngine.UI.Text AddTextButton(string label, Transform parent, Vector2 position, Vector2 size, Color color, Action onClick)
        {
            UnityEngine.UI.Button button = AddButton(label, parent, position, size, color, onClick);
            UnityEngine.UI.Text text = AddText("Label", button.transform, Center, Vector2.zero, Vector2.zero, 24, TextAnchor.MiddleCenter);
            Stretch(text.rectTransform, 4f);
            text.text = label;
            text.color = color == Accent ? Dark : Light;
            return text;
        }

        /// <summary>A box to type one line into. Enter submits it.</summary>
        public static UnityEngine.UI.InputField AddInputField(string label, Transform parent, Vector2 position, Vector2 size, int maxLength, Action onSubmit)
        {
            UnityEngine.UI.Image box = AddImage(label, parent, Center, position, size, Control);
            box.raycastTarget = true;
            UnityEngine.UI.Text text = AddText("Text", box.transform, Center, Vector2.zero, Vector2.zero, 26, TextAnchor.MiddleLeft);
            Stretch(text.rectTransform, 12f);
            text.supportRichText = false;

            var field = box.gameObject.AddComponent<UnityEngine.UI.InputField>();
            field.targetGraphic = box;
            field.textComponent = text;
            field.characterLimit = maxLength;
            field.customCaretColor = true;
            field.caretColor = Light;
            field.caretWidth = 2;
            field.selectionColor = new Color(Accent.r, Accent.g, Accent.b, 0.4f);
            field.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            field.onSubmit.AddListener(_ => onSubmit());
            return field;
        }

        /// <summary>A solid box in the middle of the screen to put a menu on.</summary>
        public static Transform AddPanel(string label, Transform parent, Vector2 position, Vector2 size)
        {
            UnityEngine.UI.Image panel = AddImage(label, parent, Center, position, size, SolidPanel);
            panel.raycastTarget = true;
            return panel.transform;
        }

        /// <summary>A panel that lists the controls. Starts hidden.</summary>
        public static GameObject AddControls(Transform parent, Vector2 position, Action onBack)
        {
            Transform panel = AddPanel("Controls", parent, position, new Vector2(900f, 620f));
            AddText("Heading", panel, Center, new Vector2(0f, 260f), new Vector2(800f, 60f), 36, TextAnchor.MiddleCenter).text = "Controls";
            // Both columns have the same number of lines, so they stay level.
            AddText("Keys", panel, Center, new Vector2(-250f, 20f), new Vector2(300f, 420f), 26, TextAnchor.MiddleLeft).text =
                "WASD\nShift\nSpace\nLeft Ctrl\nHold left mouse\nRight mouse\n1-9 or scroll\nE or I\nQ\nR\nF\nF3\nEsc";
            AddText("Actions", panel, Center, new Vector2(160f, 20f), new Vector2(500f, 420f), 26, TextAnchor.MiddleLeft).text =
                "Move\nSprint\nJump, swim up\nDive\nMine, hit a monster\nPlace or use a block\nPick a hotbar slot\nInventory and crafting\nThrow one of what you hold\nChoose a chisel shape\nChange how blocks look\nShow position, biome, light\nPause";
            AddTextButton("Back", panel, new Vector2(0f, -250f), new Vector2(300f, 60f), Control, onBack);
            panel.gameObject.SetActive(false);
            return panel.gameObject;
        }

        /// <summary>A slider from 0 to 1.</summary>
        public static UnityEngine.UI.Slider AddSlider(string label, Transform parent, Vector2 position, Vector2 size, Action<float> onChange)
        {
            UnityEngine.UI.Image track = AddImage(label, parent, Center, position, size, Control);
            track.raycastTarget = true;
            UnityEngine.UI.Image handle = AddImage("Handle", track.transform, Center, Vector2.zero, new Vector2(16f, 10f), Light);
            handle.raycastTarget = true;

            var slider = track.gameObject.AddComponent<UnityEngine.UI.Slider>();
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            slider.onValueChanged.AddListener(value => onChange(value));
            return slider;
        }

        /// <summary>A slider from 0 to 1 with its name on the left.</summary>
        public static void AddSetting(string label, Transform parent, Vector2 position, float value, Action<float> onChange)
        {
            AddSettingLabel(label, parent, position);
            AddSlider(label, parent, position + new Vector2(75f, 0f), new Vector2(290f, 22f), onChange).SetValueWithoutNotify(value);
        }

        /// <summary>A setting with a few choices, its name on the left and arrows to go through them.</summary>
        public static void AddChoice(string label, Transform parent, Vector2 position, string[] choices, int chosen, Action<int> onChange)
        {
            AddSettingLabel(label, parent, position);
            UnityEngine.UI.Text shown = AddText(label, parent, Center, position + new Vector2(75f, 0f), new Vector2(190f, 34f), 24, TextAnchor.MiddleCenter);
            shown.text = choices[chosen];
            void Turn(int by)
            {
                int next = Mathf.Clamp(chosen + by, 0, choices.Length - 1);
                if (next == chosen) return;
                chosen = next;
                shown.text = choices[chosen];
                onChange(chosen);
            }
            var arrow = new Vector2(44f, 34f);
            AddTextButton("<", parent, position + new Vector2(-48f, 0f), arrow, Control, () => Turn(-1));
            AddTextButton(">", parent, position + new Vector2(198f, 0f), arrow, Control, () => Turn(1));
        }

        static void AddSettingLabel(string label, Transform parent, Vector2 position) =>
            AddShadowText(label + " Label", parent, Center, position + new Vector2(-145f, 0f), new Vector2(150f, 40f), 24, TextAnchor.MiddleLeft).text = label;

        /// <summary>The volume of the whole game, which is remembered. Clicks along so the change can be heard.</summary>
        public static void AddVolume(Transform parent, Vector2 position)
        {
            float nextClick = 0f;
            AddSetting("Volume", parent, position, Sounds.Volume, value =>
            {
                Sounds.Volume = value;
                if (Time.unscaledTime < nextClick) return;
                nextClick = Time.unscaledTime + 0.12f;
                Sounds.Play("click");
            });
        }

        public static void Stretch(RectTransform rect, float margin)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * margin;
            rect.offsetMax = Vector2.one * -margin;
        }
    }
}
