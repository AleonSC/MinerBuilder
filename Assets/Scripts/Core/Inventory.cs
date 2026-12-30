using System;
using System.Collections.Generic;
using System.IO;

namespace MinerBuilder
{
    /// <summary>
    /// A pile of one kind of block or item. The amount is kept in voxels, so a pile can hold part of a
    /// block and loose voxels add up to whole blocks again. A tool loses voxels as it wears out.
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
        /// <summary>How many more blocks a tool can mine.</summary>
        public int UsesLeft => (Voxels * Blocks.Get(Id).Uses + CarvedBlock.Volume - 1) / CarvedBlock.Volume;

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
        /// <summary>Most whole blocks in one pile. See also <see cref="BlockType.MaxStack"/>.</summary>
        public const int MaxStack = 999;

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
                if (Fill(trial, item.Key, item.Value, 0, Size) > 0) return false;
            return true;
        }

        /// <summary>How many voxels of this kind still fit.</summary>
        public int RoomFor(ushort id)
        {
            long room = 0;
            for (int i = 0; i < slots.Length; i++)
                if (Accepts(i, id)) room += RoomIn(slots[i], id);
            return (int)Math.Min(room, int.MaxValue);
        }

        /// <summary>Whole blocks of this kind in all slots together.</summary>
        public int CountOf(ushort id)
        {
            int count = 0;
            foreach (ItemStack stack in slots)
                if (!stack.IsEmpty && stack.Id == id) count += stack.Count;
            return count;
        }

        /// <summary>Adds to matching piles first, then empty slots. Returns how many voxels didn't fit.</summary>
        public int AddVoxels(ushort id, int voxels) => AddVoxels(id, voxels, 0, Size);

        /// <summary>Adds only to the slots from <paramref name="first"/> up to but not including <paramref name="end"/>.</summary>
        public int AddVoxels(ushort id, int voxels, int first, int end)
        {
            int left = Fill(slots, id, voxels, first, end);
            if (left != voxels) Changed?.Invoke();
            return left;
        }

        /// <summary>Moves a pile to wherever it fits in another inventory.</summary>
        public void MoveTo(int slot, Inventory other)
        {
            if (other != this) MoveTo(slot, other, 0, other.Size);
        }

        /// <summary>Moves a pile to wherever it fits between two slots, here or elsewhere.</summary>
        public void MoveTo(int slot, Inventory other, int first, int end)
        {
            ItemStack stack = slots[slot];
            if (stack.IsEmpty || (other == this && slot >= first && slot < end)) return;
            int moved = stack.Voxels - other.AddVoxels(stack.Id, stack.Voxels, first, end);
            if (moved > 0) TakeVoxels(slot, moved);
        }

        /// <summary>Moves up to this many voxels onto one slot, if it is empty or holds the same kind. Returns how many.</summary>
        public int MovePart(int slot, Inventory other, int otherSlot, int voxels)
        {
            ItemStack from = slots[slot], to = other.slots[otherSlot];
            if (from.IsEmpty || (other == this && slot == otherSlot) || !other.Accepts(otherSlot, from.Id)) return 0;
            int moved = Math.Min(Math.Min(voxels, from.Voxels), RoomIn(to, from.Id));
            if (moved <= 0) return 0;
            other.slots[otherSlot] = new ItemStack { Id = from.Id, Voxels = to.Voxels + moved };
            TakeVoxels(slot, moved);
            if (other != this) other.Changed?.Invoke();
            return moved;
        }

        /// <summary>Joins a pile with another one of its kind. Different kinds, tools, or an empty slot swap places.
        /// Does nothing if either slot doesn't accept what it would get.</summary>
        public void DropOnto(int slot, Inventory other, int otherSlot)
        {
            if (slots[slot].IsEmpty || (other == this && slot == otherSlot)) return;
            ItemStack from = slots[slot], to = other.slots[otherSlot];
            if (!other.Accepts(otherSlot, from.Id)) return;
            if (!to.IsEmpty && to.Id == from.Id && Blocks.Get(to.Id).MaxStack > 1)
            {
                MovePart(slot, other, otherSlot, from.Voxels);
                return;
            }

            if (!to.IsEmpty && !Accepts(slot, to.Id)) return;
            slots[slot] = to;
            other.slots[otherSlot] = from;
            Changed?.Invoke();
            if (other != this) other.Changed?.Invoke();
        }

        /// <summary>Wears a tool down by one use. It is gone after the last one.</summary>
        public void Wear(int slot)
        {
            int uses = Blocks.Get(slots[slot].Id).Uses;
            if (uses > 0) TakeVoxels(slot, Math.Min(CarvedBlock.Volume / uses, slots[slot].Voxels));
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

        static int RoomIn(ItemStack stack, ushort id)
        {
            int most = Blocks.Get(id).MaxStack;
            if (stack.IsEmpty) return most * CarvedBlock.Volume;
            return stack.Id == id && most > 1 ? most * CarvedBlock.Volume - stack.Voxels : 0;
        }

        int Fill(ItemStack[] into, ushort id, int voxels, int first, int end)
        {
            voxels = Fill(into, id, voxels, first, end, intoEmpty: false);
            return Fill(into, id, voxels, first, end, intoEmpty: true);
        }

        int Fill(ItemStack[] into, ushort id, int voxels, int first, int end, bool intoEmpty)
        {
            for (int i = first; i < end && voxels > 0; i++)
            {
                if (into[i].IsEmpty != intoEmpty || !Accepts(i, id)) continue;
                int moved = Math.Min(voxels, RoomIn(into[i], id));
                if (moved == 0) continue;
                into[i] = new ItemStack { Id = id, Voxels = into[i].Voxels + moved };
                voxels -= moved;
            }
            return voxels;
        }
    }
}
