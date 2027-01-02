using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// Everything about a saved world except its blocks. Blocks, looks and biomes are written by
    /// name, so old saves still load after those lists change.
    /// </summary>
    public sealed class WorldState
    {
        // Version 1 counted items in whole blocks instead of voxels. Version 3 added what lies on the ground.
        // Version 4 moved everything up when worlds got taller. Version 5 added the biomes
        // and version 6 which kind of land it is. Version 7 added the player's health
        // and version 8 the age of the world. Version 9 added what villagers have run out of.
        const byte Version = 9;

        public int Seed;
        /// <summary>What makes the untouched parts. See <see cref="LandGenerator.Create"/>.</summary>
        public byte Land = LandGenerator.Latest;
        /// <summary>How many seconds it has been played. See <see cref="Growth"/>.</summary>
        public double Age;
        /// <summary>What the world is made of, unless its land has regions. Biomes added to the game later stay out, so its land never changes.</summary>
        public IReadOnlyList<Biome> Biomes = Biome.All;
        /// <summary>False until the player has been in the world.</summary>
        public bool HasPlayer;
        public Vector3 Position;
        public float Yaw, Pitch;
        public int Health = MinerBuilder.Health.Most;
        public int SelectedSlot;
        /// <summary>The player's slots, then anything else to hand back to them.</summary>
        public ItemStack[] Items = new ItemStack[0];
        public List<(ItemStack Stack, Vector3 Position)> Drops = new List<(ItemStack, Vector3)>();
        /// <summary>What villagers have run out of.</summary>
        public Market Market = new Market();
        /// <summary>The look given to newly placed blocks, by block id.</summary>
        public byte[] PlacingLooks = new byte[Blocks.Count];

        public void Write(BinaryWriter writer, BlockLooks looks)
        {
            writer.Write(Version);
            writer.Write(Seed);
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

            writer.Write(Biomes.Count);
            foreach (Biome biome in Biomes) writer.Write(biome.Name);
            writer.Write(Land);
            writer.Write((byte)Health);
            writer.Write(Age);
            Market.Write(writer);
        }

        public static WorldState Read(BinaryReader reader, BlockLooks looks)
        {
            byte version = reader.ReadByte();
            if (version < 1 || version > Version) throw new InvalidDataException($"Unknown world version {version}.");

            var state = new WorldState
            {
                Seed = reader.ReadInt32(),
                HasPlayer = reader.ReadBoolean(),
                Position = ReadPosition(reader),
                Yaw = reader.ReadSingle(),
                Pitch = reader.ReadSingle(),
                SelectedSlot = reader.ReadInt32(),
                Items = new ItemStack[ReadCount(reader)],
            };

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
                Vector3 position = ReadPosition(reader);
                ItemStack loose = stack.TakeLooseBits();
                if (!stack.IsEmpty) state.Drops.Add((stack, position));
                if (!loose.IsEmpty) state.Drops.Add((loose, position));
            }

            // Before biomes and taller worlds were put together, each had its own version 4. The one with biomes wasn't moved up yet.
            bool hasBiomes = version > 4 || (version == 4 && reader.BaseStream.Position < reader.BaseStream.Length);
            if (version < 4 || (version == 4 && hasBiomes))
            {
                Vector3 up = Vector3.up * TerrainGenerator.AddedDepth;
                state.Position += up;
                for (int i = 0; i < state.Drops.Count; i++) state.Drops[i] = (state.Drops[i].Stack, state.Drops[i].Position + up);
            }

            var biomes = new List<Biome>();
            int biomeCount = hasBiomes ? ReadCount(reader) : 0;
            for (int i = 0; i < biomeCount; i++)
            {
                string name = reader.ReadString();
                foreach (Biome biome in Biome.All)
                    if (biome.Name == name) biomes.Add(biome);
            }
            if (biomes.Count == 0) biomes.Add(Biome.WoodedHills);
            state.Biomes = biomes;
            state.Land = version < 6 ? LandGenerator.Biomes : reader.ReadByte();
            if (version >= 7) state.Health = reader.ReadByte();
            if (version >= 8) state.Age = reader.ReadDouble();
            if (version >= 9) state.Market = Market.Read(reader);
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
