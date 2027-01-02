using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MinerBuilder
{
    /// <summary>What a villager wants and gives for it, with the player's own things below. Opens when a villager is right-clicked.</summary>
    public sealed class TradeMenu : MonoBehaviour
    {
        const int Columns = 9;
        const float SlotSize = 72f, SlotStep = 78f;
        // The middle of the first row of trades, and of the player's own slots.
        const float Top = 383f, RowStep = 82f;
        const float OwnTop = -147f, HotbarY = -393f;
        /// <summary>The most trades that fit on the screen.</summary>
        public const int MostRows = 6;
        const string TradeHint = "A trade needs everything on the left of it";

        /// <summary>One line with a trade.</summary>
        sealed class Row
        {
            public GameObject Root;
            public readonly ItemSlot[] Wants = new ItemSlot[2];
            public ItemSlot Gives;
            public UnityEngine.UI.Text Name, Left, Button;
            public UnityEngine.UI.Button Press;
        }

        [SerializeField] WorldView worldView;
        [SerializeField] PlayerController player;
        [SerializeField] BlockInteractor interactor;

        readonly List<Row> rows = new List<Row>();
        readonly List<ItemSlot> ownSlots = new List<ItemSlot>();
        // What the trades show, only to look at: what is wanted and what is given, row by row.
        readonly Inventory offers = new Inventory(MostRows * 3);
        GameObject screen;
        UnityEngine.UI.Text title, status;
        Villager villager;
        ItemSlot hovered;
        double restocks;

        Market Market => worldView.State.Market;
        double Age => worldView.World.Growth.Age;

        void Start()
        {
            Ui.AddCanvas(gameObject, order: 10);
            gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            Ui.EnsureEventSystem();
            Build();
            screen.SetActive(false);
            interactor.VillagerOpened += Open;
        }

        void OnDestroy() => interactor.VillagerOpened -= Open;

        // After everything else, so the E that closes this doesn't open the inventory as well.
        void LateUpdate()
        {
            Keyboard keyboard = Keyboard.current;
            if (villager == null || keyboard == null) return;
            if (keyboard.eKey.wasPressedThisFrame || keyboard.iKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame) Close();
            // The villager may get more while the player looks.
            else if (Age >= restocks) Refresh();
        }

        void Open(Villager with)
        {
            villager = with;
            villager.Busy = true;
            title.text = villager.Job.ToString();
            hovered = null;
            player.SetMenuOpen(true);
            screen.SetActive(true);
            Refresh();
            Sounds.Play("click");
        }

        void Close()
        {
            villager.Busy = false;
            villager = null;
            screen.SetActive(false);
            player.SetMenuOpen(false);
            Sounds.Play("click");
        }

        void Do(int trade)
        {
            if (villager == null || !Market.Do(villager, trade, Age, interactor.Inventory, out ItemStack gets)) return;
            interactor.Give(gets);
            Sounds.Play("craft");
            Refresh();
        }

        void Refresh()
        {
            restocks = Market.NextRestock(Age);
            for (int i = 0; i < rows.Count; i++)
            {
                Row row = rows[i];
                bool used = i < villager.Trades.Count;
                row.Root.SetActive(used);
                if (!used) continue;

                Trade trade = villager.Trades[i];
                int left = Market.Left(villager, i, Age);
                bool can = left > 0 && trade.CanPay(interactor.Inventory);
                for (int j = 0; j < row.Wants.Length; j++)
                {
                    bool wanted = j < trade.Wants.Count;
                    row.Wants[j].gameObject.SetActive(wanted);
                    if (wanted) ShowOffer(row.Wants[j], trade.Wants[j], can);
                }
                ShowOffer(row.Gives, trade.Gives, can);
                var faded = new Color(Ui.Light.r, Ui.Light.g, Ui.Light.b, can ? 1f : 0.45f);
                row.Name.text = Describe(trade.Gives);
                row.Name.color = faded;
                row.Left.text = left > 0 ? $"{left} left" : "Sold out, more later";
                row.Press.interactable = can;
                row.Press.targetGraphic.color = can ? Ui.Accent : Ui.Control;
                row.Button.color = can ? Ui.Dark : faded;
            }
            foreach (ItemSlot slot in ownSlots) Show(slot, interactor.Inventory[slot.Index]);
            ShowStatus();
        }

        void ShowOffer(ItemSlot slot, ItemStack stack, bool can)
        {
            offers.Set(slot.Index, stack);
            Show(slot, stack);
            slot.Dim = !can;
        }

        void Show(ItemSlot slot, ItemStack stack) => slot.Show(stack, worldView.Atlas,
            stack.IsEmpty ? null : worldView.Looks.Resolve(stack.Id, interactor.GetPlacingLook(stack.Id)));

        void ShowStatus()
        {
            ItemStack pointed = hovered != null ? hovered.Inventory[hovered.Index] : default;
            status.text = pointed.IsEmpty ? TradeHint : Describe(pointed);
        }

        static string Describe(ItemStack stack) =>
            Blocks.Get(stack.Id).MaxStack == 1 ? Blocks.Get(stack.Id).Name : $"{stack.Count:N0} {Blocks.Get(stack.Id).Name}";

        void Build()
        {
            UnityEngine.UI.Image backdrop = Ui.AddImage("Backdrop", transform, Ui.Center, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.6f));
            backdrop.raycastTarget = true;
            Ui.Stretch(backdrop.rectTransform, 0f);
            screen = backdrop.gameObject;

            Transform panel = Ui.AddPanel("Panel", screen.transform, Vector2.zero, new Vector2(780f, 1000f));
            title = Ui.AddText("Title", panel, Ui.Center, new Vector2(-148f, 456f), new Vector2(400f, 50f), 34, TextAnchor.MiddleLeft);
            Ui.AddText("Close Hint", panel, Ui.Center, new Vector2(198f, 456f), new Vector2(300f, 50f), 22, TextAnchor.MiddleRight).text = "E or Esc to close";

            for (int i = 0; i < MostRows; i++) rows.Add(AddRow(panel, i));

            Ui.AddText("Own Label", panel, Ui.Center, new Vector2(-148f, -88f), new Vector2(400f, 36f), 22, TextAnchor.MiddleLeft).text = "Your items";
            for (int i = 0; i < BlockInteractor.InventorySize; i++)
            {
                // The hotbar comes first, but is at the bottom.
                int row = i / Columns;
                float y = row == 0 ? HotbarY : OwnTop - (row - 1) * SlotStep;
                ItemSlot slot = AddSlot(panel, (i % Columns - (Columns - 1) / 2f) * SlotStep, y);
                slot.Bind(interactor.Inventory, i);
                ownSlots.Add(slot);
            }
            status = Ui.AddText("Status", panel, Ui.Center, new Vector2(0f, -462f), new Vector2(696f, 36f), 20, TextAnchor.MiddleLeft);
        }

        Row AddRow(Transform panel, int index)
        {
            float y = Top - index * RowStep;
            var root = new GameObject($"Trade {index + 1}", typeof(RectTransform));
            root.transform.SetParent(panel, false);
            Transform at = root.transform;
            var row = new Row { Root = root, Gives = AddSlot(at, -96f, y) };
            for (int i = 0; i < row.Wants.Length; i++)
            {
                row.Wants[i] = AddSlot(at, -312f + i * SlotStep, y);
                row.Wants[i].Bind(offers, index * 3 + i);
            }
            row.Gives.Bind(offers, index * 3 + 2);
            Ui.AddText("Arrow", at, Ui.Center, new Vector2(-165f, y), new Vector2(40f, 50f), 34, TextAnchor.MiddleCenter).text = ">";
            row.Name = Ui.AddText("Name", at, Ui.Center, new Vector2(73f, y + 14f), new Vector2(234f, 34f), 22, TextAnchor.MiddleLeft);
            row.Left = Ui.AddText("Left", at, Ui.Center, new Vector2(73f, y - 15f), new Vector2(234f, 28f), 18, TextAnchor.MiddleLeft);
            row.Left.color = new Color(Ui.Light.r, Ui.Light.g, Ui.Light.b, 0.6f);
            row.Press = Ui.AddButton("Trade", at, new Vector2(283f, y), new Vector2(130f, 48f), Ui.Accent, () => Do(index));
            row.Button = Ui.AddText("Label", row.Press.transform, Ui.Center, Vector2.zero, Vector2.zero, 24, TextAnchor.MiddleCenter);
            Ui.Stretch(row.Button.rectTransform, 4f);
            row.Button.text = "Trade";
            return row;
        }

        ItemSlot AddSlot(Transform parent, float x, float y)
        {
            ItemSlot slot = ItemSlot.Create("Slot", parent, Ui.Center, new Vector2(x, y), SlotSize);
            slot.FrameColor = Ui.Control;
            slot.Entered += entered =>
            {
                hovered = entered;
                ShowStatus();
            };
            slot.Left += left =>
            {
                if (hovered == left) hovered = null;
                ShowStatus();
            };
            return slot;
        }
    }
}
