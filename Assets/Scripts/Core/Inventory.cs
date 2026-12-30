using System;
using System.Collections.Generic;

namespace MinerBuilder
{
    /// <summary>
    /// A pile of one item. Items are block ids for now. The amount is kept in voxels, so a pile can
    /// hold part of a block and loose voxels add up to whole blocks again.
    /// </summary>
    public struct ItemStack
    {
        public ushort Id;
        public int Voxels;

        public ItemStack(ushort id, int blocks)
        {
            Id = id;
            Voxels = blocks * CarvedBlock.Volume;
        }

        /// <summary>Whole blocks in the pile.</summary>
        public int Count => Voxels / CarvedBlock.Volume;
        /// <summary>Voxels left over after the whole blocks.</summary>
        public int Loose => Voxels % CarvedBlock.Volume;
        public bool IsEmpty => Voxels <= 0;
    }

    /// <summary>A row of item slots. The player has one; chests and machines can use it later.</summary>
    public sealed class Inventory
    {
        /// <summary>Most whole blocks in one pile.</summary>
        public const int MaxStack = 999;
        const int MaxVoxels = MaxStack * CarvedBlock.Volume;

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

        /// <summary>True if all of these fit together. Amounts are in voxels.</summary>
        public bool HasRoomFor(IReadOnlyDictionary<ushort, int> items)
        {
            var trial = (ItemStack[])slots.Clone();
            foreach (KeyValuePair<ushort, int> item in items)
                if (Fill(trial, item.Key, item.Value) > 0) return false;
            return true;
        }

        /// <summary>Adds to matching piles first, then empty slots. Returns how many voxels didn't fit.</summary>
        public int AddVoxels(ushort id, int voxels)
        {
            int left = Fill(slots, id, voxels);
            if (left != voxels) Changed?.Invoke();
            return left;
        }

        /// <summary>Takes voxels from a slot, or nothing at all if it holds fewer.</summary>
        public bool TakeVoxels(int slot, int voxels)
        {
            if (slots[slot].Voxels < voxels) return false;
            slots[slot].Voxels -= voxels;
            if (slots[slot].IsEmpty) slots[slot] = default;
            Changed?.Invoke();
            return true;
        }

        static int Fill(ItemStack[] slots, ushort id, int voxels)
        {
            voxels = Fill(slots, id, voxels, intoEmpty: false);
            return Fill(slots, id, voxels, intoEmpty: true);
        }

        static int Fill(ItemStack[] slots, ushort id, int voxels, bool intoEmpty)
        {
            for (int i = 0; i < slots.Length && voxels > 0; i++)
            {
                if (slots[i].IsEmpty != intoEmpty) continue;
                if (!intoEmpty && slots[i].Id != id) continue;
                int moved = Math.Min(voxels, MaxVoxels - slots[i].Voxels);
                slots[i].Id = id;
                slots[i].Voxels += moved;
                voxels -= moved;
            }
            return voxels;
        }
    }
}
