using System;
using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// The block data for the whole world. Chunks are generated the first time anything reads them,
    /// so callers never have to ask whether a place is loaded.
    /// </summary>
    public sealed class VoxelWorld
    {
        readonly Dictionary<Vector2Int, Chunk> chunks = new Dictionary<Vector2Int, Chunk>();
        readonly Action<Chunk, Vector2Int> generate;

        /// <summary>Raised after a block changes, with its position.</summary>
        public event Action<Vector3Int> BlockChanged;

        public VoxelWorld(Action<Chunk, Vector2Int> generate)
        {
            this.generate = generate;
        }

        public static Vector2Int ChunkOf(int x, int z) => new Vector2Int(x >> Chunk.Bits, z >> Chunk.Bits);

        public Chunk GetChunk(Vector2Int coord)
        {
            if (!chunks.TryGetValue(coord, out Chunk chunk))
            {
                chunk = new Chunk();
                generate(chunk, coord);
                chunks.Add(coord, chunk);
            }
            return chunk;
        }

        public ushort GetBlock(int x, int y, int z)
        {
            if (y < 0) return Blocks.Bedrock;
            if (y >= Chunk.Height) return Blocks.Air;
            return GetChunk(ChunkOf(x, z))[x & Chunk.Mask, y, z & Chunk.Mask];
        }

        public ushort GetBlock(Vector3Int p) => GetBlock(p.x, p.y, p.z);

        public bool IsSolid(int x, int y, int z) => Blocks.Get(GetBlock(x, y, z)).Solid;

        /// <summary>Returns false if the position is above or below the world.</summary>
        public bool SetBlock(Vector3Int p, ushort id)
        {
            if (p.y < 0 || p.y >= Chunk.Height) return false;
            GetChunk(ChunkOf(p.x, p.z))[p.x & Chunk.Mask, p.y, p.z & Chunk.Mask] = id;
            BlockChanged?.Invoke(p);
            return true;
        }

        /// <summary>Y of the first open space above the highest solid block in a column.</summary>
        public int SurfaceY(int x, int z)
        {
            int y = Chunk.Height;
            while (y > 0 && !IsSolid(x, y - 1, z)) y--;
            return y;
        }
    }
}
