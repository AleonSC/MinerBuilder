using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace MinerBuilder
{
    /// <summary>
    /// The item screen. Right-clicking a chest opens it with the chest's slots, E opens it with the
    /// things you can make. The hotbar is below either one.
    /// </summary>
    public sealed class StorageMenu : MonoBehaviour
    {
        const int Columns = 9;
        const float SlotSize = 84f;
        const float SlotStep = 92f;
        const string ChestHint = "Click to move a pile   Right click to move one   Drag to rearrange";
        const string MakeHint = "Drag to rearrange your hotbar";

        sealed class RecipeRow
        {
            public Recipe Recipe;
            public ItemSlot Icon;
            public UnityEngine.UI.Button Button;
        }

        [SerializeField] WorldView worldView;
        [SerializeField] PlayerController player;
        [SerializeField] BlockInteractor interactor;

        readonly List<ItemSlot> hotbarSlots = new List<ItemSlot>();
        readonly List<ItemSlot> chestSlots = new List<ItemSlot>();
        readonly List<RecipeRow> recipeRows = new List<RecipeRow>();
        GameObject screen, chestPage, makePage;
        UnityEngine.UI.Text title, status;
        BlockIcon ghost;
        Inventory chest;
        ItemSlot hovered, dragged;

        void Start()
        {
            Ui.AddCanvas(gameObject, order: 10);
            gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            Ui.EnsureEventSystem();
            Build();
            screen.SetActive(false);
            interactor.ContainerOpened += OpenChest;
        }

        void OnDestroy()
        {
            interactor.ContainerOpened -= OpenChest;
            Listen(false);
        }

        void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (screen.activeSelf)
            {
                if (keyboard.eKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame) Close();
            }
            else if (player.HasControl && keyboard.eKey.wasPressedThisFrame) Open(null, "Make");
        }

        void OpenChest(Vector3Int block)
        {
            Open(worldView.World.GetContainer(block), Blocks.Get(worldView.World.GetBlock(block)).Name);
        }

        void Open(Inventory container, string heading)
        {
            chest = container;
            title.text = heading;
            chestPage.SetActive(chest != null);
            makePage.SetActive(chest == null);
            for (int i = 0; i < chestSlots.Count; i++)
            {
                bool used = chest != null && i < chest.Size;
                chestSlots[i].gameObject.SetActive(used);
                if (used) chestSlots[i].Bind(chest, i);
            }

            player.SetMenuOpen(true);
            screen.SetActive(true);
            Listen(true);
            Refresh();
        }

        void Close()
        {
            Listen(false);
            StopDragging();
            hovered = null;
            screen.SetActive(false);
            player.SetMenuOpen(false);
        }

        void Listen(bool on)
        {
            interactor.Inventory.Changed -= Refresh;
            if (chest != null) chest.Changed -= Refresh;
            if (!on) return;
            interactor.Inventory.Changed += Refresh;
            if (chest != null) chest.Changed += Refresh;
        }

        // Moving items. A dragged pile stays in its slot until it is dropped, so it can't get lost.

        void OnClicked(ItemSlot slot, PointerEventData data)
        {
            if (chest == null) return;
            Inventory other = slot.Inventory == chest ? interactor.Inventory : chest;
            if (data.button == PointerEventData.InputButton.Left) slot.Inventory.MoveTo(slot.Index, other, int.MaxValue);
            else if (data.button == PointerEventData.InputButton.Right) slot.Inventory.MoveTo(slot.Index, other, CarvedBlock.Volume);
        }

        void OnDragStarted(ItemSlot slot, PointerEventData data)
        {
            ItemStack stack = slot.Inventory[slot.Index];
            if (data.button != PointerEventData.InputButton.Left || stack.IsEmpty) return;
            dragged = slot;
            ghost.Show(worldView.Atlas, stack.Id, LookOf(stack.Id));
            ghost.gameObject.SetActive(true);
            OnDragMoved(slot, data);
        }

        void OnDragMoved(ItemSlot slot, PointerEventData data)
        {
            if (slot != dragged) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)screen.transform, data.position, data.pressEventCamera, out Vector2 point);
            ghost.rectTransform.anchoredPosition = point;
        }

        void OnDragEnded(ItemSlot slot, PointerEventData data)
        {
            if (slot == dragged) StopDragging();
        }

        void OnDropped(ItemSlot slot, PointerEventData data)
        {
            if (dragged != null && data.button == PointerEventData.InputButton.Left)
                dragged.Inventory.DropOnto(dragged.Index, slot.Inventory, slot.Index);
        }

        void StopDragging()
        {
            dragged = null;
            ghost.gameObject.SetActive(false);
        }

        void OnEntered(ItemSlot slot)
        {
            hovered = slot;
            Refresh();
        }

        void OnLeft(ItemSlot slot)
        {
            if (hovered == slot) hovered = null;
            Refresh();
        }

        // Building and drawing

        void Build()
        {
            UnityEngine.UI.Image backdrop = Ui.AddImage("Backdrop", transform, Ui.Center, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.6f));
            backdrop.raycastTarget = true;
            Ui.Stretch(backdrop.rectTransform, 0f);
            screen = backdrop.gameObject;

            Transform panel = Ui.AddImage("Panel", screen.transform, Ui.Center, Vector2.zero, new Vector2(900f, 640f), Ui.SolidPanel).transform;
            title = Ui.AddText("Title", panel, Ui.Center, new Vector2(-210f, 275f), new Vector2(400f, 50f), 34, TextAnchor.MiddleLeft);
            Ui.AddText("Close Hint", panel, Ui.Center, new Vector2(210f, 275f), new Vector2(400f, 50f), 22, TextAnchor.MiddleRight).text = "E or Esc to close";

            chestPage = AddPage("Chest", panel);
            int most = 0;
            for (ushort id = 0; id < Blocks.Count; id++) most = Mathf.Max(most, Blocks.Get(id).Slots);
            for (int i = 0; i < most; i++) chestSlots.Add(AddSlot(chestPage.transform, i % Columns, 192f - i / Columns * SlotStep));

            makePage = AddPage("Make", panel);
            for (int i = 0; i < Recipe.All.Count; i++) recipeRows.Add(AddRecipe(Recipe.All[i], 192f - i * SlotStep));

            Ui.AddText("Hotbar Label", panel, Ui.Center, new Vector2(-210f, -90f), new Vector2(400f, 40f), 24, TextAnchor.MiddleLeft).text = "Hotbar";
            for (int i = 0; i < BlockInteractor.HotbarSize; i++)
            {
                ItemSlot slot = AddSlot(panel, i, -160f);
                slot.Bind(interactor.Inventory, i);
                hotbarSlots.Add(slot);
            }

            status = Ui.AddText("Status", panel, Ui.Center, new Vector2(0f, -260f), new Vector2(820f, 50f), 22, TextAnchor.MiddleCenter);
            ghost = Ui.Add<BlockIcon>("Dragged", screen.transform, Ui.Center, Vector2.zero, Vector2.one * SlotSize);
            ghost.gameObject.SetActive(false);
        }

        static GameObject AddPage(string label, Transform parent)
        {
            var page = new GameObject(label, typeof(RectTransform));
            page.transform.SetParent(parent, false);
            return page;
        }

        ItemSlot AddSlot(Transform parent, int column, float y)
        {
            float x = (column - (Columns - 1) / 2f) * SlotStep;
            ItemSlot slot = ItemSlot.Create("Slot", parent, Ui.Center, new Vector2(x, y), SlotSize);
            slot.FrameColor = Ui.Control;
            slot.Clicked += OnClicked;
            slot.DragStarted += OnDragStarted;
            slot.DragMoved += OnDragMoved;
            slot.DragEnded += OnDragEnded;
            slot.Dropped += OnDropped;
            slot.Entered += OnEntered;
            slot.Left += OnLeft;
            return slot;
        }

        RecipeRow AddRecipe(Recipe recipe, float y)
        {
            Transform page = makePage.transform;
            var row = new RecipeRow { Recipe = recipe, Icon = ItemSlot.Create("Makes", page, Ui.Center, new Vector2(-368f, y), SlotSize) };

            var needs = new List<string>();
            foreach (KeyValuePair<ushort, int> need in recipe.Needs)
                needs.Add($"{need.Value / CarvedBlock.Volume} {Blocks.Get(need.Key).Name}");
            Ui.AddText("Needs", page, Ui.Center, new Vector2(-60f, y), new Vector2(480f, 60f), 24, TextAnchor.MiddleLeft).text =
                $"{Blocks.Get(recipe.Makes.Id).Name}   needs {string.Join(", ", needs)}";
            row.Button = Ui.AddTextButton("Make", page, new Vector2(320f, y), new Vector2(180f, 60f), Ui.Accent,
                () => interactor.Inventory.Exchange(recipe.Needs, recipe.Makes)).GetComponentInParent<UnityEngine.UI.Button>();
            return row;
        }

        void Refresh()
        {
            foreach (ItemSlot slot in hotbarSlots) Show(slot, slot.Inventory[slot.Index]);
            if (chest != null)
                for (int i = 0; i < chest.Size; i++) Show(chestSlots[i], chest[i]);
            foreach (RecipeRow row in recipeRows)
            {
                Show(row.Icon, row.Recipe.Makes);
                row.Button.interactable = interactor.Inventory.CanExchange(row.Recipe.Needs, row.Recipe.Makes);
            }

            ItemStack pointed = hovered != null ? hovered.Inventory[hovered.Index] : default;
            status.text = pointed.IsEmpty ? chest != null ? ChestHint : MakeHint : Describe(pointed);
        }

        void Show(ItemSlot slot, ItemStack stack) => slot.Show(stack, worldView.Atlas, LookOf(stack.Id));

        BlockLook LookOf(ushort id) => id == Blocks.Air ? null : worldView.Looks.Resolve(id, interactor.GetPlacingLook(id));

        static string Describe(ItemStack stack)
        {
            string text = Blocks.Get(stack.Id).Name;
            if (stack.Count > 0) text += $", {stack.Count} {(stack.Count == 1 ? "block" : "blocks")}";
            if (stack.Loose > 0) text += $", {stack.Loose:N0} loose {(stack.Loose == 1 ? "voxel" : "voxels")}";
            return text;
        }
    }
}
