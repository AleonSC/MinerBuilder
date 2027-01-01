using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Crosshair, hotbar, hints and save warnings. Builds its own canvas.</summary>
    public sealed class Hud : MonoBehaviour
    {
        const float SlotSize = 72f;
        const float SlotGap = 6f;

        [SerializeField] WorldView worldView;
        [SerializeField] BlockInteractor interactor;
        [SerializeField] WorldSaver saver;

        readonly ItemSlot[] slots = new ItemSlot[BlockInteractor.HotbarSize];
        UnityEngine.UI.Text itemName, hint;
        UnityEngine.UI.Text problem;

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
                : Blocks.Get(held.Id).Uses > 0 ? $"{Blocks.Get(held.Id).Name}, {held.UsesLeft} uses left"
                : Blocks.Get(held.Id).IsBits ? $"{held.Count:N0} {Blocks.Get(held.Id).Name}"
                : Blocks.Get(held.Id).Name;
            hint.text = interactor.Chiselling || interactor.PlacingBits
                ? $"{(interactor.Chiselling ? "Left click cuts" : "Right click places")} bits, {interactor.ChiselSize} wide   R to change size"
                : interactor.Hint;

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

            float step = SlotSize + SlotGap;
            for (int i = 0; i < slots.Length; i++)
            {
                float x = (i - (slots.Length - 1) / 2f) * step;
                slots[i] = ItemSlot.Create($"Slot {i + 1}", transform, Ui.Bottom, new Vector2(x, 60f), SlotSize);
            }

            itemName = Ui.AddShadowText("Item Name", transform, Ui.Bottom, new Vector2(0f, 125f), new Vector2(600f, 40f), 26, TextAnchor.MiddleCenter);
            hint = Ui.AddShadowText("Hint", transform, Ui.Bottom, new Vector2(0f, 162f), new Vector2(900f, 40f), 24, TextAnchor.MiddleCenter);
            problem = Ui.AddShadowText("Save Problem", transform, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(1500f, 70f), 26, TextAnchor.MiddleCenter);
        }
    }
}
