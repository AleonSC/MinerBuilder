using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace MinerBuilder
{
    /// <summary>Mines and places blocks, or chisels voxels, where the player is looking.</summary>
    public sealed class BlockInteractor : MonoBehaviour
    {
        public const int HotbarSize = 9;
        /// <summary>All slots the player has. The hotbar comes first.</summary>
        public const int InventorySize = HotbarSize * 4;
        const float RepeatInterval = 0.2f;
        static readonly int[] ChiselSizes = { 1, 2, 4, 8 };

        [SerializeField] WorldView worldView;
        [SerializeField] PlayerController player;
        [SerializeField] Transform head;
        [SerializeField] Material outlineMaterial;
        [SerializeField] float reach = 5f;

        readonly byte[] placingLooks = new byte[Blocks.Count];
        readonly Transform[] outlineBars = new Transform[12];
        readonly Dictionary<ushort, int> counts = new Dictionary<ushort, int>();
        readonly List<ItemStack> contents = new List<ItemStack>();
        readonly System.Random random = new System.Random();
        Transform outline;
        float outlineSize;
        int chiselIndex = 2;
        VoxelHit hit;
        bool aiming;
        bool rightButtonSpent;
        Vector3Int target;
        float nextUseTime;

        /// <summary>Raised when the look for placed blocks changes.</summary>
        public event System.Action PlacingLookChanged;
        /// <summary>Raised with its position when the player opens a chest, machine, sorting pipe or crafting table.</summary>
        public event System.Action<Vector3Int> BlockOpened;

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
        /// <summary>True while the mouse cuts and adds voxels instead of whole blocks.</summary>
        public bool Chiselling { get; private set; }
        /// <summary>Width in voxels of the cube the chisel cuts.</summary>
        public int ChiselSize => ChiselSizes[chiselIndex];

        void Start()
        {
            outline = CreateOutline();

            WorldState state = worldView.State;
            for (int i = 0; i < Mathf.Min(InventorySize, state.Items.Length); i++) Inventory.Set(i, state.Items[i]);
            // The game was closed with these still on the item screen.
            for (int i = InventorySize; i < state.Items.Length; i++) Give(state.Items[i]);
            SelectedSlot = Mathf.Clamp(state.SelectedSlot, 0, HotbarSize - 1);
            state.PlacingLooks.CopyTo(placingLooks, 0);
            PlacingLookChanged?.Invoke();
        }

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
            aiming = active && VoxelPhysics.Raycast(worldView.World, head.position, head.forward, reach, out hit);

            if (active)
            {
                SelectSlot(mouse, keyboard);
                if (keyboard.qKey.wasPressedThisFrame) ThrowOne();
                if (keyboard.cKey.wasPressedThisFrame) Chiselling = !Chiselling;
                if (Chiselling && keyboard.rKey.wasPressedThisFrame) chiselIndex = (chiselIndex + 1) % ChiselSizes.Length;
            }

            outline.gameObject.SetActive(aiming);
            if (aiming) ShowOutline();
            ShowHint();

            if (!aiming || !(mouse.leftButton.isPressed || mouse.rightButton.isPressed)) Refusal = "";
            Mine(aiming && !Chiselling && mouse.leftButton.isPressed);
            if (!aiming) return;
            if (!Chiselling)
            {
                // Shift builds against a chest or a pipe's end instead of using it.
                if (!mouse.rightButton.isPressed) rightButtonSpent = false;
                if (mouse.rightButton.wasPressedThisFrame && !keyboard.leftShiftKey.isPressed) rightButtonSpent = UseBlock();
                if (!rightButtonSpent && Used(mouse.rightButton)) Place();
                return;
            }
            if (Used(mouse.leftButton)) Cut();
            else if (Used(mouse.rightButton)) AddVoxels();
        }

        /// <summary>What is under the crosshair, if anything is in reach.</summary>
        public bool TryGetTarget(out VoxelHit target)
        {
            target = hit;
            return aiming;
        }

        /// <summary>The look given to blocks of this kind when they are placed.</summary>
        public byte GetPlacingLook(ushort block) => placingLooks[block];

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
        bool Used(ButtonControl button)
        {
            if (!button.wasPressedThisFrame && (!button.isPressed || Time.time < nextUseTime)) return false;
            nextUseTime = Time.time + RepeatInterval;
            return true;
        }

        void Mine(bool mining)
        {
            IsMining = mining;
            if (!mining || hit.Block != target) MiningProgress = 0f;
            target = hit.Block;
            if (!mining) return;

            CountVoxels(hit.Block * CarvedBlock.Size, CarvedBlock.Size);
            foreach (ushort id in counts.Keys)
                if (!Blocks.Get(id).Mineable) return;

            BlockType tool = Blocks.Get(Inventory[SelectedSlot].Id);
            MiningProgress += Time.deltaTime / Blocks.Get(hit.Id).SecondsToMine(tool);
            if (MiningProgress >= 1f) Break(tool);
        }

        void Break(BlockType tool)
        {
            VoxelHit broken = hit;
            MiningProgress = 0f;
            contents.Clear();
            foreach (KeyValuePair<ushort, int> count in counts)
            {
                BlockType block = Blocks.Get(count.Key);
                if (block.DropsFor(tool)) contents.Add(new ItemStack { Id = block.Drop, Voxels = count.Value });
            }
            worldView.World.AddContents(broken.Block, contents);
            worldView.World.SetBlock(broken.Block, Blocks.Air);

            foreach (ItemStack stack in contents)
            {
                var side = new Vector3((float)random.NextDouble() - 0.5f, 0f, (float)random.NextDouble() - 0.5f);
                worldView.World.Drops.Add(stack, broken.Block + new Vector3(0.5f, 0.3f, 0.5f) + side * 0.5f, side * 2f + Vector3.up * 2f);
            }
            Inventory.Wear(SelectedSlot);
            BlockBroken?.Invoke(broken);
        }

        /// <summary>Throws a pile where the player is looking.</summary>
        public void Throw(ItemStack stack)
        {
            if (stack.IsEmpty) return;
            // Long enough to land before it can be picked up again.
            worldView.World.Drops.Add(stack, head.position + Vector3.down * 0.4f, head.forward * 5f + Vector3.up * 1.5f, wait: 1.2f);
            Swung?.Invoke();
        }

        void ThrowOne()
        {
            ItemStack held = Inventory[SelectedSlot];
            held.Voxels = Mathf.Min(held.Voxels, CarvedBlock.Volume);
            if (Inventory.TakeVoxels(SelectedSlot, held.Voxels)) Throw(held);
        }

        /// <summary>Puts a pile into the inventory. What doesn't fit lands at the player's feet.</summary>
        void Give(ItemStack stack)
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
            Hint = "";
            if (Chiselling || !aiming) return;
            int end = AimedPipeEnd();
            if (end >= 0)
                Hint = worldView.World.PullsFrom(hit.Block, end) ? "Takes items out   Right click to put them in instead"
                    : "Puts items in   Right click to take them out instead";
            else if (Blocks.Get(hit.Id).IsSorter) Hint = DescribeFilter(worldView.World.GetPipe(hit.Block).Filter);
            else if (Blocks.Get(hit.Id).Mineable && !Blocks.Get(hit.Id).DropsFor(Blocks.Get(Inventory[SelectedSlot].Id)))
                Hint = $"Drops nothing without {DescribeTool(Blocks.Get(hit.Id))}";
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
            Vector3Int spot = hit.Block + hit.Normal;
            if (held.Count == 0 || Blocks.Get(held.Id).IsItem || worldView.World.GetBlock(spot) != Blocks.Air) return;
            if (VoxelPhysics.Overlaps(player.Body, spot, 1f)) return;
            if (!worldView.World.SetBlock(spot, held.Id, placingLooks[held.Id])) return;
            Inventory.TakeVoxels(SelectedSlot, CarvedBlock.Volume);
            Swung?.Invoke();
        }

        void Cut()
        {
            Vector3Int corner = ChiselCorner(hit.Voxel);
            CountVoxels(corner, ChiselSize);
            Refusal = WhyNotCut(VoxelWorld.BlockOfVoxel(corner));
            if (Refusal != "") return;
            worldView.World.RemoveVoxels(corner, ChiselSize);
            foreach (KeyValuePair<ushort, int> count in counts) Give(new ItemStack { Id = Blocks.Get(count.Key).Drop, Voxels = count.Value });
            Swung?.Invoke();
        }

        void AddVoxels()
        {
            ItemStack held = Inventory[SelectedSlot];
            Vector3Int corner = ChiselCorner(hit.Voxel + hit.Normal);
            if (!Blocks.Get(held.Id).CanChisel)
            {
                Refusal = CantChisel(held.Id);
                return;
            }
            if (held.IsEmpty || VoxelPhysics.Overlaps(player.Body, ToWorld(corner), ToWorld(ChiselSize))) return;
            int used = worldView.World.AddVoxels(corner, ChiselSize, held.Id, placingLooks[held.Id], held.Voxels);
            if (used == 0) return;
            Inventory.TakeVoxels(SelectedSlot, used);
            Swung?.Invoke();
        }

        void CountVoxels(Vector3Int corner, int size)
        {
            counts.Clear();
            worldView.World.CountVoxels(corner, size, counts);
        }

        /// <summary>Why the counted voxels can't be cut out, or nothing if they can.</summary>
        string WhyNotCut(Vector3Int position)
        {
            ushort whole = worldView.World.GetBlock(position);
            // Bedrock has no voxels to cut either.
            if (whole != Blocks.Carved && !Blocks.Get(whole).CanChisel) return CantChisel(whole);
            foreach (ushort id in counts.Keys)
            {
                BlockType block = Blocks.Get(id);
                if (!block.Mineable) return CantChisel(id);
                if (!HasToolFor(block)) return $"You need {DescribeTool(block)} to chisel {block.Name}";
            }
            return "";
        }

        /// <summary>True if any slot has something that can mine this. Chiselling doesn't wear it.</summary>
        bool HasToolFor(BlockType block)
        {
            for (int i = 0; i < Inventory.Size; i++)
                if (block.DropsFor(Blocks.Get(Inventory[i].Id))) return true;
            return false;
        }

        static string CantChisel(ushort id) => $"{Blocks.Get(id).Name} can't be chiselled";

        /// <summary>Lines the chisel up with a grid of its own size, so cuts are even and stay in one block.</summary>
        Vector3Int ChiselCorner(Vector3Int voxel)
        {
            int mask = ~(ChiselSize - 1);
            return new Vector3Int(voxel.x & mask, voxel.y & mask, voxel.z & mask);
        }

        static Vector3 ToWorld(Vector3Int voxel) => (Vector3)voxel / CarvedBlock.Size;
        static float ToWorld(int voxels) => voxels / (float)CarvedBlock.Size;

        void ShowOutline()
        {
            float size = Chiselling ? ToWorld(ChiselSize) : 1f;
            outline.position = Chiselling ? ToWorld(ChiselCorner(hit.Voxel)) : hit.Block;
            if (size == outlineSize) return;
            outlineSize = size;

            float thickness = Chiselling ? 0.006f : 0.02f;
            for (int i = 0; i < outlineBars.Length; i++)
            {
                int axis = i / 4, corner = i % 4;
                Vector3 center = default, scale = Vector3.one * thickness;
                center[axis] = size / 2f;
                center[(axis + 1) % 3] = (corner & 1) * size;
                center[(axis + 2) % 3] = (corner >> 1) * size;
                scale[axis] = size + thickness;
                outlineBars[i].localPosition = center;
                outlineBars[i].localScale = scale;
            }
        }

        /// <summary>Twelve thin bars, laid along the edges of a cube by <see cref="ShowOutline"/>.</summary>
        Transform CreateOutline()
        {
            Transform root = new GameObject("Block Outline").transform;
            for (int i = 0; i < outlineBars.Length; i++)
            {
                GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(bar.GetComponent<BoxCollider>());
                bar.transform.SetParent(root, false);
                var barRenderer = bar.GetComponent<MeshRenderer>();
                barRenderer.sharedMaterial = outlineMaterial;
                barRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                outlineBars[i] = bar.transform;
            }
            return root;
        }
    }
}
