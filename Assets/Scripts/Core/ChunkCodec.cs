using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using CompressionLevel = System.IO.Compression.CompressionLevel;

namespace MinerBuilder
{
    /// <summary>
    /// Reads and writes one chunk. A chunk starts with a list of the block and look names it uses,
    /// then stores each block as a position in that list, then the carved blocks, the items in containers,
    /// the pipes that are doing something, the machines, the amounts of water and how far plants have grown. All compressed.
    /// </summary>
    public static class ChunkCodec
    {
        // Version 2 added carved blocks, version 3 containers, version 4 pipes, version 5 machines
        // and version 6 what pipes let through. Version 7 stores only the layers in use, for taller worlds.
        // Version 8 added how much is in each block of water, and version 9 how far plants have grown.
        const byte Version = 9;
        const int OldHeight = 64;

        public static void Write(Stream stream, Chunk chunk, BlockLooks looks)
        {
            var palette = new Dictionary<int, ushort>();
            var names = new List<(ushort Block, byte Look)>();
            var cells = new ushort[Chunk.Size * Chunk.Size * chunk.Layers];
            var carved = new List<(int Cell, CarvedBlock Block)>();
            var containers = new List<(int Cell, Inventory Items)>();
            var pipes = new List<(int Cell, Pipe Pipe)>();
            var machines = new List<(int Cell, Machine Machine)>();

            int cell = 0;
            for (int y = 0; y < chunk.Layers; y++)
            for (int z = 0; z < Chunk.Size; z++)
            for (int x = 0; x < Chunk.Size; x++)
            {
                ushort block = chunk[x, y, z];
                byte look = chunk.GetLook(x, y, z);
                int key = (block << 8) | look;
                if (!palette.TryGetValue(key, out ushort index))
                {
                    index = (ushort)names.Count;
                    palette.Add(key, index);
                    names.Add((block, look));
                }
                if (block == Blocks.Carved) carved.Add((cell, chunk.GetCarved(x, y, z)));
                Inventory container = chunk.GetContainer(x, y, z);
                if (container != null) containers.Add((cell, container));
                Pipe pipe = chunk.GetPipe(x, y, z);
                if (pipe != null && !pipe.IsIdle) pipes.Add((cell, pipe));
                Machine machine = chunk.GetMachine(x, y, z);
                if (machine != null) machines.Add((cell, machine));
                cells[cell++] = index;
            }

            stream.WriteByte(Version);
            using (var packed = new DeflateStream(stream, CompressionLevel.Fastest, leaveOpen: true))
            using (var writer = new BinaryWriter(packed))
            {
                writer.Write((ushort)names.Count);
                foreach ((ushort block, byte look) in names)
                {
                    writer.Write(Blocks.Get(block).Name);
                    writer.Write(looks.NameOf(block, look));
                }
                writer.Write((ushort)chunk.Layers);
                foreach (ushort index in cells) writer.Write(index);

                writer.Write(carved.Count);
                foreach ((int position, CarvedBlock block) in carved)
                {
                    writer.Write(position);
                    block.Write(writer, looks);
                }

                writer.Write(containers.Count);
                foreach ((int position, Inventory items) in containers)
                {
                    writer.Write(position);
                    writer.Write((byte)items.Size);
                    for (int i = 0; i < items.Size; i++) items[i].Write(writer);
                }

                writer.Write(pipes.Count);
                foreach ((int position, Pipe pipe) in pipes)
                {
                    writer.Write(position);
                    pipe.Write(writer);
                }

                writer.Write(machines.Count);
                foreach ((int position, Machine machine) in machines)
                {
                    writer.Write(position);
                    writer.Write(machine.Progress);
                    writer.Write(machine.FuelLeft);
                    writer.Write(machine.FuelTotal);
                }

                for (int i = 0; i < cells.Length; i++)
                    if (chunk.At(i) == Blocks.Water) writer.Write(chunk.WaterAt(i));

                writer.Write(chunk.GrownUntil);
                writer.Write(chunk.Plants.Count);
                foreach (KeyValuePair<int, byte> plant in chunk.Plants)
                {
                    writer.Write(plant.Key);
                    writer.Write(plant.Value);
                }
            }
        }

