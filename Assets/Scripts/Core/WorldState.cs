using System.Collections.Generic;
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
        // Version 1 counted items in whole blocks instead of voxels. Version 3 added what lies on the ground.
        // Version 4 moved everything up when worlds got taller and version 5 added the terrain.
        const byte Version = 5;

        public int Seed;
        /// <summary>Which terrain the untouched parts are made with. See <see cref="TerrainGenerator.Create"/>.</summary>
        public byte Terrain = TerrainGenerator.Latest;
        /// <summary>False until the player has been in the world.</summary>
        public bool HasPlayer;
        public Vector3 Position;
        public float Yaw, Pitch;
        public int SelectedSlot;
        /// <summary>The player's slots, then anything else to hand back to them.</summary>
        public ItemStack[] Items = new ItemStack[0];
        public List<(ItemStack Stack, Vector3 Position)> Drops = new List<(ItemStack, Vector3)>();
        /// <summary>The look given to newly placed blocks, by block id.</summary>
        public byte[] PlacingLooks = new byte[Blocks.Count];

        public void Write(BinaryWriter writer, BlockLooks looks)
        {
            writer.Write(Version);
            writer.Write(Seed);
            writer.Write(Terrain);
            writer.Write(HasPlayer);
            WritePosition(writer, Position);
            writer.Write(Yaw);
            writer.Write(Pitch);
            writer.Write(SelectedSlot);

            writer.Write(Items.Length);
            foreach (ItemStack item in Items) item.Write(writer);

            writer.Write(PlacingLooks.Length);
            for (ushort block = 0; block < PlacingLooks.Length; block++)
            {
                writer.Write(Blocks.Get(block).Name);
                writer.Write(looks.NameOf(block, PlacingLooks[block]));
            }

            writer.Write(Drops.Count);
            foreach ((ItemStack stack, Vector3 position) in Drops)
            {
                stack.Write(writer);
                WritePosition(writer, position);
            }
        }

        public static WorldState Read(BinaryReader reader, BlockLooks looks)
        {
            byte version = reader.ReadByte();
            if (version < 1 || version > Version) throw new InvalidDataException($"Unknown world version {version}.");

            Vector3 moved = version < 4 ? Vector3.up * TerrainGenerator.AddedDepth : Vector3.zero;
            var state = new WorldState
            {
                Seed = reader.ReadInt32(),
                Terrain = version < 5 ? TerrainGenerator.Classic : reader.ReadByte(),
                HasPlayer = reader.ReadBoolean(),
                Position = ReadPosition(reader) + moved,
                Yaw = reader.ReadSingle(),
                Pitch = reader.ReadSingle(),
                SelectedSlot = reader.ReadInt32(),
                Items = new ItemStack[ReadCount(reader)],
            };

            if (state.Terrain < TerrainGenerator.Classic || state.Terrain > TerrainGenerator.Latest)
                throw new InvalidDataException($"Unknown terrain {state.Terrain}.");

            var bits = new List<ItemStack>();
            for (int i = 0; i < state.Items.Length; i++)
            {
                state.Items[i] = ItemStack.Read(reader);
                if (version == 1) state.Items[i].Voxels *= CarvedBlock.Volume;
                ItemStack loose = state.Items[i].TakeLooseBits();
                if (!loose.IsEmpty) bits.Add(loose);
            }
            bits.InsertRange(0, state.Items);
            state.Items = bits.ToArray();

            int lookCount = ReadCount(reader);
            for (int i = 0; i < lookCount; i++)
            {
                string name = reader.ReadString();
                string look = reader.ReadString();
                if (Blocks.TryFind(name, out ushort id)) state.PlacingLooks[id] = looks.Find(id, look);
            }

            int dropCount = version < 3 ? 0 : ReadCount(reader);
            for (int i = 0; i < dropCount; i++)
            {
                ItemStack stack = ItemStack.Read(reader);
                Vector3 position = ReadPosition(reader) + moved;
                ItemStack loose = stack.TakeLooseBits();
                if (!stack.IsEmpty) state.Drops.Add((stack, position));
                if (!loose.IsEmpty) state.Drops.Add((loose, position));
            }
            return state;
        }

        static void WritePosition(BinaryWriter writer, Vector3 position)
        {
            writer.Write(position.x);
            writer.Write(position.y);
            writer.Write(position.z);
        }

        static Vector3 ReadPosition(BinaryReader reader) =>
            new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

        static int ReadCount(BinaryReader reader)
        {
            int count = reader.ReadInt32();
            if (count < 0 || count > ushort.MaxValue) throw new InvalidDataException("The world file is damaged.");
            return count;
        }
    }
}
