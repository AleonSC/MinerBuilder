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

        readonly ItemSlot[] slots = new ItemSlot[BlockInteractor.HotbarSize];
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
            for (int i = 0; i < slots.Length; i++)
                slots[i].FrameColor = i == interactor.SelectedSlot ? Ui.Accent : Ui.Panel;

            ItemStack held = interactor.Inventory[interactor.SelectedSlot];
            itemName.text = interactor.Refusal != "" ? interactor.Refusal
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
            for (int i = 0; i < slots.Length; i++)
            {
                ItemStack stack = interactor.Inventory[i];
                slots[i].Show(stack, worldView.Atlas, stack.IsEmpty ? null : worldView.Looks.Resolve(stack.Id, interactor.GetPlacingLook(stack.Id)));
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
            for (int i = 0; i < slots.Length; i++)
            {
                float x = (i - (slots.Length - 1) / 2f) * step;
                slots[i] = ItemSlot.Create($"Slot {i + 1}", transform, Ui.Bottom, new Vector2(x, 60f), SlotSize);
            }

            itemName = Ui.AddShadowText("Item Name", transform, Ui.Bottom, new Vector2(0f, 125f), new Vector2(600f, 40f), 26, TextAnchor.MiddleCenter);
            chisel = Ui.AddShadowText("Chisel", transform, Ui.Bottom, new Vector2(0f, 162f), new Vector2(900f, 40f), 24, TextAnchor.MiddleCenter);
            problem = Ui.AddShadowText("Save Problem", transform, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(1500f, 70f), 26, TextAnchor.MiddleCenter);
        }
    }
}
