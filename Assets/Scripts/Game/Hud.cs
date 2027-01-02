using UnityEngine;
using UnityEngine.InputSystem;

namespace MinerBuilder
{
    /// <summary>Crosshair, hotbar, hints, save warnings and the info that F3 shows. Builds its own canvas.</summary>
    public sealed class Hud : MonoBehaviour
    {
        const float SlotSize = 72f;
        const float SlotGap = 6f;
        const float HealthWidth = BlockInteractor.HotbarSize * (SlotSize + SlotGap) - SlotGap;
        const float FlashSeconds = 0.5f, MessageSeconds = 5f;

        [SerializeField] WorldView worldView;
        [SerializeField] BlockInteractor interactor;
        [SerializeField] WorldSaver saver;
        [SerializeField] PlayerController player;

        readonly ItemSlot[] slots = new ItemSlot[BlockInteractor.HotbarSize];
        UnityEngine.UI.Text itemName, hint;
        UnityEngine.UI.Text problem, message;
        UnityEngine.UI.Image health, flash;
        InfoPanel info;
        float flashLeft, messageLeft;

        void Start()
        {
            BuildCanvas();
            interactor.Inventory.Changed += RefreshSlots;
            interactor.PlacingLookChanged += RefreshSlots;
            worldView.Looks.CurrentChanged += RefreshSlots;
            player.Health.Hurt += OnHurt;
            player.Health.Died += OnDied;
            RefreshSlots();
        }

        void OnDestroy()
        {
            player.Health.Hurt -= OnHurt;
            player.Health.Died -= OnDied;
            interactor.Inventory.Changed -= RefreshSlots;
            interactor.PlacingLookChanged -= RefreshSlots;
            worldView.Looks.CurrentChanged -= RefreshSlots;
        }

        void OnHurt() => flashLeft = FlashSeconds;

        void OnDied()
        {
            flashLeft = FlashSeconds;
            messageLeft = MessageSeconds;
        }

        void Update()
        {
            ShowHealth();
            for (int i = 0; i < slots.Length; i++)
                slots[i].FrameColor = i == interactor.SelectedSlot ? Ui.Accent : Ui.Panel;

            ItemStack held = interactor.Inventory[interactor.SelectedSlot];
            itemName.text = interactor.Refusal != "" ? interactor.Refusal
                : held.IsEmpty ? ""
                : Blocks.Get(held.Id).Uses > 0 ? $"{Blocks.Get(held.Id).Name}, {held.UsesLeft} uses left"
                : Blocks.Get(held.Id).IsBits ? $"{held.Count:N0} {Blocks.Get(held.Id).Name}"
                : Blocks.Get(held.Id).Name;
            hint.text = interactor.Hint;
            problem.text = saver.Problem;

            if (Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame) info.Toggle();
            // A long warning at the top reaches into the corner.
            info.Tick(top: problem.text == "" ? 0f : 80f);
        }

        void ShowHealth()
        {
            health.rectTransform.sizeDelta = new Vector2(HealthWidth * player.Health.Now / Health.Most, health.rectTransform.sizeDelta.y);
            if (player.Paused) return;
            flashLeft = Mathf.Max(0f, flashLeft - Time.deltaTime);
            messageLeft = Mathf.Max(0f, messageLeft - Time.deltaTime);
            flash.color = new Color(Ui.Danger.r, Ui.Danger.g, Ui.Danger.b, 0.35f * flashLeft / FlashSeconds);
            message.text = messageLeft > 0f ? "You died, and woke up where you started with all your things." : "";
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

            flash = Ui.AddImage("Hurt", transform, Ui.Center, Vector2.zero, Vector2.zero, Color.clear);
            Ui.Stretch(flash.rectTransform, 0f);
            Ui.AddImage("Crosshair H", transform, Ui.Center, Vector2.zero, new Vector2(22f, 3f), Ui.Light);
            Ui.AddImage("Crosshair V", transform, Ui.Center, Vector2.zero, new Vector2(3f, 22f), Ui.Light);

            float step = SlotSize + SlotGap;
            for (int i = 0; i < slots.Length; i++)
            {
                float x = (i - (slots.Length - 1) / 2f) * step;
                slots[i] = ItemSlot.Create($"Slot {i + 1}", transform, Ui.Bottom, new Vector2(x, 60f), SlotSize);
            }

            var bar = new Vector2(0f, 106f);
            Ui.AddImage("Health Bar", transform, Ui.Bottom, bar, new Vector2(HealthWidth, 12f), Ui.Panel);
            // It gets shorter from the right.
            health = Ui.AddImage("Health", transform, Ui.Bottom, bar + Vector2.left * (HealthWidth / 2f), new Vector2(HealthWidth, 8f), Ui.Danger);
            health.rectTransform.pivot = new Vector2(0f, 0.5f);

            itemName = Ui.AddShadowText("Item Name", transform, Ui.Bottom, new Vector2(0f, 134f), new Vector2(600f, 40f), 26, TextAnchor.MiddleCenter);
            hint = Ui.AddShadowText("Hint", transform, Ui.Bottom, new Vector2(0f, 171f), new Vector2(900f, 40f), 24, TextAnchor.MiddleCenter);
            Ui.AddShadowText("Keys", transform, Ui.Bottom, new Vector2(475f, 60f), new Vector2(220f, 72f), 22, TextAnchor.MiddleLeft).text = "E   Inventory\nEsc   Menu";
            message = Ui.AddShadowText("Message", transform, Ui.Center, new Vector2(0f, 120f), new Vector2(1200f, 60f), 34, TextAnchor.MiddleCenter);
            problem = Ui.AddShadowText("Save Problem", transform, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(1500f, 70f), 26, TextAnchor.MiddleCenter);
            info = new InfoPanel(transform, worldView, player, interactor);
        }
    }
}
