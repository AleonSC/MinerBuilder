using System.IO;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// Everything about a saved world except its blocks. Blocks and looks are written by name, so
    /// old saves still load after the lists of blocks and looks change.
    /// </summary>
    public sealed class WorldState
    {
        // Version 1 counted items in whole blocks instead of voxels.
        const byte Version = 2;

        public int Seed;
        /// <summary>False until the player has been in the world.</summary>
        public bool HasPlayer;
        public Vector3 Position;
        public float Yaw, Pitch;
        public int SelectedSlot;
        public ItemStack[] Items = new ItemStack[0];
        /// <summary>The look given to newly placed blocks, by block id.</summary>
        public byte[] PlacingLooks = new byte[Blocks.Count];

        public void Write(BinaryWriter writer, BlockLooks looks)
        {
            writer.Write(Version);
            writer.Write(Seed);
            writer.Write(HasPlayer);
            writer.Write(Position.x);
            writer.Write(Position.y);
            writer.Write(Position.z);
            writer.Write(Yaw);
            writer.Write(Pitch);
            writer.Write(SelectedSlot);

            writer.Write(Items.Length);
            foreach (ItemStack item in Items)
            {
                writer.Write(item.IsEmpty ? "" : Blocks.Get(item.Id).Name);
                writer.Write(item.Voxels);
            }

            writer.Write(PlacingLooks.Length);
            for (ushort block = 0; block < PlacingLooks.Length; block++)
            {
                writer.Write(Blocks.Get(block).Name);
                writer.Write(looks.NameOf(block, PlacingLooks[block]));
            }
        }

        public static WorldState Read(BinaryReader reader, BlockLooks looks)
        {
            byte version = reader.ReadByte();
            if (version < 1 || version > Version) throw new InvalidDataException($"Unknown world version {version}.");

            var state = new WorldState
            {
                Seed = reader.ReadInt32(),
                HasPlayer = reader.ReadBoolean(),
                Position = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()),
                Yaw = reader.ReadSingle(),
                Pitch = reader.ReadSingle(),
                SelectedSlot = reader.ReadInt32(),
                Items = new ItemStack[ReadCount(reader)],
            };

            for (int i = 0; i < state.Items.Length; i++)
            {
                string name = reader.ReadString();
                int amount = reader.ReadInt32();
                if (Blocks.TryFind(name, out ushort id) && id != Blocks.Air)
                    state.Items[i] = version == 1 ? new ItemStack(id, amount) : new ItemStack { Id = id, Voxels = amount };
            }

            int lookCount = ReadCount(reader);
            for (int i = 0; i < lookCount; i++)
            {
                string name = reader.ReadString();
                string look = reader.ReadString();
                if (Blocks.TryFind(name, out ushort id)) state.PlacingLooks[id] = looks.Find(id, look);
            }
            return state;
        }

        static int ReadCount(BinaryReader reader)
        {
            int count = reader.ReadInt32();
            if (count < 0 || count > ushort.MaxValue) throw new InvalidDataException("The world file is damaged.");
            return count;
        }
    }
}
