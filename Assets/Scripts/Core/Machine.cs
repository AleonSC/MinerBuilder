using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// A block that burns fuel to turn one item into another. What it can make is listed in
    /// <see cref="Process.All"/>, and what burns is set by <see cref="BlockType.Burns"/>.
    /// </summary>
    public sealed class Machine
    {
        public const int Input = 0, Fuel = 1, Output = 2, Slots = 3;
        /// <summary>Pipes stop filling a slot at this many blocks, so other machines on the line get some too.</summary>
        public const int PipeLimit = 16;

        // Rounding must not leave a sliver of time or fuel that counts as a whole step.
        const float Tiny = 0.0001f;

        readonly ushort kind;
        ushort working;

        public Inventory Items { get; }
        /// <summary>Seconds spent on the current block.</summary>
        public float Progress { get; private set; }
        /// <summary>Seconds the burning fuel lasts, and how long it lasted when it was new.</summary>
        public float FuelLeft { get; private set; }
        public float FuelTotal { get; private set; }
        public bool IsRunning { get; private set; }

        /// <summary>What it does with the block in its input, or null.</summary>
        public Process Current => Items[Input].Count > 0 ? Process.Find(kind, Items[Input].Id) : null;

        public Machine(ushort kind)
        {
            this.kind = kind;
            Items = new Inventory(Slots, (slot, id) => slot == SlotFor(id));
        }

        public void Tick(float seconds)
        {
            IsRunning = false;
            // Time left over from one block goes to the next, so the frame rate doesn't change the speed.
            while (seconds > Tiny)
            {
                Process process = Current;
                if (Items[Input].Id != working)
                {
                    working = Items[Input].Id;
                    Progress = 0f;
                }
                if (process == null || !HasRoomToFinish(process) || !Burn()) return;

                IsRunning = true;
                float step = Mathf.Min(seconds, Mathf.Min(FuelLeft, Mathf.Max(process.Seconds - Progress, 0f)));
                seconds -= step;
                FuelLeft -= step;
                Progress += step;
                if (Progress >= process.Seconds - Tiny) Finish(process);
            }
        }

        void Finish(Process process)
        {
            Progress = 0f;
            Items.TakeVoxels(Input, CarvedBlock.Volume);
            ItemStack made = process.Makes;
            made.Voxels += Items[Output].Voxels;
            Items.Set(Output, made);
        }

        /// <summary>True if pipes may bring all of this. Amounts are in voxels.</summary>
        public bool WantsFromPipes(IReadOnlyDictionary<ushort, int> items)
        {
            foreach (KeyValuePair<ushort, int> item in items)
            {
                int slot = SlotFor(item.Key);
                // Part of a block would sit in the input and keep everything else out.
                if (slot < 0 || item.Value % CarvedBlock.Volume != 0) return false;
                if (Items[slot].Voxels + item.Value > PipeLimit * CarvedBlock.Volume) return false;
            }
            return Items.HasRoomFor(items);
        }

        /// <summary>Puts back saved timers. The items have to be in place already.</summary>
        public void Restore(float progress, float fuelLeft, float fuelTotal)
        {
            Progress = progress;
            FuelLeft = fuelLeft;
            FuelTotal = fuelTotal;
            working = Items[Input].Id;
        }

        int SlotFor(ushort id) => Blocks.Get(id).Burns > 0f ? Fuel : Process.Find(kind, id) != null ? Input : -1;

        bool HasRoomToFinish(Process process)
        {
            ItemStack output = Items[Output];
            return output.IsEmpty || (output.Id == process.Makes.Id
                && output.Voxels + process.Makes.Voxels <= Inventory.MaxStack * CarvedBlock.Volume);
        }

        /// <summary>Lights the next piece of fuel if the last one is gone. Returns false if there is none.</summary>
        bool Burn()
        {
            if (FuelLeft > Tiny) return true;
            if (Items[Fuel].Count == 0) return false;
            FuelLeft = FuelTotal = Blocks.Get(Items[Fuel].Id).Burns;
            Items.TakeVoxels(Fuel, CarvedBlock.Volume);
            return true;
        }
    }
}
