using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace MinerBuilder
{
    /// <summary>Mines and places blocks, or cuts and places bits, where the player is looking.</summary>
    public sealed class BlockInteractor : MonoBehaviour
    {
        public const int HotbarSize = 9;
        /// <summary>All slots the player has. The hotbar comes first.</summary>
        public const int InventorySize = HotbarSize * 4;
        const float RepeatInterval = 0.2f;
        const float HitInterval = 0.45f, HitReach = 4f;

        [SerializeField] WorldView worldView;
        [SerializeField] PlayerController player;
        [SerializeField] Transform head;
        [SerializeField] MonsterView monsterView;
        [SerializeField] VillagerView villagerView;
        [SerializeField] Material outlineMaterial;
        [SerializeField] float reach = 5f;

        readonly byte[] placingLooks = new byte[Blocks.Count];
        readonly Dictionary<ushort, int> counts = new Dictionary<ushort, int>();
        readonly List<ItemStack> contents = new List<ItemStack>();
        readonly System.Random random = new System.Random();
        LooseMesh outline;
        VoxelHit hit;
        bool aiming;
        Monster foe;
        Villager villager;
        bool rightButtonSpent;
        Vector3Int target;
        float nextUseTime;

        // The bits the next cut or fill works on. Found again only when something about it changes.
        readonly List<Vector3Int> selection = new List<Vector3Int>();
        (ChiselMode Mode, Vector3Int Target, Vector3Int Inward, Vector3Int End) selected;
        bool worldChanged;
        // Held down since the drag began. Null when nothing is being drawn.
        ButtonControl dragButton;
        Vector3Int dragStart, dragInward;
        float dragDistance;
        // Letting go of a drag can be refused too, when no button is held that would keep the reason up.
        float refusedUntil;
        (bool Shown, Vector3Int Block) outlined;
        bool selectionChanged;

        /// <summary>Raised when the look for placed blocks changes.</summary>
        public event System.Action PlacingLookChanged;
        /// <summary>Raised with its position when the player opens a chest, machine, sorting pipe or crafting table.</summary>
        public event System.Action<Vector3Int> BlockOpened;
        /// <summary>Raised when the player wants to trade with a villager.</summary>
        public event System.Action<Villager> VillagerOpened;

        /// <summary>Raised after a block is mined, with what was hit.</summary>
        public event System.Action<VoxelHit> BlockBroken;
        /// <summary>Raised when the player places, chisels or throws something.</summary>
        public event System.Action Swung;

        public Inventory Inventory { get; } = new Inventory(InventorySize);
        public Crafting Crafting { get; } = new Crafting();
        /// <summary>The pile on the mouse pointer while the item screen is open.</summary>
        public Inventory Carried { get; } = new Inventory(1);
        public int SelectedSlot { get; private set; }
        /// <summary>How far the current block is mined, from 0 to 1.</summary>
        public float MiningProgress { get; private set; }
        public bool IsMining { get; private set; }
        /// <summary>Why the last use of the mouse did nothing, for the player to read. Otherwise empty.</summary>
        public string Refusal { get; private set; } = "";
        /// <summary>What right click does to the thing under the crosshair, if that isn't obvious. Otherwise empty.</summary>
        public string Hint { get; private set; } = "";
        /// <summary>True while the player holds a chisel, so left click cuts bits instead of mining.</summary>
        public bool Chiselling => Held.Tool == ToolKind.Chisel;
        /// <summary>True while the player holds bits, which can be placed anywhere.</summary>
        public bool PlacingBits => Held.IsBits;
        BlockType Held => Blocks.Get(Inventory[SelectedSlot].Id);
        /// <summary>Which bits are cut or placed at once.</summary>
        public ChiselMode Mode { get; set; } = ChiselMode.Default;
        bool Replacing => Mode.Shape == ChiselShape.Replace;

        void Start()
        {
            outline = new LooseMesh("Outline", null, outlineMaterial, shadows: false);
            worldView.World.BlockChanged += OnBlockChanged;

            WorldState state = worldView.State;
            for (int i = 0; i < Mathf.Min(InventorySize, state.Items.Length); i++) Inventory.Set(i, state.Items[i]);
            // The game was closed with these still on the item screen.
            for (int i = InventorySize; i < state.Items.Length; i++) Give(state.Items[i]);
            SelectedSlot = Mathf.Clamp(state.SelectedSlot, 0, HotbarSize - 1);
            state.PlacingLooks.CopyTo(placingLooks, 0);
            PlacingLookChanged?.Invoke();
        }

        void OnDestroy()
        {
            worldView.World.BlockChanged -= OnBlockChanged;
            outline.Destroy();
        }

        void OnBlockChanged(Vector3Int position) => worldChanged = true;

        public void SaveTo(WorldState state)
        {
            var items = new List<ItemStack>();
            foreach (Inventory inventory in new[] { Inventory, Crafting.Grid, Carried })
                for (int i = 0; i < inventory.Size; i++) items.Add(inventory[i]);
            state.Items = items.ToArray();
            state.SelectedSlot = SelectedSlot;
            placingLooks.CopyTo(state.PlacingLooks, 0);
        }

        void Update()
        {
            Mouse mouse = Mouse.current;
            Keyboard keyboard = Keyboard.current;
            bool active = player.HasControl && mouse != null && keyboard != null;
            hit = default;
            // Bits go to where plants are, and a chisel can't cut them.
            aiming = active && VoxelPhysics.Raycast(worldView.World, head.position, head.forward, reach, out hit, hitPlants: !(Chiselling || PlacingBits));
            // A monster or a villager is in the way of the block behind it.
            float clear = aiming ? Mathf.Min(hit.Distance, HitReach) : HitReach;
            foe = active && dragButton == null ? monsterView.Monsters.Find(head.position, head.forward, clear) : null;
            villager = active && dragButton == null && foe == null ? villagerView.Villagers.Find(head.position, head.forward, clear) : null;
            aiming &= foe == null && villager == null;

            if (active)
            {
                SelectSlot(mouse, keyboard);
                if (keyboard.qKey.wasPressedThisFrame) ThrowOne();
            }
            if (!active || !(Chiselling || PlacingBits)) dragButton = null;

            bool drawing = dragButton != null;
            FindBits();
            ShowOutline();
            ShowHint();

            bool pressing = aiming && (mouse.leftButton.isPressed || mouse.rightButton.isPressed);
            if (!pressing && Time.time >= refusedUntil) Refusal = "";
            if (!active) return;
            Mine(aiming && !drawing && !Chiselling && !(PlacingBits && Replacing) && mouse.leftButton.isPressed);
            if (foe != null && Used(mouse.leftButton, HitInterval)) Hit();
            if (!mouse.rightButton.isPressed) rightButtonSpent = false;
            if (villager != null && mouse.rightButton.wasPressedThisFrame)
            {
                rightButtonSpent = true;
                VillagerOpened?.Invoke(villager);
                return;
            }
            if (drawing) Draw(mouse);
            else if (aiming) UseButtons(mouse, keyboard);
        }

        /// <summary>Hits the monster under the crosshair with whatever the player holds.</summary>
        void Hit()
        {
            Swung?.Invoke();
            if (monsterView.Monsters.Hit(foe, Held.Damage, head.position)) Wear();
        }

        void UseButtons(Mouse mouse, Keyboard keyboard)
        {
            if (PlacingBits && Replacing && Used(mouse.leftButton, RepeatInterval))
            {
                Replace();
                return;
            }
            if (Chiselling && Used(mouse.leftButton, 1f / Held.Speed))
            {
                Refusal = Replacing ? "Hold the bits you want to swap in" : WhyNotCut();
                if (Refusal != "") return;
                if (Mode.IsDrawn) StartDrawing(mouse.leftButton);
                else Cut();
                return;
            }
            // Shift builds against a chest or a pipe's end instead of using it.
            if (mouse.rightButton.wasPressedThisFrame && !keyboard.leftShiftKey.isPressed) rightButtonSpent = UseBlock();
            if (rightButtonSpent || !Used(mouse.rightButton, RepeatInterval)) return;
            if (!PlacingBits) Place();
            else if (Replacing) Replace();
            else if (Mode.IsDrawn) StartDrawing(mouse.rightButton);
            else PlaceBits();
        }

        /// <summary>What is under the crosshair, if anything is in reach.</summary>
        public bool TryGetTarget(out VoxelHit target)
        {
            target = hit;
            return aiming;
        }

        /// <summary>The look given to blocks of this kind when they are placed.</summary>
        public byte GetPlacingLook(ushort block) => placingLooks[Blocks.Get(block).Material];

        public void SetPlacingLook(ushort block, byte look)
        {
            placingLooks[block] = look;
            PlacingLookChanged?.Invoke();
        }

        void SelectSlot(Mouse mouse, Keyboard keyboard)
        {
            for (int i = 0; i < HotbarSize; i++)
                if (keyboard[Key.Digit1 + i].wasPressedThisFrame) SelectedSlot = i;

            float scroll = mouse.scroll.ReadValue().y;
            if (scroll > 0f) SelectedSlot = (SelectedSlot + HotbarSize - 1) % HotbarSize;
            else if (scroll < 0f) SelectedSlot = (SelectedSlot + 1) % HotbarSize;
        }

        /// <summary>True when a button is pressed, then again at intervals while it is held.</summary>
        bool Used(ButtonControl button, float interval)
        {
            if (!button.wasPressedThisFrame && (!button.isPressed || Time.time < nextUseTime)) return false;
            nextUseTime = Time.time + interval;
            return true;
        }

        void Mine(bool mining)
        {
            IsMining = mining;
            if (!mining || hit.Block != target) MiningProgress = 0f;
            target = hit.Block;
            if (!mining) return;

            counts.Clear();
            worldView.World.CountVoxels(hit.Block, counts);
            foreach (ushort id in counts.Keys)
                if (!Blocks.Get(id).Mineable) return;

            BlockType tool = Held;
            MiningProgress += Time.deltaTime / Blocks.Get(hit.Id).SecondsToMine(tool);
            if (MiningProgress >= 1f) Break(tool);
        }

        void Break(BlockType tool)
        {
            VoxelHit broken = hit;
            bool carved = worldView.World.GetBlock(broken.Block) == Blocks.Carved;
            MiningProgress = 0f;
            contents.Clear();
            foreach (KeyValuePair<ushort, int> count in counts)
            {
                BlockType block = Blocks.Get(count.Key);
                if (block.DropsFor(tool)) contents.Add(new ItemStack { Id = carved ? block.Bits : block.Drop, Voxels = count.Value });
            }
            worldView.World.AddContents(broken.Block, contents);
            worldView.World.SetBlock(broken.Block, Blocks.Air);

            foreach (ItemStack stack in contents)
            {
                var side = new Vector3((float)random.NextDouble() - 0.5f, 0f, (float)random.NextDouble() - 0.5f);
                worldView.World.Drops.Add(stack, broken.Block + new Vector3(0.5f, 0.3f, 0.5f) + side * 0.5f, side * 2f + Vector3.up * 2f);
            }
            Sounds.PlayAt($"{Blocks.Get(broken.Id).Sound}_break", broken.Block + Vector3.one * 0.5f);
            if (worldView.World.Water.RunsInto(broken.Block)) Sounds.PlayAt("water_swim", broken.Block + Vector3.one * 0.5f, 0.6f, 0.9f);
            if (!Blocks.Get(broken.Id).IsPlant) Wear();
            BlockBroken?.Invoke(broken);
        }

        /// <summary>Wears down the tool in hand.</summary>
        void Wear(int times = 1)
        {
            bool wasTool = Held.Uses > 0;
            Inventory.Wear(SelectedSlot, times);
            if (wasTool && Inventory[SelectedSlot].IsEmpty) Sounds.Play("tool_break");
        }

        /// <summary>Throws a pile where the player is looking.</summary>
        public void Throw(ItemStack stack)
        {
            if (stack.IsEmpty) return;
            // Long enough to land before it can be picked up again.
            worldView.World.Drops.Add(stack, head.position + Vector3.down * 0.4f, head.forward * 5f + Vector3.up * 1.5f, wait: 1.2f);
            Sounds.Play("throw");
            Swung?.Invoke();
        }

        void ThrowOne()
        {
            ItemStack held = Inventory[SelectedSlot];
            held.Voxels = Mathf.Min(held.Voxels, Held.Unit);
            if (Inventory.TakeVoxels(SelectedSlot, held.Voxels)) Throw(held);
        }

        /// <summary>Puts a pile into the inventory. What doesn't fit lands at the player's feet.</summary>
        public void Give(ItemStack stack)
        {
            if (stack.IsEmpty) return;
            stack.Voxels = Inventory.AddVoxels(stack.Id, stack.Voxels);
            worldView.World.Drops.Add(stack, player.transform.position + Vector3.up * 0.1f, Vector3.zero);
        }

        /// <summary>Opens a chest, machine, sorting pipe or crafting table, or switches a pipe's end. Returns false for anything else.</summary>
        bool UseBlock()
        {
            int end = AimedPipeEnd();
            if (end >= 0)
            {
                worldView.World.TogglePull(hit.Block, end);
                Sounds.PlayAt("pipe_switch", hit.Block + Vector3.one * 0.5f);
                return true;
            }
            BlockType block = Blocks.Get(hit.Id);
            if (block.Slots == 0 && !block.IsSorter && !block.IsTable) return false;
            BlockOpened?.Invoke(hit.Block);
            return true;
        }

        /// <summary>The side of the aimed pipe's end at a chest, or -1.</summary>
        int AimedPipeEnd()
        {
            BlockType block = Blocks.Get(hit.Id);
            return aiming && block.IsPipe
                ? PipeShapes.EndAt(hit.Voxel - hit.Block * CarvedBlock.Size, worldView.World.GetPipeEnds(hit.Block), block.IsSorter) : -1;
        }

        void ShowHint()
        {
            if (villager != null)
            {
                Hint = $"Right click to trade with the {villager.Job.ToString().ToLowerInvariant()}";
                return;
            }
            Hint = Chiselling || PlacingBits ? DescribeMode() : "";
            if (Hint != "" || !aiming) return;
            int end = AimedPipeEnd();
            if (end >= 0)
                Hint = worldView.World.PullsFrom(hit.Block, end) ? "Takes items out   Right click to put them in instead"
                    : "Puts items in   Right click to take them out instead";
            else if (Blocks.Get(hit.Id).IsSorter) Hint = DescribeFilter(worldView.World.GetPipe(hit.Block).Filter);
            else if (Blocks.Get(hit.Id).Mineable && !Blocks.Get(hit.Id).IsPlant && !Blocks.Get(hit.Id).DropsFor(Held))
                Hint = $"Drops nothing without {DescribeTool(Blocks.Get(hit.Id))}";
        }

        string DescribeMode()
        {
            if (dragButton != null)
                return Chiselling ? "Let go to cut   Right click to cancel" : "Let go to place   Left click to cancel";
            string use = Replacing ? Chiselling ? "hold bits to swap them in" : "click swaps a material for these bits"
                : Chiselling ? Mode.IsDrawn ? "hold left and drag to cut" : "left click cuts"
                : Mode.IsDrawn ? "hold right and drag to place" : "right click places";
            return $"{Mode.Name}: {use}   R to change";
        }

        /// <summary>The least that gets something out of a block, in words.</summary>
        static string DescribeTool(BlockType block)
        {
            if (block.MinTier > 1)
                for (ushort id = 0; id < Blocks.Count; id++)
                    if (Blocks.Get(id).Tool == block.MinedWith && Blocks.Get(id).Tier == block.MinTier)
                        return $"a {Blocks.Get(id).Name.ToLowerInvariant()} or better";
            return $"a {block.MinedWith.ToString().ToLowerInvariant()}";
        }

        static string DescribeFilter(List<ushort> filter)
        {
            if (filter.Count == 0) return "Lets everything through   Right click to choose";
            const int most = 3;
            string names = Blocks.Get(filter[0]).Name;
            for (int i = 1; i < Mathf.Min(filter.Count, most); i++) names += $", {Blocks.Get(filter[i]).Name}";
            if (filter.Count > most) names += $" and {filter.Count - most} more";
            return $"Lets through {names}   Right click to change";
        }

        void Place()
        {
            ItemStack held = Inventory[SelectedSlot];
            // A block takes the place of a plant.
            Vector3Int spot = Blocks.Get(hit.Id).IsPlant ? hit.Block : hit.Block + hit.Normal;
            if (held.Count == 0 || Blocks.Get(held.Id).IsItem || !Blocks.Get(worldView.World.GetBlock(spot)).IsOpen) return;
            BlockType block = Blocks.Get(held.Id);
            if (block.Solid && VoxelPhysics.Overlaps(player.Body, spot, 1f)) return;
            if (block.IsTorch)
            {
                Refusal = worldView.World.IsLiquid(spot) ? "A torch won't burn in there"
                    : worldView.World.TorchHolder(spot) < 0 ? "A torch needs a floor or a wall" : "";
                if (Refusal != "") return;
            }
            bool inWater = worldView.World.IsWater(spot);
            if (!worldView.World.SetBlock(spot, held.Id, placingLooks[held.Id])) return;
            if (inWater) Sounds.PlayAt("water_splash", spot + Vector3.one * 0.5f, 0.5f, 1.2f);
            Sounds.PlayAt($"{Blocks.Get(held.Id).Sound}_place", spot + Vector3.one * 0.5f);
            Inventory.TakeVoxels(SelectedSlot, CarvedBlock.Volume);
            Swung?.Invoke();
        }

        /// <summary>Works out which bits a click would cut or fill.</summary>
        void FindBits()
        {
            bool drawing = dragButton != null;
            if (!drawing && (!aiming || hit.Normal == Vector3Int.zero || !(Chiselling || PlacingBits)))
            {
                selectionChanged |= selection.Count > 0;
                selection.Clear();
                selected = default;
                return;
            }
            // A chisel starts at the bit that was hit, and so does swapping. Filling starts in front of it.
            bool inside = Chiselling || Replacing;
            Vector3Int aimed = aiming ? inside ? hit.Voxel : hit.Voxel + hit.Normal
                // Drags can go up into the open air, as far away as they began.
                : Vector3Int.FloorToInt((head.position + head.forward * dragDistance) * CarvedBlock.Size);
            var wanted = (Mode, drawing ? dragStart : aimed, drawing ? dragInward : inside ? -hit.Normal : hit.Normal, aimed);
            if (wanted == selected && !worldChanged) return;
            selected = wanted;
            worldChanged = false;
            selectionChanged = true;
            selected.Mode.Select(worldView.World, selected.Target, selected.Inward, selected.End, selection);
        }

        void StartDrawing(ButtonControl button)
        {
            if (!button.wasPressedThisFrame || selected.Mode == null) return;
            dragButton = button;
            dragStart = selected.Target;
            dragInward = selected.Inward;
            dragDistance = hit.Distance;
        }

        /// <summary>Waits for the button to be let go. The other one cancels.</summary>
        void Draw(Mouse mouse)
        {
            bool cutting = dragButton == mouse.leftButton;
            if ((cutting ? mouse.rightButton : mouse.leftButton).wasPressedThisFrame || cutting != Chiselling)
            {
                dragButton = null;
                rightButtonSpent = true;
                return;
            }
            if (dragButton.isPressed) return;
            dragButton = null;
            if (cutting) Cut();
            else PlaceBits();
            if (Refusal != "") refusedUntil = Time.time + 1.5f;
        }

        void Cut()
        {
            counts.Clear();
            int blocks = worldView.World.RemoveVoxels(selection, counts);
            if (blocks == 0) return;
            PlayCut();
            GiveBits();
            Wear(blocks);
            Swung?.Invoke();
        }

        void PlaceBits()
        {
            Refusal = InTheWay() ? "You're in the way" : "";
            if (Refusal != "") return;
            ItemStack held = Inventory[SelectedSlot];
            int used = worldView.World.AddVoxels(selection, Held.Material, GetPlacingLook(held.Id), held.Voxels);
            if (used == 0) return;
            Sounds.PlayAt($"{Blocks.Get(Held.Material).Sound}_place", (Vector3)selection[0] / CarvedBlock.Size, 0.6f);
            Inventory.TakeVoxels(SelectedSlot, used);
            Swung?.Invoke();
        }

        /// <summary>Swaps the bits of one kind in a block for the ones in hand, as far as those go.</summary>
        void Replace()
        {
            ItemStack held = Inventory[SelectedSlot];
            ushort id = Held.Material;
            byte look = GetPlacingLook(held.Id);
            Refusal = WhyNotCut();
            if (Refusal != "" || hit.Id == id && hit.Look == look) return;
            if (selection.Count > held.Voxels) selection.RemoveRange(held.Voxels, selection.Count - held.Voxels);

            counts.Clear();
            worldView.World.RemoveVoxels(selection, counts);
            PlayCut();
            Inventory.TakeVoxels(SelectedSlot, worldView.World.AddVoxels(selection, id, look, held.Voxels));
            GiveBits();
            Swung?.Invoke();
        }

        /// <summary>The chisel's own sound, with every material it went through.</summary>
        void PlayCut()
        {
            if (selection.Count == 0) return;
            Vector3 spot = (Vector3)selection[0] / CarvedBlock.Size;
            Sounds.PlayAt("chisel", spot);
            foreach (ushort id in counts.Keys) Sounds.PlayAt($"{Blocks.Get(id).Sound}_hit", spot, 0.8f);
        }

        void GiveBits()
        {
            foreach (KeyValuePair<ushort, int> count in counts) Give(new ItemStack { Id = Blocks.Get(count.Key).Bits, Voxels = count.Value });
        }

        /// <summary>True if any bit that would be placed touches the player.</summary>
        bool InTheWay()
        {
            foreach (Vector3Int voxel in selection)
                if (VoxelPhysics.Overlaps(player.Body, (Vector3)voxel / CarvedBlock.Size, 1f / CarvedBlock.Size)
                    && worldView.World.GetVoxel(voxel) == Blocks.Air) return true;
            return false;
        }

        /// <summary>Why the thing under the crosshair can't be chiselled, or nothing if it can.</summary>
        string WhyNotCut() => Blocks.Get(hit.Id).Bits == Blocks.Air ? $"{Blocks.Get(hit.Id).Name} can't be chiselled" : "";

        /// <summary>Draws around the bits that a click works on, or else around the whole block.</summary>
        void ShowOutline()
        {
            (bool, Vector3Int) block = (aiming && selection.Count == 0, hit.Block);
            if (!selectionChanged && block == outlined) return;
            selectionChanged = false;
            outlined = block;
            outline.Begin(head.position);
            VoxelOutline.Add(outline.Data, selection, outline.Origin, 0.006f);
            if (outlined.Shown) VoxelOutline.AddBox(outline.Data, hit.Block - outline.Origin, Vector3.one, 0.02f);
            outline.End();
        }
    }
}
