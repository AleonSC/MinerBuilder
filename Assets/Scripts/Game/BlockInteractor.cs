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
        readonly Dictionary<ushort, int> drops = new Dictionary<ushort, int>();
        Transform outline;
        float outlineSize;
        int chiselIndex = 2;
        VoxelHit hit;
        bool aiming;
        bool rightButtonSpent;
        Vector3Int target;
        float minedSeconds;
        float nextUseTime;

        /// <summary>Raised when the look for placed blocks changes.</summary>
        public event System.Action PlacingLookChanged;
        /// <summary>Raised with its position when the player opens a chest, machine or sorting pipe.</summary>
        public event System.Action<Vector3Int> BlockOpened;

        public Inventory Inventory { get; } = new Inventory(HotbarSize);
        public int SelectedSlot { get; private set; }
        /// <summary>How far the current block is mined, from 0 to 1.</summary>
        public float MiningProgress { get; private set; }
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
            for (int i = 0; i < Mathf.Min(HotbarSize, state.Items.Length); i++) Inventory.Set(i, state.Items[i]);
            SelectedSlot = Mathf.Clamp(state.SelectedSlot, 0, HotbarSize - 1);
            state.PlacingLooks.CopyTo(placingLooks, 0);
            PlacingLookChanged?.Invoke();
        }

        public void SaveTo(WorldState state)
        {
            state.Items = new ItemStack[HotbarSize];
            for (int i = 0; i < HotbarSize; i++) state.Items[i] = Inventory[i];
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
            if (!mining || hit.Block != target) minedSeconds = 0f;
            target = hit.Block;
            MiningProgress = 0f;
            if (!mining) return;

            BlockType block = Blocks.Get(hit.Id);
            Vector3Int corner = hit.Block * CarvedBlock.Size;
            if (!CanCollect(corner, CarvedBlock.Size)) return;

            minedSeconds += Time.deltaTime;
            if (minedSeconds < block.Hardness)
            {
                MiningProgress = minedSeconds / block.Hardness;
                return;
            }

            minedSeconds = 0f;
            worldView.World.SetBlock(hit.Block, Blocks.Air);
            Collect();
        }

        /// <summary>Opens a chest, machine or sorting pipe, or switches a pipe's end. Returns false for anything else.</summary>
        bool UseBlock()
        {
            int end = AimedPipeEnd();
            if (end >= 0)
            {
                worldView.World.TogglePull(hit.Block, end);
                return true;
            }
            BlockType block = Blocks.Get(hit.Id);
            if (block.Slots == 0 && !block.IsSorter) return false;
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
            if (held.Count == 0 || worldView.World.GetBlock(spot) != Blocks.Air) return;
            if (VoxelPhysics.Overlaps(player.Body, spot, 1f)) return;
            if (worldView.World.SetBlock(spot, held.Id, placingLooks[held.Id])) Inventory.TakeVoxels(SelectedSlot, CarvedBlock.Volume);
        }

        void Cut()
        {
            Vector3Int corner = ChiselCorner(hit.Voxel);
            if (!CanCollect(corner, ChiselSize)) return;
            worldView.World.RemoveVoxels(corner, ChiselSize);
            Collect();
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
            if (used > 0) Inventory.TakeVoxels(SelectedSlot, used);
        }

        /// <summary>Works out what a cube of voxels drops, and whether it can be mined and carried.</summary>
        bool CanCollect(Vector3Int corner, int size)
        {
            counts.Clear();
            drops.Clear();
            Refusal = "";
            worldView.World.CountVoxels(corner, size, counts);

            Vector3Int position = VoxelWorld.BlockOfVoxel(corner);
            ushort id = worldView.World.GetBlock(position);
            if (size < CarvedBlock.Size && !Blocks.Get(id).CanChisel)
            {
                Refusal = CantChisel(id);
                return false;
            }

            foreach (KeyValuePair<ushort, int> count in counts)
            {
                BlockType block = Blocks.Get(count.Key);
                if (!block.Mineable) return false;
                drops.TryGetValue(block.Drop, out int before);
                drops[block.Drop] = before + count.Value;
            }

            bool holdsItems = size == CarvedBlock.Size && worldView.World.AddContents(position, drops);
            if (Inventory.HasRoomFor(drops)) return true;
            Refusal = holdsItems ? "No room for what's inside" : "Inventory full";
            return false;
        }

        static string CantChisel(ushort id) => $"{Blocks.Get(id).Name} can't be chiselled";

        void Collect()
        {
            foreach (KeyValuePair<ushort, int> drop in drops) Inventory.AddVoxels(drop.Key, drop.Value);
        }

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
