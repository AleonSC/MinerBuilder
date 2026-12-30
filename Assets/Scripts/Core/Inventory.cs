using System;
using System.Collections.Generic;
using System.IO;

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

        public void Write(BinaryWriter writer)
        {
            writer.Write(IsEmpty ? "" : Blocks.Get(Id).Name);
            writer.Write(Voxels);
        }

        /// <summary>Items whose kind no longer exists come back empty.</summary>
        public static ItemStack Read(BinaryReader reader)
        {
            string name = reader.ReadString();
            int voxels = reader.ReadInt32();
            return Blocks.TryFind(name, out ushort id) && id != Blocks.Air ? new ItemStack { Id = id, Voxels = voxels } : default;
        }
    }

    /// <summary>A row of item slots. The player, every chest and every machine have one.</summary>
    public sealed class Inventory
    {
        /// <summary>Most whole blocks in one pile.</summary>
        public const int MaxStack = 999;
        const int MaxVoxels = MaxStack * CarvedBlock.Volume;

        readonly ItemStack[] slots;
        readonly Func<int, ushort, bool> accepts;

        public event Action Changed;

        /// <param name="accepts">Decides which items may be put into a slot. Leave out to allow anything anywhere.</param>
        public Inventory(int size, Func<int, ushort, bool> accepts = null)
        {
            slots = new ItemStack[size];
            this.accepts = accepts;
        }

        public int Size => slots.Length;
        public ItemStack this[int slot] => slots[slot];

        /// <summary>True if this kind of item may be put into the slot, full or not.</summary>
        public bool Accepts(int slot, ushort id) => accepts == null || accepts(slot, id);

        /// <summary>Replaces what is in a slot, whatever it accepts.</summary>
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

        /// <summary>Moves up to this many voxels from a slot to wherever they fit in another inventory.</summary>
        public void MoveTo(int slot, Inventory other, int most)
        {
            ItemStack stack = slots[slot];
            int amount = Math.Min(stack.Voxels, most);
            if (stack.IsEmpty || other == this) return;
            int moved = amount - other.AddVoxels(stack.Id, amount);
            if (moved > 0) TakeVoxels(slot, moved);
        }

        /// <summary>Joins a pile with another one of its kind. Different kinds, or an empty slot, swap places.
        /// Does nothing if either slot doesn't accept what it would get.</summary>
        public void DropOnto(int slot, Inventory other, int otherSlot)
        {
            if (slots[slot].IsEmpty || (other == this && slot == otherSlot)) return;
            ItemStack from = slots[slot], to = other.slots[otherSlot];
            if (!other.Accepts(otherSlot, from.Id)) return;
            if (!to.IsEmpty && to.Id == from.Id)
            {
                int moved = Math.Min(from.Voxels, MaxVoxels - to.Voxels);
                from.Voxels -= moved;
                to.Voxels += moved;
            }
            else
            {
                if (!to.IsEmpty && !Accepts(slot, to.Id)) return;
                (from, to) = (to, from);
            }

            slots[slot] = from.IsEmpty ? default : from;
            other.slots[otherSlot] = to;
            Changed?.Invoke();
            if (other != this) other.Changed?.Invoke();
        }

        /// <summary>True if everything in <paramref name="take"/> is here and the result would fit.</summary>
        public bool CanExchange(IReadOnlyDictionary<ushort, int> take, ItemStack give) => TryExchange(take, give) != null;

        /// <summary>Swaps some items for others. Does all of it or nothing.</summary>
        public bool Exchange(IReadOnlyDictionary<ushort, int> take, ItemStack give)
        {
            ItemStack[] result = TryExchange(take, give);
            if (result == null) return false;
            result.CopyTo(slots, 0);
            Changed?.Invoke();
            return true;
        }

        ItemStack[] TryExchange(IReadOnlyDictionary<ushort, int> take, ItemStack give)
        {
            var trial = (ItemStack[])slots.Clone();
            foreach (KeyValuePair<ushort, int> item in take)
            {
                int left = item.Value;
                for (int i = 0; i < trial.Length && left > 0; i++)
                {
                    if (trial[i].IsEmpty || trial[i].Id != item.Key) continue;
                    int taken = Math.Min(left, trial[i].Voxels);
                    trial[i].Voxels -= taken;
                    left -= taken;
                    if (trial[i].IsEmpty) trial[i] = default;
                }
                if (left > 0) return null;
            }
            return Fill(trial, give.Id, give.Voxels) == 0 ? trial : null;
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

        int Fill(ItemStack[] into, ushort id, int voxels)
        {
            voxels = Fill(into, id, voxels, intoEmpty: false);
            return Fill(into, id, voxels, intoEmpty: true);
        }

        int Fill(ItemStack[] into, ushort id, int voxels, bool intoEmpty)
        {
            for (int i = 0; i < into.Length && voxels > 0; i++)
            {
                if (into[i].IsEmpty != intoEmpty || !Accepts(i, id)) continue;
                if (!intoEmpty && into[i].Id != id) continue;
                int moved = Math.Min(voxels, MaxVoxels - into[i].Voxels);
                into[i].Id = id;
                into[i].Voxels += moved;
                voxels -= moved;
            }
            return voxels;
        }
    }
}
