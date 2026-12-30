using UnityEngine;
using UnityEngine.InputSystem;

namespace MinerBuilder
{
    /// <summary>Mines and places blocks where the player is looking, using the hotbar.</summary>
    public sealed class BlockInteractor : MonoBehaviour
    {
        public const int HotbarSize = 9;
        const float PlaceInterval = 0.2f;

        [SerializeField] WorldView worldView;
        [SerializeField] PlayerController player;
        [SerializeField] Transform head;
        [SerializeField] Material outlineMaterial;
        [SerializeField] float reach = 5f;

        readonly byte[] placingLooks = new byte[Blocks.Count];
        GameObject outline;
        VoxelHit hit;
        bool aiming;
        Vector3Int target;
        float minedSeconds;
        float nextPlaceTime;

        /// <summary>Raised when the look for placed blocks changes.</summary>
        public event System.Action PlacingLookChanged;

        public Inventory Inventory { get; } = new Inventory(HotbarSize);
        public int SelectedSlot { get; private set; }
        /// <summary>How far the current block is mined, from 0 to 1.</summary>
        public float MiningProgress { get; private set; }
        /// <summary>True while mining is refused because the drop has nowhere to go.</summary>
        public bool InventoryFull { get; private set; }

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
            hit = default;
            aiming = player.HasControl && mouse != null && keyboard != null
                && VoxelPhysics.Raycast(worldView.World, head.position, head.forward, reach, out hit);

            outline.SetActive(aiming);
            if (aiming) outline.transform.position = hit.Block;
            if (player.HasControl && mouse != null && keyboard != null) SelectSlot(mouse, keyboard);

            Mine(aiming && mouse.leftButton.isPressed);
            if (aiming) Place(mouse);
        }

        /// <summary>The block under the crosshair, if there is one in reach.</summary>
        public bool TryGetTarget(out Vector3Int block)
        {
            block = hit.Block;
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

        void Mine(bool mining)
        {
            if (!mining || hit.Block != target) minedSeconds = 0f;
            target = hit.Block;
            MiningProgress = 0f;
            InventoryFull = false;
            if (!mining) return;

            BlockType block = Blocks.Get(worldView.World.GetBlock(hit.Block));
            if (!block.Mineable) return;
            if (!Inventory.HasRoomFor(block.Drop))
            {
                InventoryFull = true;
                return;
            }

            minedSeconds += Time.deltaTime;
            if (minedSeconds < block.Hardness)
            {
                MiningProgress = minedSeconds / block.Hardness;
                return;
            }

            minedSeconds = 0f;
            worldView.World.SetBlock(hit.Block, Blocks.Air);
            Inventory.Add(block.Drop, 1);
        }

        void Place(Mouse mouse)
        {
            bool pressed = mouse.rightButton.wasPressedThisFrame;
            if (!pressed && (!mouse.rightButton.isPressed || Time.time < nextPlaceTime)) return;

            ItemStack held = Inventory[SelectedSlot];
            Vector3Int spot = hit.Block + hit.Normal;
            if (held.IsEmpty || worldView.World.GetBlock(spot) != Blocks.Air) return;
            if (VoxelPhysics.Overlaps(player.Body, spot)) return;
            if (!worldView.World.SetBlock(spot, held.Id, placingLooks[held.Id])) return;

            Inventory.TakeOne(SelectedSlot);
            nextPlaceTime = Time.time + PlaceInterval;
        }

        /// <summary>Twelve thin bars along the edges of a block.</summary>
        GameObject CreateOutline()
        {
            const float thickness = 0.02f;
            var root = new GameObject("Block Outline");
            for (int axis = 0; axis < 3; axis++)
            for (int corner = 0; corner < 4; corner++)
            {
                Vector3 center = default, size = Vector3.one * thickness;
                center[axis] = 0.5f;
                center[(axis + 1) % 3] = corner & 1;
                center[(axis + 2) % 3] = corner >> 1;
                size[axis] = 1f + thickness;

                GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(bar.GetComponent<BoxCollider>());
                bar.transform.SetParent(root.transform, false);
                bar.transform.localPosition = center;
                bar.transform.localScale = size;
                var barRenderer = bar.GetComponent<MeshRenderer>();
                barRenderer.sharedMaterial = outlineMaterial;
                barRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return root;
        }
    }
}
