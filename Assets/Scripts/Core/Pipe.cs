using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Items on their way through a pipe.</summary>
    public sealed class PipeItem
    {
        /// <summary>Value of <see cref="To"/> until the item gets to the middle and picks a way.</summary>
        public const int Undecided = -1;

        public ItemStack Stack;
        /// <summary>The sides it came in by and leaves by.</summary>
        public int From, To = Undecided;
        /// <summary>0 at the side it came in by, 0.5 in the middle, 1 at the side it leaves by.</summary>
        public float Progress;
        /// <summary>The chest it was taken from. It never goes back in there.</summary>
        public Vector3Int Source;
        /// <summary>The chest it is heading for, so others know that space is taken. It only looks for
        /// another one if this one can't take it any more.</summary>
        public Vector3Int? Target;
        /// <summary>Seconds until it looks for a way again.</summary>
        public float Wait;

        /// <summary>Where the middle of the item is inside the pipe's block, from 0 to 1.</summary>
        public Vector3 Offset
        {
            get
            {
                float distance = Mathf.Abs(Progress - 0.5f);
                int side = Progress < 0.5f || To == Undecided ? From : To;
                return Vector3.one * 0.5f + (Vector3)ChunkMesher.Directions[side] * distance;
            }
        }
    }

    /// <summary>What a pipe is doing. Pipes that only pass things on and are empty don't need one.</summary>
    public sealed class Pipe
    {
        /// <summary>Bit mask of the sides that take items out of a chest.</summary>
        public int Pulls;
        /// <summary>Seconds until it takes something again.</summary>
        public float PullWait;
        /// <summary>For sorting pipes, the only items that may come in. Empty lets everything in.</summary>
        public readonly List<ushort> Filter = new List<ushort>();
        public readonly List<PipeItem> Items = new List<PipeItem>();

        /// <summary>True if there is nothing to do and nothing to save.</summary>
        public bool IsIdle => Pulls == 0 && Items.Count == 0 && Filter.Count == 0;

        public bool LetsIn(ushort id) => Filter.Count == 0 || Filter.Contains(id);

        public void Write(BinaryWriter writer)
        {
            writer.Write((byte)Pulls);
            writer.Write(Items.Count);
            foreach (PipeItem item in Items)
            {
                item.Stack.Write(writer);
                writer.Write((byte)item.From);
                writer.Write((sbyte)item.To);
                writer.Write(item.Progress);
                WritePosition(writer, item.Source);
                writer.Write(item.Target.HasValue);
                if (item.Target.HasValue) WritePosition(writer, item.Target.Value);
            }

            writer.Write((byte)Filter.Count);
            foreach (ushort id in Filter) writer.Write(Blocks.Get(id).Name);
        }

        /// <param name="hasFilter">False for saves from before pipes could sort.</param>
        public static Pipe Read(BinaryReader reader, bool hasFilter)
        {
            var pipe = new Pipe { Pulls = reader.ReadByte() & 63 };
            int count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                var item = new PipeItem
                {
                    Stack = ItemStack.Read(reader),
                    From = reader.ReadByte(),
                    To = reader.ReadSByte(),
                    Progress = reader.ReadSingle(),
                    Source = ReadPosition(reader),
                };
                if (hasFilter && reader.ReadBoolean()) item.Target = ReadPosition(reader);
                if (item.From > 5 || item.To < PipeItem.Undecided || item.To > 5) throw new InvalidDataException("The chunk file is damaged.");
                ItemStack loose = item.Stack.TakeLooseBits();
                if (item.Stack.IsEmpty) item.Stack = loose;
                if (!item.Stack.IsEmpty) pipe.Items.Add(item);
            }

            int listed = hasFilter ? reader.ReadByte() : 0;
            for (int i = 0; i < listed; i++)
                if (Blocks.TryFind(reader.ReadString(), out ushort id)) pipe.Filter.Add(id);
            return pipe;
        }

        static void WritePosition(BinaryWriter writer, Vector3Int position)
        {
            writer.Write(position.x);
            writer.Write(position.y);
            writer.Write(position.z);
        }

        static Vector3Int ReadPosition(BinaryReader reader) =>
            new Vector3Int(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
    }
}
