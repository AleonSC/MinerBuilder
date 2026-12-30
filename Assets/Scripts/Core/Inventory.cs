using System;

namespace MinerBuilder
{
    /// <summary>A pile of one item. Items are block ids for now.</summary>
    public struct ItemStack
    {
        public ushort Id;
        public int Count;

        public bool IsEmpty => Count <= 0;
    }

    /// <summary>A row of item slots. The player has one; chests and machines can use it later.</summary>
    public sealed class Inventory
    {
        public const int MaxStack = 999;

        readonly ItemStack[] slots;

        public event Action Changed;

        public Inventory(int size)
        {
            slots = new ItemStack[size];
        }

        public int Size => slots.Length;
        public ItemStack this[int slot] => slots[slot];

        /// <summary>Replaces what is in a slot.</summary>
        public void Set(int slot, ItemStack stack)
        {
            slots[slot] = stack.IsEmpty ? default : stack;
            Changed?.Invoke();
        }

        public bool HasRoomFor(ushort id)
        {
            foreach (ItemStack slot in slots)
                if (slot.IsEmpty || (slot.Id == id && slot.Count < MaxStack)) return true;
            return false;
        }

        /// <summary>Adds to matching piles first, then empty slots. Returns how many didn't fit.</summary>
        public int Add(ushort id, int count)
        {
            int left = Fill(id, count, intoEmpty: false);
            left = Fill(id, left, intoEmpty: true);
            if (left != count) Changed?.Invoke();
            return left;
        }

        /// <summary>Takes one item from a slot. Returns false if the slot is empty.</summary>
        public bool TakeOne(int slot)
        {
            if (slots[slot].IsEmpty) return false;
            slots[slot].Count--;
            if (slots[slot].IsEmpty) slots[slot] = default;
            Changed?.Invoke();
            return true;
        }

        int Fill(ushort id, int count, bool intoEmpty)
        {
            for (int i = 0; i < slots.Length && count > 0; i++)
            {
                if (slots[i].IsEmpty != intoEmpty) continue;
                if (!intoEmpty && slots[i].Id != id) continue;
                int moved = Math.Min(count, MaxStack - slots[i].Count);
                slots[i].Id = id;
                slots[i].Count += moved;
                count -= moved;
            }
            return count;
        }
    }
}
