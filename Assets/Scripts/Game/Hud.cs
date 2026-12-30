using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Crosshair, hotbar, mining bar and save warnings. Builds its own canvas.</summary>
    public sealed class Hud : MonoBehaviour
    {
        const float SlotSize = 72f;
        const float SlotGap = 6f;

        [SerializeField] WorldView worldView;
        [SerializeField] BlockInteractor interactor;
        [SerializeField] WorldSaver saver;

        readonly UnityEngine.UI.Image[] frames = new UnityEngine.UI.Image[BlockInteractor.HotbarSize];
        readonly BlockIcon[] icons = new BlockIcon[BlockInteractor.HotbarSize];
        readonly UnityEngine.UI.Text[] counts = new UnityEngine.UI.Text[BlockInteractor.HotbarSize];
        readonly RectTransform[] looseBars = new RectTransform[BlockInteractor.HotbarSize];
        UnityEngine.UI.Text itemName, chisel;
        UnityEngine.UI.Text problem;
        RectTransform miningBar;
        RectTransform miningFill;

        void Start()
        {
            BuildCanvas();
            interactor.Inventory.Changed += RefreshSlots;
            interactor.PlacingLookChanged += RefreshSlots;
            worldView.Looks.CurrentChanged += RefreshSlots;
            RefreshSlots();
        }

        void OnDestroy()
        {
            interactor.Inventory.Changed -= RefreshSlots;
            interactor.PlacingLookChanged -= RefreshSlots;
            worldView.Looks.CurrentChanged -= RefreshSlots;
        }

        void Update()
        {
            for (int i = 0; i < frames.Length; i++)
                frames[i].color = i == interactor.SelectedSlot ? Ui.Accent : Ui.Panel;

            ItemStack held = interactor.Inventory[interactor.SelectedSlot];
            itemName.text = interactor.InventoryFull ? "Inventory full"
                : held.IsEmpty ? ""
                : interactor.Chiselling ? $"{Blocks.Get(held.Id).Name}, {held.Voxels:N0} voxels"
                : Blocks.Get(held.Id).Name;
            chisel.enabled = interactor.Chiselling;
            if (interactor.Chiselling) chisel.text = $"Chisel, {interactor.ChiselSize} wide   R to change size   C to put away";

            miningBar.gameObject.SetActive(interactor.MiningProgress > 0f);
            miningFill.anchorMax = new Vector2(interactor.MiningProgress, 1f);
            problem.text = saver.Problem;
        }

        void RefreshSlots()
        {
            for (int i = 0; i < icons.Length; i++)
            {
                ItemStack stack = interactor.Inventory[i];
                icons[i].enabled = !stack.IsEmpty;
                counts[i].text = stack.Count == 0 ? "" : stack.Count.ToString();
                looseBars[i].gameObject.SetActive(stack.Loose > 0);
                looseBars[i].anchorMax = new Vector2(stack.Loose / (float)CarvedBlock.Volume, 0f);
                if (!stack.IsEmpty) icons[i].Show(worldView.Atlas, worldView.Looks.Resolve(stack.Id, interactor.GetPlacingLook(stack.Id)));
            }
        }

        void BuildCanvas()
        {
            Ui.AddCanvas(gameObject, order: 0);

            Ui.AddImage("Crosshair H", transform, Ui.Center, Vector2.zero, new Vector2(22f, 3f), Ui.Light);
            Ui.AddImage("Crosshair V", transform, Ui.Center, Vector2.zero, new Vector2(3f, 22f), Ui.Light);

            miningBar = Ui.AddImage("Mining Bar", transform, Ui.Center, new Vector2(0f, -40f), new Vector2(120f, 10f), Ui.Panel).rectTransform;
            miningFill = Ui.AddImage("Fill", miningBar, Ui.Center, Vector2.zero, Vector2.zero, Ui.Accent).rectTransform;
            Ui.Stretch(miningFill, 0f);

            float step = SlotSize + SlotGap;
            for (int i = 0; i < frames.Length; i++)
            {
                float x = (i - (frames.Length - 1) / 2f) * step;
                frames[i] = Ui.AddImage($"Slot {i + 1}", transform, Ui.Bottom, new Vector2(x, 60f), Vector2.one * SlotSize, Ui.Panel);
                RectTransform back = Ui.AddImage("Back", frames[i].transform, Ui.Center, Vector2.zero, Vector2.zero, Ui.Panel).rectTransform;
                Ui.Stretch(back, 4f);

                icons[i] = Ui.Add<BlockIcon>("Icon", frames[i].transform, Ui.Center, Vector2.zero, Vector2.one * 54f);
                // How much of another whole block the loose voxels make.
                looseBars[i] = Ui.AddImage("Loose", back, Ui.Bottom, Vector2.zero, Vector2.zero, Ui.Accent).rectTransform;
                Ui.Stretch(looseBars[i], 0f);
                looseBars[i].anchorMax = Vector2.zero;
                looseBars[i].offsetMax = new Vector2(0f, 5f);
                counts[i] = AddText("Count", frames[i].transform, Ui.Center, Vector2.zero, Vector2.zero, 22, TextAnchor.LowerRight);
                Ui.Stretch(counts[i].rectTransform, 6f);
            }

            itemName = AddText("Item Name", transform, Ui.Bottom, new Vector2(0f, 125f), new Vector2(600f, 40f), 26, TextAnchor.MiddleCenter);
            chisel = AddText("Chisel", transform, Ui.Bottom, new Vector2(0f, 162f), new Vector2(900f, 40f), 24, TextAnchor.MiddleCenter);
            problem = AddText("Save Problem", transform, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(1500f, 70f), 26, TextAnchor.MiddleCenter);
        }

        /// <summary>Text with a shadow, so it stays readable over the world.</summary>
        static UnityEngine.UI.Text AddText(string label, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, int fontSize, TextAnchor alignment)
        {
            UnityEngine.UI.Text text = Ui.AddText(label, parent, anchor, position, size, fontSize, alignment);
            text.gameObject.AddComponent<UnityEngine.UI.Shadow>().effectDistance = new Vector2(2f, -2f);
            return text;
        }
    }
}
