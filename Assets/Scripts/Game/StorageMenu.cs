using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace MinerBuilder
{
    /// <summary>
    /// The item screen. Right-clicking a chest or machine opens it with the slots in there, E opens it
    /// with the things you can make. On a sorting pipe it shows what the pipe lets through. The hotbar is
    /// always below.
    /// </summary>
    public sealed class StorageMenu : MonoBehaviour
    {
        const int Columns = 9;
        const float SlotSize = 84f;
        const float SlotStep = 92f;
        const string ChestHint = "Click to move a pile   Right click to move one   Drag to rearrange";
        const string MachineHint = "Click to move a pile   Right click to move one";
        const string FilterHint = "Click an item in your hotbar to add it   Click it above to remove it";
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
        readonly ItemSlot[] machineSlots = new ItemSlot[Machine.Slots];
        // Never holds anything. It gives the filter slots something to be bound to.
        readonly Inventory filterView = new Inventory(Columns);
        readonly List<ItemSlot> filterSlots = new List<ItemSlot>();
        readonly List<RecipeRow> recipeRows = new List<RecipeRow>();
        GameObject screen, chestPage, machinePage, filterPage, makePage;
        UnityEngine.UI.Text title, status, machineHelp;
        RectTransform progressFill, fuelFill;
        BlockIcon ghost;
        // The slots that are open, of a chest or a machine. Null on the Make page.
        Inventory chest;
        Machine machine;
        // The sorting pipe that is open.
        Vector3Int? sorter;
        ItemSlot hovered, dragged;

        void Start()
        {
            Ui.AddCanvas(gameObject, order: 10);
            gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            Ui.EnsureEventSystem();
            Build();
            screen.SetActive(false);
            interactor.BlockOpened += OpenBlock;
        }

        void OnDestroy()
        {
            interactor.BlockOpened -= OpenBlock;
            Listen(false);
        }

        void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (screen.activeSelf)
            {
                if (keyboard.eKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame) Close();
                else if (machine != null) ShowTimers();
            }
            else if (player.HasControl && keyboard.eKey.wasPressedThisFrame)
            {
                sorter = null;
                Open(null, null, "Make");
            }
        }

        void OpenBlock(Vector3Int block)
        {
            ushort id = worldView.World.GetBlock(block);
            sorter = Blocks.Get(id).IsSorter ? block : (Vector3Int?)null;
            machineHelp.text = DescribeMachine(id);
            Open(worldView.World.GetContainer(block), worldView.World.GetMachine(block), Blocks.Get(id).Name);
        }

        void Open(Inventory container, Machine openedMachine, string heading)
        {
            chest = container;
            machine = openedMachine;
            title.text = heading;
            chestPage.SetActive(chest != null && machine == null);
            machinePage.SetActive(machine != null);
            filterPage.SetActive(sorter.HasValue);
            makePage.SetActive(chest == null && !sorter.HasValue);
            for (int i = 0; i < chestSlots.Count; i++)
            {
                bool used = chest != null && machine == null && i < chest.Size;
                chestSlots[i].gameObject.SetActive(used);
                if (used) chestSlots[i].Bind(chest, i);
            }

            for (int i = 0; machine != null && i < machineSlots.Length; i++) machineSlots[i].Bind(chest, i);
            if (machine != null) ShowTimers();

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
            if (sorter.HasValue)
            {
                if (slot.Inventory != filterView) AddToFilter(slot.Inventory[slot.Index].Id);
                else if (slot.Index < Filter.Count) ChangeFilter(Filter[slot.Index]);
                return;
            }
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
            if (dragged == null || data.button != PointerEventData.InputButton.Left) return;
            if (slot.Inventory == filterView) AddToFilter(dragged.Inventory[dragged.Index].Id);
            else dragged.Inventory.DropOnto(dragged.Index, slot.Inventory, slot.Index);
        }

        List<ushort> Filter => worldView.World.GetPipe(sorter.Value).Filter;

        void AddToFilter(ushort id)
        {
            if (id != Blocks.Air && !Filter.Contains(id) && Filter.Count < filterSlots.Count) ChangeFilter(id);
        }

        void ChangeFilter(ushort id)
        {
            worldView.World.ToggleFilter(sorter.Value, id);
            Refresh();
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

            BuildMachinePage(panel);

            filterPage = AddPage("Filter", panel);
            Ui.AddText("Filter Label", filterPage.transform, Ui.Center, new Vector2(0f, 192f), new Vector2(820f, 60f), 24, TextAnchor.MiddleLeft).text =
                "Only lets these through. While it is empty, everything can pass.";
            for (int i = 0; i < Columns; i++)
            {
                ItemSlot slot = AddSlot(filterPage.transform, i, 100f);
                slot.Bind(filterView, i);
                filterSlots.Add(slot);
            }

            makePage = AddPage("Make", panel);
            for (int i = 0; i < Recipe.All.Count; i++)
                recipeRows.Add(AddRecipe(Recipe.All[i], new Vector2(i % 2 * 418f - 209f, 192f - i / 2 * SlotStep)));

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

        void BuildMachinePage(Transform panel)
        {
            machinePage = AddPage("Machine", panel);
            Transform page = machinePage.transform;
            machineSlots[Machine.Input] = AddSlot(page, 0, 192f);
            machineSlots[Machine.Fuel] = AddSlot(page, 0, 8f);
            machineSlots[Machine.Output] = AddSlot(page, 3, 100f);
            progressFill = AddBar("Progress", page, new Vector2(-230f, 100f), new Vector2(150f, 16f));
            fuelFill = AddBar("Fuel Left", page, new Vector2(-368f, 100f), new Vector2(SlotSize, 16f));
            Ui.AddText("Fuel Label", page, Ui.Center, new Vector2(-250f, 8f), new Vector2(130f, 40f), 24, TextAnchor.MiddleLeft).text = "Fuel";
            machineHelp = Ui.AddText("Help", page, Ui.Center, new Vector2(215f, 100f), new Vector2(390f, 250f), 22, TextAnchor.MiddleLeft);
        }

        static RectTransform AddBar(string label, Transform parent, Vector2 position, Vector2 size)
        {
            RectTransform back = Ui.AddImage(label, parent, Ui.Center, position, size, Ui.Control).rectTransform;
            RectTransform fill = Ui.AddImage("Fill", back, Ui.Center, Vector2.zero, Vector2.zero, Ui.Accent).rectTransform;
            Ui.Stretch(fill, 0f);
            return fill;
        }

        void ShowTimers()
        {
            Process process = machine.Current;
            progressFill.anchorMax = new Vector2(process == null ? 0f : Mathf.Clamp01(machine.Progress / process.Seconds), 1f);
            fuelFill.anchorMax = new Vector2(machine.FuelTotal <= 0f ? 0f : Mathf.Clamp01(machine.FuelLeft / machine.FuelTotal), 1f);
        }

        static string DescribeMachine(ushort id)
        {
            var lines = new List<string>();
            foreach (Process process in Process.All)
                if (process.Machine == id) lines.Add($"{Blocks.Get(process.Takes).Name} makes {process.Makes.Count} {Blocks.Get(process.Makes.Id).Name}");

            var fuels = new List<string>();
            for (ushort fuel = 0; fuel < Blocks.Count; fuel++)
                if (Blocks.Get(fuel).Burns > 0f) fuels.Add(Blocks.Get(fuel).Name);
            lines.Add($"Burns {string.Join(" or ", fuels)}");
            return string.Join("\n", lines);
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

        RecipeRow AddRecipe(Recipe recipe, Vector2 center)
        {
            Transform page = makePage.transform;
            var row = new RecipeRow { Recipe = recipe, Icon = ItemSlot.Create("Makes", page, Ui.Center, center + new Vector2(-159f, 0f), SlotSize) };

            var needs = new List<string>();
            foreach (KeyValuePair<ushort, int> need in recipe.Needs)
                needs.Add($"{need.Value / CarvedBlock.Volume} {Blocks.Get(need.Key).Name}");
            Ui.AddText("Needs", page, Ui.Center, center + new Vector2(-19f, 0f), new Vector2(170f, 70f), 22, TextAnchor.MiddleLeft).text =
                $"{Blocks.Get(recipe.Makes.Id).Name}\nneeds {string.Join(", ", needs)}";
            row.Button = Ui.AddTextButton("Make", page, center + new Vector2(135f, 0f), new Vector2(110f, 56f), Ui.Accent,
                () => interactor.Inventory.Exchange(recipe.Needs, recipe.Makes)).GetComponentInParent<UnityEngine.UI.Button>();
            return row;
        }

        void Refresh()
        {
            foreach (ItemSlot slot in hotbarSlots) Show(slot, slot.Inventory[slot.Index]);
            for (int i = 0; chest != null && i < chest.Size; i++) Show(machine != null ? machineSlots[i] : chestSlots[i], chest[i]);
            for (int i = 0; sorter.HasValue && i < filterSlots.Count; i++)
            {
                ushort id = FilterItem(i);
                filterSlots[i].ShowKind(id, worldView.Atlas, LookOf(id));
            }
            foreach (RecipeRow row in recipeRows)
            {
                Show(row.Icon, row.Recipe.Makes);
                row.Button.interactable = interactor.Inventory.CanExchange(row.Recipe.Needs, row.Recipe.Makes);
            }

            ItemStack pointed = hovered != null ? hovered.Inventory[hovered.Index] : default;
            ushort listed = sorter.HasValue && hovered != null && hovered.Inventory == filterView ? FilterItem(hovered.Index) : Blocks.Air;
            status.text = !pointed.IsEmpty ? Describe(pointed) : listed != Blocks.Air ? Blocks.Get(listed).Name
                : sorter.HasValue ? FilterHint : machine != null ? MachineHint : chest != null ? ChestHint : MakeHint;
        }

        ushort FilterItem(int index) => index < Filter.Count ? Filter[index] : Blocks.Air;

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
