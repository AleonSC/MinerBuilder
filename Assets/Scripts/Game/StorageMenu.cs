using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace MinerBuilder
{
    /// <summary>
    /// The item screen. E or I opens it with a small crafting grid. Right-clicking a block opens it with what is
    /// in there: a chest's slots, a machine, the list of a sorting pipe or a big crafting grid. The player's
    /// own slots are always below.
    /// </summary>
    public sealed class StorageMenu : MonoBehaviour
    {
        const int Columns = 9;
        const float SlotSize = 72f;
        const float SlotStep = 78f;
        // Middle of the top row of slots, and of the player's own.
        const float Top = 270f;
        const float OwnTop = 5f;
        const float HotbarY = -241f;
        const string MoveHint = "Left click for the whole pile   Right click for half or one   Shift click to send it across";
        const string FilterHint = "Click one of your items to add it   Click it above to remove it";
        const string CraftHint = "Click a recipe on the right to lay it out   Shift click the result to make all";

        [SerializeField] WorldView worldView;
        [SerializeField] PlayerController player;
        [SerializeField] BlockInteractor interactor;

        readonly List<ItemSlot> ownSlots = new List<ItemSlot>();
        readonly List<ItemSlot> chestSlots = new List<ItemSlot>();
        readonly ItemSlot[] machineSlots = new ItemSlot[Machine.Slots];
        // Never holds anything. It gives the filter slots something to be bound to.
        readonly Inventory filterView = new Inventory(Columns);
        readonly List<ItemSlot> filterSlots = new List<ItemSlot>();
        readonly List<ItemSlot> gridSlots = new List<ItemSlot>();
        // What the recipes and the grid make, only to look at.
        readonly Inventory book = new Inventory(Recipe.All.Count);
        readonly List<ItemSlot> bookSlots = new List<ItemSlot>();
        readonly Inventory result = new Inventory(1);
        ItemSlot resultSlot;
        GameObject screen, chestPage, machinePage, filterPage, craftPage;
        RectTransform panel;
        UnityEngine.UI.Text title, status, machineHelp;
        RectTransform progressFill, fuelFill;
        ItemSlot pointer;
        // The slots that are open, of a chest or a machine. Null on the crafting page.
        Inventory chest;
        Machine machine;
        // The sorting pipe that is open.
        Vector3Int? sorter;
        bool atTable;
        ItemSlot hovered;
        // The slot the last press picked a pile up from, to tell a drag from a click.
        ItemSlot pickedFrom;
        // True while the right button is held to leave one block in every slot it passes.
        bool spreading;
        bool changed;

        bool IsChest => chest != null && machine == null;
        Inventory Own => interactor.Inventory;
        Inventory Carried => interactor.Carried;
        Crafting Crafting => interactor.Crafting;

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
            Mouse mouse = Mouse.current;
            if (keyboard == null || mouse == null) return;

            bool toggled = keyboard.eKey.wasPressedThisFrame || keyboard.iKey.wasPressedThisFrame;
            if (!screen.activeSelf)
            {
                if (player.HasControl && toggled) Open(null, null, null, false, "Inventory and crafting");
                return;
            }

            if (toggled || keyboard.escapeKey.wasPressedThisFrame)
            {
                Close();
                return;
            }
            if (!mouse.rightButton.isPressed) spreading = false;
            if (machine != null) ShowTimers();
            if (changed) Refresh();
            MovePointer(mouse);
        }

        void OpenBlock(Vector3Int position)
        {
            BlockType block = Blocks.Get(worldView.World.GetBlock(position));
            machineHelp.text = DescribeMachine(block.Id);
            Open(worldView.World.GetContainer(position), worldView.World.GetMachine(position),
                block.IsSorter ? position : (Vector3Int?)null, block.IsTable, block.Name);
        }

        void Open(Inventory container, Machine openedMachine, Vector3Int? openedSorter, bool table, string heading)
        {
            chest = container;
            machine = openedMachine;
            sorter = openedSorter;
            atTable = table;
            title.text = heading;
            chestPage.SetActive(IsChest);
            machinePage.SetActive(machine != null);
            filterPage.SetActive(sorter.HasValue);
            craftPage.SetActive(chest == null && !sorter.HasValue);
            for (int i = 0; i < chestSlots.Count; i++)
            {
                bool used = IsChest && i < chest.Size;
                chestSlots[i].gameObject.SetActive(used);
                if (used) chestSlots[i].Bind(chest, i);
            }

            for (int i = 0; machine != null && i < machineSlots.Length; i++) machineSlots[i].Bind(chest, i);
            for (int i = 0; i < gridSlots.Count; i++)
                gridSlots[i].gameObject.SetActive(atTable || (i % Crafting.Width < Crafting.HandWidth && i / Crafting.Width < Crafting.HandWidth));
            if (machine != null) ShowTimers();

            player.SetMenuOpen(true);
            screen.SetActive(true);
            Listen(true);
            Refresh();
            MovePointer(Mouse.current);
            Sounds.Play(IsChest ? "chest_open" : "click");
        }

        void Close()
        {
            Listen(false);
            Crafting.ReturnTo(Own);
            Carried.MoveTo(0, Own);
            // Whatever has no room goes on the ground.
            for (int i = 0; i < Crafting.Grid.Size; i++) ThrowFrom(Crafting.Grid, i);
            ThrowFrom(Carried, 0);
            hovered = pickedFrom = null;
            screen.SetActive(false);
            player.SetMenuOpen(false);
            Sounds.Play(IsChest ? "chest_close" : "click");
        }

        void Listen(bool on)
        {
            foreach (Inventory inventory in new[] { Own, Carried, Crafting.Grid, chest })
            {
                if (inventory == null) continue;
                inventory.Changed -= OnChanged;
                if (on) inventory.Changed += OnChanged;
            }
        }

        // One click can change several slots, so everything is drawn once afterwards.
        void OnChanged() => changed = true;

        // Moving items

        void OnPressed(ItemSlot slot, PointerEventData data)
        {
            bool left = data.button == PointerEventData.InputButton.Left;
            if (!left && data.button != PointerEventData.InputButton.Right) return;
            Keyboard keyboard = Keyboard.current;
            bool shift = keyboard != null && keyboard.leftShiftKey.isPressed;
            ItemStack stack = slot.Inventory[slot.Index];
            pickedFrom = null;

            if (slot.Inventory == book) LayOut(Recipe.All[slot.Index]);
            else if (slot == resultSlot)
            {
                ItemStack makes = result[0];
                if (shift) Crafting.CraftAll(Own);
                else Crafting.Craft(Carried);
                if (changed && !makes.IsEmpty) Sounds.Play("craft");
                return;
            }
            else if (slot.Inventory == filterView)
            {
                if (slot.Index < Filter.Count) ChangeFilter(Filter[slot.Index]);
            }
            else if (sorter.HasValue) AddToFilter(stack.Id);
            else if (shift) SendAcross(slot);
            else if (Carried[0].IsEmpty)
            {
                if (left) slot.Inventory.DropOnto(slot.Index, Carried, 0);
                else slot.Inventory.MovePart(slot.Index, Carried, 0, HalfOf(stack));
                if (left) pickedFrom = slot;
            }
            else if (left) PutDown(slot);
            else
            {
                PutOne(slot);
                spreading = true;
            }
            if (changed) Sounds.Play("slot");
        }

        void SendAcross(ItemSlot slot)
        {
            if (slot.Inventory != Own) slot.Inventory.MoveTo(slot.Index, Own);
            else if (chest != null) Own.MoveTo(slot.Index, chest);
            else if (slot.Index < BlockInteractor.HotbarSize) Own.MoveTo(slot.Index, Own, BlockInteractor.HotbarSize, Own.Size);
            else Own.MoveTo(slot.Index, Own, 0, BlockInteractor.HotbarSize);
        }

        void PutDown(ItemSlot slot)
        {
            // Nothing can go into a machine's output, but more of the same can come out.
            if (slot.Inventory.Accepts(slot.Index, Carried[0].Id)) Carried.DropOnto(0, slot.Inventory, slot.Index);
            else slot.Inventory.MovePart(slot.Index, Carried, 0, int.MaxValue);
        }

        void PutOne(ItemSlot slot)
        {
            if (Carried.MovePart(0, slot.Inventory, slot.Index, Blocks.Get(Carried[0].Id).Unit) > 0) Sounds.Play("slot");
        }

        static int HalfOf(ItemStack stack) => stack.Count < 2 ? stack.Voxels : (stack.Count + 1) / 2 * Blocks.Get(stack.Id).Unit;

        bool HoldsItems(ItemSlot slot) => slot != resultSlot && slot.Inventory != book && slot.Inventory != filterView;

        /// <summary>The button came up over another slot than it went down on, so the pile was dragged there.</summary>
        void OnDropped(ItemSlot slot, PointerEventData data)
        {
            if (pickedFrom == null || pickedFrom == slot || data.button != PointerEventData.InputButton.Left) return;
            if (HoldsItems(slot) && slot.Inventory.Accepts(slot.Index, Carried[0].Id)) Carried.DropOnto(0, slot.Inventory, slot.Index);
            if (changed) Sounds.Play("slot");
            pickedFrom = null;
        }

        void OnDragEnded(ItemSlot slot, PointerEventData data)
        {
            if (pickedFrom == slot) OnPressedOutside(data);
        }

        /// <summary>Throws the pile on the pointer, or one of it with the right button, if it is not over the panel.</summary>
        void OnPressedOutside(PointerEventData data)
        {
            if (RectTransformUtility.RectangleContainsScreenPoint(panel, data.position, data.pressEventCamera)) return;
            ItemStack thrown = Carried[0];
            if (data.button == PointerEventData.InputButton.Right) thrown.Voxels = Mathf.Min(thrown.Voxels, Blocks.Get(thrown.Id).Unit);
            if (!thrown.IsEmpty && Carried.TakeVoxels(0, thrown.Voxels)) interactor.Throw(thrown);
        }

        void ThrowFrom(Inventory inventory, int slot)
        {
            interactor.Throw(inventory[slot]);
            inventory.Set(slot, default);
        }

        void LayOut(Recipe recipe)
        {
            if (Fits(recipe)) Crafting.LayOut(recipe, Own);
        }

        bool Fits(Recipe recipe) => atTable || (recipe.Width <= Crafting.HandWidth && recipe.Height <= Crafting.HandWidth);

        List<ushort> Filter => worldView.World.GetPipe(sorter.Value).Filter;

        void AddToFilter(ushort id)
        {
            if (id != Blocks.Air && !Filter.Contains(id) && Filter.Count < filterSlots.Count) ChangeFilter(id);
        }

        void ChangeFilter(ushort id)
        {
            worldView.World.ToggleFilter(sorter.Value, id);
            Sounds.Play("slot");
            Refresh();
        }

        void OnEntered(ItemSlot slot)
        {
            hovered = slot;
            if (spreading && HoldsItems(slot)) PutOne(slot);
            Refresh();
        }

        void OnLeft(ItemSlot slot)
        {
            if (hovered == slot) hovered = null;
            Refresh();
        }

        void MovePointer(Mouse mouse)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)screen.transform, mouse.position.ReadValue(), null, out Vector2 point);
            ((RectTransform)pointer.transform).anchoredPosition = point;
        }

        // Building and drawing

        void Build()
        {
            UnityEngine.UI.Image backdrop = Ui.AddImage("Backdrop", transform, Ui.Center, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.6f));
            backdrop.raycastTarget = true;
            Ui.Stretch(backdrop.rectTransform, 0f);
            backdrop.gameObject.AddComponent<PressArea>().Pressed += OnPressedOutside;
            screen = backdrop.gameObject;

            panel = Ui.AddImage("Panel", screen.transform, Ui.Center, Vector2.zero, new Vector2(780f, 760f), Ui.SolidPanel).rectTransform;
            title = Ui.AddText("Title", panel, Ui.Center, new Vector2(-148f, 340f), new Vector2(400f, 50f), 34, TextAnchor.MiddleLeft);
            Ui.AddText("Close Hint", panel, Ui.Center, new Vector2(198f, 340f), new Vector2(300f, 50f), 22, TextAnchor.MiddleRight).text = "E or Esc to close";

            chestPage = AddPage("Chest", panel);
            int most = 0;
            for (ushort id = 0; id < Blocks.Count; id++) most = Mathf.Max(most, Blocks.Get(id).Slots);
            for (int i = 0; i < most; i++) chestSlots.Add(AddSlot(chestPage.transform, i % Columns, Top - i / Columns * SlotStep));

            BuildMachinePage();
            BuildFilterPage();
            BuildCraftPage();

            Ui.AddText("Own Label", panel, Ui.Center, new Vector2(-148f, 58f), new Vector2(400f, 36f), 22, TextAnchor.MiddleLeft).text = "Your items";
            for (int i = 0; i < Own.Size; i++)
            {
                int row = i / Columns - 1;
                ItemSlot slot = AddSlot(panel, i % Columns, row < 0 ? HotbarY : OwnTop - row * SlotStep);
                slot.Bind(Own, i);
                ownSlots.Add(slot);
            }

            status = Ui.AddText("Status", panel, Ui.Center, new Vector2(0f, -330f), new Vector2(740f, 50f), 20, TextAnchor.MiddleCenter);
            pointer = ItemSlot.Create("Carried", screen.transform, Ui.Center, Vector2.zero, SlotSize, framed: false);
        }

        void BuildFilterPage()
        {
            filterPage = AddPage("Filter", panel);
            Ui.AddText("Filter Label", filterPage.transform, Ui.Center, new Vector2(0f, Top), new Vector2(696f, 60f), 22, TextAnchor.MiddleLeft).text =
                "Only lets these through. While it is empty, everything can pass.";
            for (int i = 0; i < Columns; i++)
            {
                ItemSlot slot = AddSlot(filterPage.transform, i, Top - SlotStep);
                slot.Bind(filterView, i);
                filterSlots.Add(slot);
            }
        }

        void BuildCraftPage()
        {
            craftPage = AddPage("Craft", panel);
            for (int i = 0; i < Crafting.Grid.Size; i++)
            {
                ItemSlot slot = AddSlot(craftPage.transform, i % Crafting.Width, Top - i / Crafting.Width * SlotStep);
                slot.Bind(Crafting.Grid, i);
                gridSlots.Add(slot);
            }
            Ui.AddText("Arrow", craftPage.transform, Ui.Center, new Vector2(-97f, Top - SlotStep), new Vector2(40f, 50f), 34, TextAnchor.MiddleCenter).text = ">";
            resultSlot = AddSlot(craftPage.transform, new Vector2(-38f, Top - SlotStep), SlotSize);
            resultSlot.Bind(result, 0);

            // The biggest slots that all fit beside the grid.
            const float width = 324f, height = 234f;
            float step = SlotStep;
            while ((int)(width / step) * (int)(height / step) < book.Size) step -= 1f;
            var columns = (int)(width / step);
            for (int i = 0; i < book.Size; i++)
            {
                var place = new Vector2(24f + step * (i % columns + 0.5f), 309f - step * (i / columns + 0.5f));
                ItemSlot slot = AddSlot(craftPage.transform, place, step - 6f);
                slot.Bind(book, i);
                book.Set(i, Recipe.All[i].Makes);
                bookSlots.Add(slot);
            }
        }

        void BuildMachinePage()
        {
            machinePage = AddPage("Machine", panel);
            Transform page = machinePage.transform;
            const float middle = Top - SlotStep, bottom = Top - 2f * SlotStep;
            machineSlots[Machine.Input] = AddSlot(page, 0, Top);
            machineSlots[Machine.Fuel] = AddSlot(page, 0, bottom);
            machineSlots[Machine.Output] = AddSlot(page, 3, middle);
            progressFill = AddBar("Progress", page, new Vector2(-195f, middle), new Vector2(130f, 16f));
            fuelFill = AddBar("Fuel Left", page, new Vector2(-312f, middle), new Vector2(SlotSize, 16f));
            Ui.AddText("Fuel Label", page, Ui.Center, new Vector2(-200f, bottom), new Vector2(130f, 40f), 22, TextAnchor.MiddleLeft).text = "Fuel";
            machineHelp = Ui.AddText("Help", page, Ui.Center, new Vector2(170f, middle), new Vector2(360f, 230f), 20, TextAnchor.MiddleLeft);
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
            lines.Add($"Burns {string.Join(", ", fuels)}");
            return string.Join("\n", lines);
        }

        static GameObject AddPage(string label, Transform parent)
        {
            var page = new GameObject(label, typeof(RectTransform));
            page.transform.SetParent(parent, false);
            return page;
        }

        ItemSlot AddSlot(Transform parent, int column, float y) =>
            AddSlot(parent, new Vector2((column - (Columns - 1) / 2f) * SlotStep, y), SlotSize);

        ItemSlot AddSlot(Transform parent, Vector2 center, float size)
        {
            ItemSlot slot = ItemSlot.Create("Slot", parent, Ui.Center, center, size);
            slot.FrameColor = Ui.Control;
            slot.Pressed += OnPressed;
            slot.DragEnded += OnDragEnded;
            slot.Dropped += OnDropped;
            slot.Entered += OnEntered;
            slot.Left += OnLeft;
            return slot;
        }

        void Refresh()
        {
            changed = false;
            foreach (ItemSlot slot in ownSlots) Show(slot);
            for (int i = 0; chest != null && i < chest.Size; i++) Show(machine != null ? machineSlots[i] : chestSlots[i]);
            for (int i = 0; sorter.HasValue && i < filterSlots.Count; i++)
            {
                ushort id = FilterItem(i);
                filterSlots[i].ShowKind(id, worldView.Atlas, LookOf(id));
            }
            if (craftPage.activeSelf) ShowCrafting();
            Show(pointer, Carried[0]);
            status.text = DescribeHovered();
        }

        void ShowCrafting()
        {
            foreach (ItemSlot slot in gridSlots) Show(slot);
            result.Set(0, Crafting.Current?.Makes ?? default);
            Show(resultSlot);
            for (int i = 0; i < bookSlots.Count; i++)
            {
                Recipe recipe = Recipe.All[i];
                Show(bookSlots[i]);
                bookSlots[i].Dim = !Fits(recipe) || !Crafting.CanLayOut(recipe, Own);
                bookSlots[i].FrameColor = recipe == Crafting.Current ? Ui.Accent : Ui.Control;
            }
        }

        string DescribeHovered()
        {
            if (hovered != null && hovered.Inventory == book) return DescribeRecipe(Recipe.All[hovered.Index]);
            if (hovered != null && hovered.Inventory == filterView && sorter.HasValue && FilterItem(hovered.Index) != Blocks.Air)
                return Blocks.Get(FilterItem(hovered.Index)).Name;
            ItemStack pointed = hovered != null ? hovered.Inventory[hovered.Index] : default;
            return !pointed.IsEmpty ? Describe(pointed) : sorter.HasValue ? FilterHint : chest != null ? MoveHint : CraftHint;
        }

        string DescribeRecipe(Recipe recipe)
        {
            var needs = new List<string>();
            foreach (KeyValuePair<ushort, int> need in recipe.Needs) needs.Add($"{need.Value}x {Blocks.Get(need.Key).Name}");
            string makes = recipe.Makes.Count > 1 ? $"{recipe.Makes.Count}x {Blocks.Get(recipe.Makes.Id).Name}" : Blocks.Get(recipe.Makes.Id).Name;
            return $"{makes} from {string.Join(" and ", needs)}{(Fits(recipe) ? "" : ", at a Crafting Table")}";
        }

        ushort FilterItem(int index) => index < Filter.Count ? Filter[index] : Blocks.Air;

        void Show(ItemSlot slot) => Show(slot, slot.Inventory[slot.Index]);

        void Show(ItemSlot slot, ItemStack stack) => slot.Show(stack, worldView.Atlas, LookOf(stack.Id));

        BlockLook LookOf(ushort id) => id == Blocks.Air ? null : worldView.Looks.Resolve(id, interactor.GetPlacingLook(id));

        static string Describe(ItemStack stack)
        {
            BlockType type = Blocks.Get(stack.Id);
            return type.Uses > 0 ? $"{type.Name}, {stack.UsesLeft} uses left" : $"{type.Name}, {stack.Count:N0}";
        }
    }
}
