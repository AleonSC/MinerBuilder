using System;
using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// Everything that is built in one village, kept apart from the land until each chunk gets its part. Blocks that were
    /// never touched stay as the land made them.
    /// </summary>
    public sealed class VillageCanvas
    {
        struct Cell
        {
            public ushort Id;
            /// <summary>For plants, how far they have grown.</summary>
            public byte Stage;
            /// <summary>The kind of each voxel while this is being built, and what comes of it in the end.</summary>
            public byte[] Voxels;
            public CarvedBlock Carved;
        }

        sealed class Part : Dictionary<Vector3Int, Cell>
        {
            public bool IsFinished;
        }

        readonly Dictionary<Vector2Int, Part> parts = new Dictionary<Vector2Int, Part>();

        /// <summary>Puts a whole block, or air, which clears away whatever the land has there.</summary>
        public void Set(Vector3Int p, ushort id) => Store(p, new Cell { Id = id });

        public void SetPlant(Vector3Int p, ushort id, int stage) => Store(p, new Cell { Id = id, Stage = (byte)stage });

        void Store(Vector3Int p, Cell cell)
        {
            if (p.y <= 0 || p.y >= Chunk.Height) return;
            Vector2Int coord = VoxelWorld.ChunkOf(p.x, p.z);
            if (!parts.TryGetValue(coord, out Part part)) parts.Add(coord, part = new Part());
            part[p] = cell;
        }

        /// <summary>What was built at a place. Air if nothing was.</summary>
        public ushort Get(Vector3Int p)
        {
            if (!TryFind(p, out Cell cell)) return Blocks.Air;
            return cell.Voxels != null || cell.Carved != null ? Blocks.Carved : cell.Id;
        }

        /// <summary>True if something solid is in there, even if it is only part of a block.</summary>
        public bool IsSolid(Vector3Int p) =>
            TryFind(p, out Cell cell) && (cell.Voxels != null ? Array.Exists(cell.Voxels, kind => kind != Blocks.Air) : Blocks.Get(Get(p)).Solid);

        bool TryFind(Vector3Int p, out Cell cell)
        {
            cell = default;
            return parts.TryGetValue(VoxelWorld.ChunkOf(p.x, p.z), out Part part) && part.TryGetValue(p, out cell);
        }

        /// <summary>The voxels of a block to change, by x first, then z, then y. It starts out filled with what was there.</summary>
        public byte[] Carve(Vector3Int p)
        {
            TryFind(p, out Cell cell);
            if (cell.Voxels != null) return cell.Voxels;
            var voxels = new byte[CarvedBlock.Volume];
            if (cell.Id != Blocks.Air && !Blocks.Get(cell.Id).IsPlant) Array.Fill(voxels, (byte)cell.Id);
            Store(p, new Cell { Voxels = voxels });
            return voxels;
        }

        /// <summary>Turns the voxels into blocks, which takes the longest, so it happens when a chunk is needed.</summary>
        static void Finish(Part part)
        {
            foreach (Vector3Int p in new List<Vector3Int>(part.Keys))
            {
                Cell cell = part[p];
                if (cell.Voxels == null) continue;
                CarvedBlock carved = CarvedBlock.From(cell.Voxels);
                part[p] = carved.IsUniform(out ushort id, out _) ? new Cell { Id = id } : new Cell { Id = Blocks.Carved, Carved = carved };
            }
            part.IsFinished = true;
        }

        /// <summary>Puts what was built into a chunk. Any thread may do this once everything is built. Calls back with the place of each chest, inside the chunk.</summary>
        public void Stamp(Chunk chunk, Vector2Int coord, Action<Vector3Int> onChest)
        {
            if (!parts.TryGetValue(coord, out Part part)) return;
            lock (part)
                if (!part.IsFinished) Finish(part);
            foreach (KeyValuePair<Vector3Int, Cell> entry in part)
            {
                int x = entry.Key.x & Chunk.Mask, y = entry.Key.y, z = entry.Key.z & Chunk.Mask;
                Cell cell = entry.Value;
                // Each chunk gets its own, because the player can go on carving it.
                if (cell.Carved != null) chunk.SetCarved(x, y, z, cell.Carved.Copy());
                else if (cell.Id == Blocks.Water) chunk.SetWater(x, y, z, Get(entry.Key + Vector3Int.up) == Blocks.Water ? Water.Full : Water.Still);
                else if (cell.Stage > 0) chunk.SetPlant(x, y, z, cell.Id, cell.Stage);
                else chunk[x, y, z] = cell.Id;
                if (cell.Id == Blocks.Chest) onChest(new Vector3Int(x, y, z));
            }
        }
    }
}