        /// <summary>
        /// Fills an empty chunk, or throws and leaves it untouched if the data is damaged. Chunks from before worlds
        /// were taller move up, and <paramref name="generate"/> makes the ground that is new below them.
        /// </summary>
        public static void Read(Stream stream, Chunk chunk, BlockLooks looks, Action<Chunk> generate = null)
        {
            int version = stream.ReadByte();
            if (version < 1 || version > Version) throw new InvalidDataException($"Unknown chunk version {version}.");

            using (var packed = new DeflateStream(stream, CompressionMode.Decompress, leaveOpen: true))
            using (var reader = new BinaryReader(packed))
            {
                var palette = new (ushort Block, byte Look)[reader.ReadUInt16()];
                for (int i = 0; i < palette.Length; i++)
                {
                    string block = reader.ReadString();
                    string look = reader.ReadString();
                    // A block that no longer exists turns into air. A look that is gone follows its kind.
                    if (Blocks.TryFind(block, out ushort id)) palette[i] = (id, looks.Find(id, look));
                }

                bool isOld = version < 7;
                int layers = isOld ? OldHeight : reader.ReadUInt16();
                if (layers > Chunk.Height) throw new InvalidDataException("The chunk file is damaged.");
                var cells = new ushort[Chunk.Size * Chunk.Size * layers];
                for (int i = 0; i < cells.Length; i++)
                {
                    cells[i] = reader.ReadUInt16();
                    if (cells[i] >= palette.Length) throw new InvalidDataException("The chunk file is damaged.");
                }

                var carved = new Dictionary<int, CarvedBlock>();
                int carvedCount = version == 1 ? 0 : reader.ReadInt32();
                for (int i = 0; i < carvedCount; i++)
                {
                    int position = reader.ReadInt32();
                    carved[position] = CarvedBlock.Read(reader, looks);
                }

                var containers = new Dictionary<int, ItemStack[]>();
                int containerCount = version < 3 ? 0 : reader.ReadInt32();
                for (int i = 0; i < containerCount; i++)
                {
                    int position = reader.ReadInt32();
                    var items = new ItemStack[reader.ReadByte()];
                    for (int slot = 0; slot < items.Length; slot++) items[slot] = ItemStack.Read(reader);
                    containers[position] = items;
                }

                var pipes = new Dictionary<int, Pipe>();
                int pipeCount = version < 4 ? 0 : reader.ReadInt32();
                for (int i = 0; i < pipeCount; i++)
                {
                    int position = reader.ReadInt32();
                    pipes[position] = Pipe.Read(reader, hasFilter: version >= 6);
                }

                var machines = new Dictionary<int, (float Progress, float FuelLeft, float FuelTotal)>();
                int machineCount = version < 5 ? 0 : reader.ReadInt32();
                for (int i = 0; i < machineCount; i++)
                {
                    int position = reader.ReadInt32();
                    machines[position] = (reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                }

                var water = new byte[version < 8 ? 0 : cells.Length];
                for (int i = 0; i < water.Length; i++)
                    if (palette[cells[i]].Block == Blocks.Water) water[i] = Math.Min(reader.ReadByte(), (byte)Water.Full);

                double grownUntil = version < 9 ? 0 : reader.ReadDouble();
                var stages = new Dictionary<int, int>();
                int plantCount = version < 9 ? 0 : reader.ReadInt32();
                for (int i = 0; i < plantCount; i++)
                {
                    int position = reader.ReadInt32();
                    stages[position] = Mathf.Clamp(reader.ReadByte(), 1, Growth.Stages);
                }

                if (isOld) generate?.Invoke(chunk);
                chunk.GrownUntil = grownUntil;
                int bottom = isOld ? TerrainGenerator.AddedDepth : 0;
                int cell = 0;
                for (int y = bottom; y < bottom + layers; y++)
                for (int z = 0; z < Chunk.Size; z++)
                for (int x = 0; x < Chunk.Size; x++)
                {
                    // The old bedrock would lie in the middle of the ground.
                    if (isOld && y == bottom && palette[cells[cell]].Block == Blocks.Bedrock)
                    {
                        cell++;
                        continue;
                    }

                    if (carved.TryGetValue(cell, out CarvedBlock voxels)) chunk.SetCarved(x, y, z, voxels);
                    else
                    {
                        (ushort block, byte look) = palette[cells[cell]];
                        chunk[x, y, z] = block;
                        chunk.SetLook(x, y, z, look);
                        // Water without an amount gets one later.
                        if (water.Length > 0 && water[cell] > 0) chunk.SetWater(x, y, z, water[cell]);
                        if (Blocks.Get(block).IsPlant && stages.TryGetValue(cell, out int stage)) chunk.SetPlant(x, y, z, block, stage);
                    }

                    if (containers.TryGetValue(cell, out ItemStack[] stored))
                    {
                        Inventory container = chunk.GetContainer(x, y, z);
                        for (int i = 0; container != null && i < Mathf.Min(stored.Length, container.Size); i++) container.Set(i, stored[i]);
                        container?.SplitLooseBits();
                    }
                    if (pipes.TryGetValue(cell, out Pipe pipe) && Blocks.Get(chunk[x, y, z]).IsPipe) chunk.SetPipe(x, y, z, pipe);
                    if (machines.TryGetValue(cell, out var timers)) chunk.GetMachine(x, y, z)?.Restore(timers.Progress, timers.FuelLeft, timers.FuelTotal);
                    cell++;
                }
            }
        }
    }
}
