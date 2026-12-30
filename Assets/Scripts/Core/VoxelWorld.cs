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
        readonly HashSet<Vector2Int> unsaved = new HashSet<Vector2Int>();
        readonly Action<Chunk, Vector2Int> generate;
        readonly PipeShapes pipeShapes = new PipeShapes();
        readonly List<(Vector3Int Position, Machine Machine)> machines = new List<(Vector3Int, Machine)>();

        public PipeNetwork Pipes { get; }
        /// <summary>Every machine that was ever used, as of the last tick.</summary>
        public IReadOnlyList<(Vector3Int Position, Machine Machine)> Machines => machines;

        /// <summary>Chunks changed since they were last saved.</summary>
        public IReadOnlyCollection<Vector2Int> Unsaved => unsaved;

        /// <summary>Raised after a block or its look changes, with its position.</summary>
        public event Action<Vector3Int> BlockChanged;

        public VoxelWorld(Action<Chunk, Vector2Int> generate)
        {
            this.generate = generate;
            Pipes = new PipeNetwork(this);
        }

        /// <summary>Runs all pipes and machines.</summary>
        public void Tick(float seconds)
        {
            Pipes.Tick(seconds);

            machines.Clear();
            foreach (KeyValuePair<Vector2Int, Chunk> chunk in chunks) chunk.Value.CollectMachines(CornerOf(chunk.Key), machines);
            foreach ((Vector3Int position, Machine machine) in machines)
            {
                machine.Tick(seconds);
                if (machine.IsRunning) MarkUnsaved(position);
            }
        }

        public static Vector2Int ChunkOf(int x, int z) => new Vector2Int(x >> Chunk.Bits, z >> Chunk.Bits);

        public Chunk GetChunk(Vector2Int coord)
        {
            if (!chunks.TryGetValue(coord, out Chunk chunk))
            {
                chunk = new Chunk();
                generate(chunk, coord);
                chunk.ContentsChanged += () => unsaved.Add(coord);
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
        public bool SetBlock(Vector3Int p, ushort id, byte look = BlockLooks.Follow)
        {
            if (p.y < 0 || p.y >= Chunk.Height) return false;
            Vector2Int coord = ChunkOf(p.x, p.z);
            Chunk chunk = GetChunk(coord);
            chunk[p.x & Chunk.Mask, p.y, p.z & Chunk.Mask] = id;
            chunk.SetLook(p.x & Chunk.Mask, p.y, p.z & Chunk.Mask, look);
            unsaved.Add(coord);
            BlockChanged?.Invoke(p);
            return true;
        }

        /// <summary>The voxels at a place, or null if it holds a plain block or air.</summary>
        public CarvedBlock GetCarved(Vector3Int p) => p.y < 0 || p.y >= Chunk.Height ? null
            : GetChunk(ChunkOf(p.x, p.z)).GetCarved(p.x & Chunk.Mask, p.y, p.z & Chunk.Mask);

        /// <summary>The items in a block such as a chest, or null if this block can't hold any.</summary>
        public Inventory GetContainer(Vector3Int p) => p.y < 0 || p.y >= Chunk.Height ? null
            : GetChunk(ChunkOf(p.x, p.z)).GetContainer(p.x & Chunk.Mask, p.y, p.z & Chunk.Mask);

        /// <summary>Adds everything stored in a chest or moving through a pipe. Returns false if there was nothing.</summary>
        public bool AddContents(Vector3Int p, Dictionary<ushort, int> into)
        {
            bool any = false;
            Inventory container = GetContainer(p);
            for (int i = 0; container != null && i < container.Size; i++)
            {
                if (container[i].IsEmpty) continue;
                AddTo(into, container[i].Id, container[i].Voxels);
                any = true;
            }

            Pipe pipe = GetPipe(p);
            for (int i = 0; pipe != null && i < pipe.Items.Count; i++)
            {
                AddTo(into, pipe.Items[i].Stack.Id, pipe.Items[i].Stack.Voxels);
                any = true;
            }
            return any;
        }

        // Pipes. Sides are numbered like ChunkMesher.Directions and masks have one bit for each.

        /// <summary>The state of a pipe, or null if there is no pipe here.</summary>
        public Pipe GetPipe(Vector3Int p) => p.y < 0 || p.y >= Chunk.Height ? null
            : GetChunk(ChunkOf(p.x, p.z)).GetPipe(p.x & Chunk.Mask, p.y, p.z & Chunk.Mask);

        /// <summary>The sides of a pipe that touch a chest.</summary>
        public int GetPipeEnds(Vector3Int p)
        {
            JoinedSides(p, out _, out int ends);
            return ends;
        }

        /// <summary>True if this side of a pipe takes items out of the chest there.</summary>
        public bool PullsFrom(Vector3Int p, int side)
        {
            Pipe pipe = GetPipe(p);
            return pipe != null && (pipe.Pulls & (1 << side)) != 0;
        }

        /// <summary>Switches one side of a pipe between putting items in and taking them out.</summary>
        public void TogglePull(Vector3Int p, int side)
        {
            GetPipe(p).Pulls ^= 1 << side;
            MarkUnsaved(p);
            BlockChanged?.Invoke(p);
        }

        /// <summary>Adds an item to what a sorting pipe lets through, or takes it off the list again.</summary>
        public void ToggleFilter(Vector3Int p, ushort id)
        {
            List<ushort> filter = GetPipe(p).Filter;
            if (!filter.Remove(id)) filter.Add(id);
            MarkUnsaved(p);
            BlockChanged?.Invoke(p);
        }

        public CarvedBlock GetPipeFrame(Vector3Int p)
        {
            JoinedSides(p, out int joined, out int ends);
            return pipeShapes.Frame(joined, ends, GetPipe(p).Pulls & ends, Blocks.Get(GetBlock(p)).IsSorter);
        }

        /// <summary>The voxels to touch and aim at, or null if the block is a full cube or air.</summary>
        public CarvedBlock GetShape(Vector3Int p)
        {
            ushort id = GetBlock(p);
            if (id == Blocks.Carved) return GetCarved(p);
            if (!Blocks.Get(id).IsPipe) return null;
            JoinedSides(p, out int joined, out int ends);
            return pipeShapes.Body(joined, ends, GetPipe(p).Pulls & ends, Blocks.Get(id).IsSorter);
        }

        void JoinedSides(Vector3Int p, out int joined, out int ends)
        {
            joined = ends = 0;
            for (int side = 0; side < 6; side++)
            {
                BlockType next = Blocks.Get(GetBlock(p + ChunkMesher.Directions[side]));
                if (next.Slots > 0) ends |= 1 << side;
                if (next.Slots > 0 || next.IsPipe) joined |= 1 << side;
            }
        }

        internal void CollectPipes(List<(Vector3Int Position, Pipe Pipe)> into)
        {
            foreach (KeyValuePair<Vector2Int, Chunk> chunk in chunks)
                chunk.Value.CollectPipes(CornerOf(chunk.Key), into);
        }

        static Vector3Int CornerOf(Vector2Int chunk) => new Vector3Int(chunk.x * Chunk.Size, 0, chunk.y * Chunk.Size);

        internal void MarkUnsaved(Vector3Int p) => unsaved.Add(ChunkOf(p.x, p.z));

        /// <summary>The machine at a place, or null if there is none.</summary>
        public Machine GetMachine(Vector3Int p) => p.y < 0 || p.y >= Chunk.Height ? null
            : GetChunk(ChunkOf(p.x, p.z)).GetMachine(p.x & Chunk.Mask, p.y, p.z & Chunk.Mask);

        /// <summary>Changes the look of a block, or of every voxel of that kind if the block is carved.</summary>
        public void SetLook(Vector3Int p, ushort id, byte look)
        {
            CarvedBlock carved = GetCarved(p);
            if (carved == null)
            {
                if (GetBlock(p) == id) SetBlock(p, id, look);
                return;
            }
            carved.SetLook(id, look);
            StoreCarved(p, carved);
        }

        // Voxel positions count voxels, so block x starts at voxel x * 16. A cube of voxels has to
        // stay inside one block, which it does when its corner is a multiple of its size.

        public static Vector3Int BlockOfVoxel(Vector3Int voxel) =>
            new Vector3Int(voxel.x >> CarvedBlock.Bits, voxel.y >> CarvedBlock.Bits, voxel.z >> CarvedBlock.Bits);

        /// <summary>Adds up the voxels of each kind in a cube.</summary>
        public void CountVoxels(Vector3Int corner, int size, Dictionary<ushort, int> counts)
        {
            Vector3Int block = BlockOfVoxel(corner);
            CarvedBlock carved = GetCarved(block);
            if (carved == null)
            {
                ushort id = GetBlock(block);
                if (id != Blocks.Air) AddTo(counts, id, size * size * size);
                return;
            }

            Vector3Int from = corner - block * CarvedBlock.Size;
            for (int y = from.y; y < from.y + size; y++)
            for (int z = from.z; z < from.z + size; z++)
            for (int x = from.x; x < from.x + size; x++)
                if (carved.IsSolid(x, y, z)) AddTo(counts, carved.GetBlock(x, y, z), 1);
        }

        /// <summary>Empties a cube of voxels. Does nothing to a block that can't be chiselled.</summary>
        public void RemoveVoxels(Vector3Int corner, int size)
        {
            Vector3Int block = BlockOfVoxel(corner);
            if (block.y < 0 || block.y >= Chunk.Height || !Blocks.Get(GetBlock(block)).CanChisel) return;
            CarvedBlock carved = Carve(block);
            Vector3Int from = corner - block * CarvedBlock.Size;
            for (int y = from.y; y < from.y + size; y++)
            for (int z = from.z; z < from.z + size; z++)
            for (int x = from.x; x < from.x + size; x++)
                carved.Set(x, y, z, Blocks.Air);
            StoreCarved(block, carved);
        }

        /// <summary>Fills the empty voxels in a cube, using up to <paramref name="most"/>. Returns how many it used.</summary>
        public int AddVoxels(Vector3Int corner, int size, ushort id, byte look, int most)
        {
            Vector3Int block = BlockOfVoxel(corner);
            if (block.y < 0 || block.y >= Chunk.Height) return 0;
            if (!Blocks.Get(id).CanChisel || !Blocks.Get(GetBlock(block)).CanChisel) return 0;
            CarvedBlock carved = Carve(block);
            Vector3Int from = corner - block * CarvedBlock.Size;
            int used = 0;
            for (int y = from.y; y < from.y + size; y++)
            for (int z = from.z; z < from.z + size; z++)
            for (int x = from.x; x < from.x + size; x++)
                if (used < most && !carved.IsSolid(x, y, z) && carved.Set(x, y, z, id, look)) used++;
            if (used > 0) StoreCarved(block, carved);
            return used;
        }

        CarvedBlock Carve(Vector3Int p) => GetCarved(p) ?? new CarvedBlock(GetBlock(p), GetLook(p));

        void StoreCarved(Vector3Int p, CarvedBlock carved)
        {
            Vector2Int coord = ChunkOf(p.x, p.z);
            GetChunk(coord).SetCarved(p.x & Chunk.Mask, p.y, p.z & Chunk.Mask, carved);
            unsaved.Add(coord);
            BlockChanged?.Invoke(p);
        }

        static void AddTo(Dictionary<ushort, int> counts, ushort id, int amount)
        {
            counts.TryGetValue(id, out int before);
            counts[id] = before + amount;
        }

        public void MarkSaved(Vector2Int coord) => unsaved.Remove(coord);

        public byte GetLook(Vector3Int p) => p.y < 0 || p.y >= Chunk.Height ? BlockLooks.Follow
            : GetChunk(ChunkOf(p.x, p.z)).GetLook(p.x & Chunk.Mask, p.y, p.z & Chunk.Mask);

        /// <summary>Y of the first open space above the highest solid block in a column.</summary>
        public int SurfaceY(int x, int z)
        {
            int y = Chunk.Height;
            while (y > 0 && !IsSolid(x, y - 1, z)) y--;
            return y;
        }
    }
}
