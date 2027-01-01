using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MinerBuilder
{
    /// <summary>
    /// One inventory slot on screen: icon, count and a bar for wear. It only reports what the
    /// mouse does. Whoever listens decides what that means.
    /// </summary>
    public sealed class ItemSlot : MonoBehaviour, IPointerDownHandler, IPointerEnterHandler, IPointerExitHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
    {
        UnityEngine.UI.Image frame;
        BlockIcon icon;
        UnityEngine.UI.Text count;
        RectTransform wearBar;

        public event Action<ItemSlot, PointerEventData> Pressed, DragEnded, Dropped;
        public event Action<ItemSlot> Entered, Left;

        /// <summary>What the slot shows, for listeners. Null on a slot that only displays.</summary>
        public Inventory Inventory { get; private set; }
        public int Index { get; private set; }

        public Color FrameColor
        {
            set => frame.color = value;
        }

        /// <summary>Fades the icon, for things that can't be used right now.</summary>
        public bool Dim
        {
            set => icon.color = new Color(1f, 1f, 1f, value ? 0.3f : 1f);
        }

        public static ItemSlot Create(string label, Transform parent, Vector2 anchor, Vector2 position, float size, bool framed = true)
        {
            UnityEngine.UI.Image frame = Ui.AddImage(label, parent, anchor, position, Vector2.one * size, framed ? Ui.Panel : Color.clear);
            var slot = frame.gameObject.AddComponent<ItemSlot>();
            slot.frame = frame;

            RectTransform back = Ui.AddImage("Back", frame.transform, Ui.Center, Vector2.zero, Vector2.zero, framed ? Ui.Panel : Color.clear).rectTransform;
            Ui.Stretch(back, 4f);
            slot.icon = Ui.Add<BlockIcon>("Icon", frame.transform, Ui.Center, Vector2.zero, Vector2.one * (size * 0.75f));

            // How much is left of a tool.
            slot.wearBar = Ui.AddImage("Wear", back, Ui.Bottom, Vector2.zero, Vector2.zero, Ui.Accent).rectTransform;
            Ui.Stretch(slot.wearBar, 0f);
            slot.wearBar.anchorMax = Vector2.zero;
            slot.wearBar.offsetMax = new Vector2(0f, 5f);

            slot.count = Ui.AddShadowText("Count", frame.transform, Ui.Center, Vector2.zero, Vector2.zero, 22, TextAnchor.LowerRight);
            Ui.Stretch(slot.count.rectTransform, 6f);
            return slot;
        }

        /// <summary>Makes the slot react to the mouse on behalf of an inventory slot.</summary>
        public void Bind(Inventory inventory, int index)
        {
            Inventory = inventory;
            Index = index;
            frame.raycastTarget = true;
        }

        /// <summary>Shows only what kind of item it is, without an amount.</summary>
        public void ShowKind(ushort id, BlockAtlas atlas, BlockLook look)
        {
            Show(id == Blocks.Air ? default : new ItemStack(id, 1), atlas, look);
            count.text = "";
        }

        public void Show(ItemStack stack, BlockAtlas atlas, BlockLook look)
        {
            icon.enabled = !stack.IsEmpty;
            BlockType type = Blocks.Get(stack.Id);
            count.text = stack.Count == 0 || type.MaxStack == 1 ? ""
                : stack.Count >= 10000 ? $"{stack.Count / 1000}k" : stack.Count.ToString();
            wearBar.gameObject.SetActive(type.Uses > 0 && stack.Voxels < CarvedBlock.Volume);
            wearBar.anchorMax = new Vector2(stack.Voxels / (float)CarvedBlock.Volume, 0f);
            if (!stack.IsEmpty) icon.Show(atlas, stack.Id, look);
        }

        public void OnPointerDown(PointerEventData data) => Pressed?.Invoke(this, data);
        public void OnPointerEnter(PointerEventData data) => Entered?.Invoke(this);
        public void OnPointerExit(PointerEventData data) => Left?.Invoke(this);
        // Unity only reports drops for things that can be dragged.
        public void OnBeginDrag(PointerEventData data) { }
        public void OnDrag(PointerEventData data) { }
        public void OnEndDrag(PointerEventData data) => DragEnded?.Invoke(this, data);
        public void OnDrop(PointerEventData data) => Dropped?.Invoke(this, data);
    }
}
