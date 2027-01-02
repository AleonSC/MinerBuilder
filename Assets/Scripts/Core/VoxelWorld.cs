using System;
using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// The block data for the whole world. Chunks are generated the first time anything reads them,
    /// so callers never have to ask whether a place is loaded. <see cref="Forget"/> lets go of those that are far away.
    /// </summary>
    public sealed class VoxelWorld
    {
        readonly Dictionary<Vector2Int, Chunk> chunks = new Dictionary<Vector2Int, Chunk>();
        readonly HashSet<Vector2Int> unsaved = new HashSet<Vector2Int>();
        readonly Action<Chunk, Vector2Int> generate;
        // Scratch space for letting go of chunks.
        readonly List<Vector2Int> far = new List<Vector2Int>();
        readonly PipeShapes pipeShapes = new PipeShapes();
        readonly List<(Vector3Int Position, Machine Machine)> machines = new List<(Vector3Int, Machine)>();

        public PipeNetwork Pipes { get; }
        public ItemDrops Drops { get; }
        public Lighting Light { get; }
        public Water Water { get; }
        public Growth Growth { get; }
        /// <summary>Every machine that was ever used in the loaded chunks, as of the last tick.</summary>
        public IReadOnlyList<(Vector3Int Position, Machine Machine)> Machines => machines;

        /// <summary>Chunks changed since they were last saved.</summary>
        public IReadOnlyCollection<Vector2Int> Unsaved => unsaved;

        /// <summary>Raised after a block or its look changes, with its position.</summary>
        public event Action<Vector3Int> BlockChanged;

        /// <param name="seed">Decides where grass grows. The same as that of the land.</param>
        public VoxelWorld(Action<Chunk, Vector2Int> generate, int seed = 0)
        {
            this.generate = generate;
            Pipes = new PipeNetwork(this);
            Drops = new ItemDrops(this);
            Light = new Lighting(this);
            Water = new Water(this);
            Growth = new Growth(seed);
            // The first to hear of it, so everyone after this finds the new light.
            BlockChanged += Light.Update;
        }

        /// <summary>Runs all pipes and machines, and lets water flow and grass grow.</summary>
        public void Tick(float seconds)
        {
            Water.Tick(seconds);
            Pipes.Tick(seconds);
            Growth.Tick(seconds);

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
                Take(coord, chunk);
            }
            return chunk;
        }

        /// <summary>
        /// Takes in a chunk that was generated somewhere else, for example by <see cref="LandWorkers"/>. Does nothing if
        /// something needed that chunk earlier, because it may have changed since.
        /// </summary>
        public void Supply(Vector2Int coord, Chunk chunk)
        {
            if (!chunks.ContainsKey(coord)) Take(coord, chunk);
        }

        void Take(Vector2Int coord, Chunk chunk)
        {
            chunk.ContentsChanged += () => unsaved.Add(coord);
            chunks.Add(coord, chunk);
            Growth.Add(coord, chunk);
            Water.Add(coord, chunk);
        }

        /// <summary>
        /// Lets go of chunks farther away than <paramref name="distance"/>, counted in chunks, to free their memory. They
        /// are generated or read from the save again when something needs them. Changes that aren't saved yet stay, and so
        /// do pipes and running machines with everything next to them, because those go on while the player is away.
        /// </summary>
        /// <param name="isNeeded">Returns true for chunks that have to stay for another reason.</param>
        public void Forget(Vector2Int center, int distance, Predicate<Vector2Int> isNeeded)
        {
            far.Clear();
            foreach (Vector2Int coord in chunks.Keys)
                if ((coord - center).sqrMagnitude > distance * distance) far.Add(coord);

            foreach (Vector2Int coord in far)
            {
                if (unsaved.Contains(coord) || !Water.CanRemove(coord) || IsNearWork(coord) || isNeeded(coord)) continue;
                chunks.Remove(coord);
                Growth.Remove(coord);
                Water.Remove(coord);
                Light.Remove(coord);
            }
        }

        /// <summary>True if something works in a chunk or right next to it, where its chests may be.</summary>
        bool IsNearWork(Vector2Int coord)
        {
            for (int z = -1; z <= 1; z++)
            for (int x = -1; x <= 1; x++)
                if (chunks.TryGetValue(coord + new Vector2Int(x, z), out Chunk chunk) && chunk.IsWorking) return true;
            return false;
        }

        /// <summary>False if reading this chunk would have to generate it first.</summary>
        public bool IsLoaded(Vector2Int coord) => chunks.ContainsKey(coord);

        public ushort GetBlock(int x, int y, int z)
        {
            if (y < 0) return Blocks.Bedrock;
            if (y >= Chunk.Height) return Blocks.Air;
            return GetChunk(ChunkOf(x, z))[x & Chunk.Mask, y, z & Chunk.Mask];
        }

        public ushort GetBlock(Vector3Int p) => GetBlock(p.x, p.y, p.z);

        public bool IsSolid(int x, int y, int z) => Blocks.Get(GetBlock(x, y, z)).Solid;

        public bool IsWater(Vector3Int p) => GetBlock(p) == Blocks.Water;

        /// <summary>True for water and lava.</summary>
        public bool IsLiquid(Vector3Int p) => Blocks.Get(GetBlock(p)).IsLiquid;

        /// <summary>How high the water or lava in a block stands, from 0 to 1. It is full if there is more on top.</summary>
        public float LiquidHeight(Vector3Int p)
        {
            ushort id = GetBlock(p);
            if (!Blocks.Get(id).IsLiquid) return 0f;
            if (GetBlock(p + Vector3Int.up) == id) return 1f;
            return id == Blocks.Water ? Water.AmountAt(p) / (float)Water.Full : ChunkMesher.WaterHeight;
        }

        /// <summary>
        /// Returns false if the position is above or below the world. Water and lava run into places that become air, and
        /// water makes room for anything else.
        /// </summary>
        public bool SetBlock(Vector3Int p, ushort id, byte look = BlockLooks.Follow)
        {
            if (p.y < 0 || p.y >= Chunk.Height) return false;
            Vector2Int coord = ChunkOf(p.x, p.z);
            Chunk chunk = GetChunk(coord);
            int water = Water.AmountAt(p);
            chunk[p.x & Chunk.Mask, p.y, p.z & Chunk.Mask] = id;
            chunk.SetLook(p.x & Chunk.Mask, p.y, p.z & Chunk.Mask, look);
            if (id == Blocks.Water) Water.Place(p);
            AfterChange(p, water);
            return true;
        }

        void AfterChange(Vector3Int p, int waterBefore)
        {
            MarkUnsaved(p);
            BlockChanged?.Invoke(p);
            ushort id = GetBlock(p);
            Vector3Int above = p + Vector3Int.up;
            if (Blocks.Get(GetBlock(above)).IsPlant && GrassPatches.PlantOn(id) == Blocks.Air) SetBlock(above, Blocks.Air);
            if (id == Blocks.Air)
            {
                LetTorchesFall(p);
                LetLavaIn(p);
                Water.Wake(p);
            }
            else if (id != Blocks.Water && waterBefore > 0) Water.Push(p, waterBefore);
        }

        /// <summary>The side a torch is held from: 1 for the ground below, 2 to 5 for a wall, or -1 for nothing at all.</summary>
        public int TorchHolder(Vector3Int p)
        {
            for (int side = 1; side < 6; side++)
                if (Blocks.Get(GetBlock(p + ChunkMesher.Directions[side])).Opaque) return side;
            return -1;
        }

        /// <summary>Drops the torches that were held by a block that is gone.</summary>
        void LetTorchesFall(Vector3Int p)
        {
            foreach (Vector3Int side in ChunkMesher.Directions)
            {
                Vector3Int torch = p + side;
                if (GetBlock(torch) != Blocks.Torch || TorchHolder(torch) >= 0) continue;
                SetBlock(torch, Blocks.Air);
                Drops.Add(new ItemStack(Blocks.Torch, 1), torch + new Vector3(0.5f, 0.3f, 0.5f), Vector3.zero);
            }
        }

        /// <summary>
        /// Fills an empty place that touches lava, and everything open below it. It doesn't spread sideways from there.
        /// Where it meets water it turns to stone.
        /// </summary>
        void LetLavaIn(Vector3Int p)
        {
            bool touches = false;
            for (int side = 0; side < 6; side++) touches |= side != 1 && GetBlock(p + ChunkMesher.Directions[side]) == Blocks.Lava;
            if (!touches) return;

            for (; p.y >= 0 && (GetBlock(p) == Blocks.Air || Blocks.Get(GetBlock(p)).IsPlant); p.y--)
            {
                bool meets = false;
                foreach (Vector3Int side in ChunkMesher.Directions) meets |= IsWater(p + side);
                SetBlock(p, meets ? Blocks.Stone : Blocks.Lava);
                if (meets) return;
            }
        }

        /// <summary>The voxels at a place, or null if it holds a plain block or air. Other places may use the same ones, so only change a copy.</summary>
        public CarvedBlock GetCarved(Vector3Int p) => p.y < 0 || p.y >= Chunk.Height ? null
            : GetChunk(ChunkOf(p.x, p.z)).GetCarved(p.x & Chunk.Mask, p.y, p.z & Chunk.Mask);

        /// <summary>How far the plant at a place has grown, from 1 to <see cref="Growth.Stages"/>, or 0 if there is none.</summary>
        public int GetStage(Vector3Int p) => p.y < 0 || p.y >= Chunk.Height ? 0
            : GetChunk(ChunkOf(p.x, p.z)).GetStage(p.x & Chunk.Mask, p.y, p.z & Chunk.Mask);

        /// <summary>The items in a block such as a chest, or null if this block can't hold any.</summary>
        public Inventory GetContainer(Vector3Int p) => p.y < 0 || p.y >= Chunk.Height ? null
            : GetChunk(ChunkOf(p.x, p.z)).GetContainer(p.x & Chunk.Mask, p.y, p.z & Chunk.Mask);

        /// <summary>Lists everything stored in a chest or moving through a pipe.</summary>
        public void AddContents(Vector3Int p, List<ItemStack> into)
        {
            Inventory container = GetContainer(p);
            for (int i = 0; container != null && i < container.Size; i++)
                if (!container[i].IsEmpty) into.Add(container[i]);

            Pipe pipe = GetPipe(p);
            for (int i = 0; pipe != null && i < pipe.Items.Count; i++) into.Add(pipe.Items[i].Stack);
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

        /// <summary>The voxels to touch or aim at, or null if the block is a full cube or air.</summary>
        public CarvedBlock GetShape(Vector3Int p)
        {
            ushort id = GetBlock(p);
            if (id == Blocks.Carved) return GetCarved(p);
            if (Blocks.Get(id).IsTorch) return TorchShapes.Get(TorchHolder(p));
            if (Blocks.Get(id).IsPlant) return PlantShapes.Get(GetStage(p));
            if (Blocks.Get(id).IsPane) return PaneShapes.Get(PaneSides(p));
            if (!Blocks.Get(id).IsPipe) return null;
            JoinedSides(p, out int joined, out int ends);
            return pipeShapes.Body(joined, ends, GetPipe(p).Pulls & ends, Blocks.Get(id).IsSorter);
        }

        /// <summary>The sides that a glass pane reaches out to, as bits: walls, glass and other panes.</summary>
        public int PaneSides(Vector3Int p)
        {
            int sides = 0;
            for (int side = 2; side < 6; side++)
            {
                Vector3Int beside = p + ChunkMesher.Directions[side];
                ushort id = GetBlock(beside);
                bool joins = id == Blocks.Carved ? GetCarved(beside).CoversSide(side ^ 1) : Blocks.IsOpaque(id) || Blocks.Get(id).IsGlass;
                if (joins) sides |= 1 << side;
            }
            return sides;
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

        internal void MarkUnsaved(Vector2Int chunk) => unsaved.Add(chunk);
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
            carved = carved.Copy();
            carved.SetLook(id, look);
            StoreCarved(p, carved);
        }

        // Voxel positions count voxels, so block x starts at voxel x * 16.

        public static Vector3Int BlockOfVoxel(Vector3Int voxel) =>
            new Vector3Int(voxel.x >> CarvedBlock.Bits, voxel.y >> CarvedBlock.Bits, voxel.z >> CarvedBlock.Bits);

        /// <summary>
        /// The kind of one voxel. Blocks that aren't carved count as full, whatever their shape. Water, lava and plants
        /// count as air, because bits can go there.
        /// </summary>
        public ushort GetVoxel(Vector3Int voxel)
        {
            Vector3Int block = BlockOfVoxel(voxel);
            ushort id = GetBlock(block);
            if (Blocks.Get(id).IsOpen) return Blocks.Air;
            return id != Blocks.Carved ? id
                : GetCarved(block).GetBlock(voxel.x & CarvedBlock.Mask, voxel.y & CarvedBlock.Mask, voxel.z & CarvedBlock.Mask);
        }

        /// <summary>Adds up the voxels of each kind in a block.</summary>
        public void CountVoxels(Vector3Int block, Dictionary<ushort, int> counts)
        {
            CarvedBlock carved = GetCarved(block);
            if (carved == null)
            {
                ushort id = GetBlock(block);
                if (id != Blocks.Air) AddTo(counts, id, CarvedBlock.Volume);
                return;
            }

            for (int y = 0; y < CarvedBlock.Size; y++)
            for (int z = 0; z < CarvedBlock.Size; z++)
            for (int x = 0; x < CarvedBlock.Size; x++)
                if (carved.IsSolid(x, y, z)) AddTo(counts, carved.GetBlock(x, y, z), 1);
        }

        /// <summary>
        /// Cuts out voxels and adds up what they were. Skips whatever can't be chiselled. Returns how many
        /// blocks it changed.
        /// </summary>
        public int RemoveVoxels(IReadOnlyList<Vector3Int> voxels, Dictionary<ushort, int> counts)
        {
            var changed = new Dictionary<Vector3Int, CarvedBlock>();
            foreach (Vector3Int voxel in voxels)
            {
                ushort id = GetVoxel(voxel);
                if (Blocks.Get(id).Bits == Blocks.Air) continue;
                CarvedBlock carved = Change(changed, BlockOfVoxel(voxel));
                int x = voxel.x & CarvedBlock.Mask, y = voxel.y & CarvedBlock.Mask, z = voxel.z & CarvedBlock.Mask;
                if (!carved.IsSolid(x, y, z)) continue;
                carved.Set(x, y, z, Blocks.Air);
                AddTo(counts, id, 1);
            }
            foreach (KeyValuePair<Vector3Int, CarvedBlock> block in changed) StoreCarved(block.Key, block.Value);
            return changed.Count;
        }

        /// <summary>Fills those voxels that are empty, using up to <paramref name="most"/>. Returns how many it used.</summary>
        public int AddVoxels(IReadOnlyList<Vector3Int> voxels, ushort id, byte look, int most)
        {
            if (!Blocks.Get(id).CanChisel) return 0;
            var changed = new Dictionary<Vector3Int, CarvedBlock>();
            int used = 0;
            foreach (Vector3Int voxel in voxels)
            {
                if (used == most) break;
                Vector3Int block = BlockOfVoxel(voxel);
                if (block.y < 0 || block.y >= Chunk.Height || GetVoxel(voxel) != Blocks.Air) continue;
                CarvedBlock carved = Change(changed, block);
                int x = voxel.x & CarvedBlock.Mask, y = voxel.y & CarvedBlock.Mask, z = voxel.z & CarvedBlock.Mask;
                if (!carved.IsSolid(x, y, z) && carved.Set(x, y, z, id, look)) used++;
            }
            foreach (KeyValuePair<Vector3Int, CarvedBlock> block in changed) StoreCarved(block.Key, block.Value);
            return used;
        }

        /// <summary>The voxels of a block that is being changed. A whole block or air gets carved the first time.</summary>
        CarvedBlock Change(Dictionary<Vector3Int, CarvedBlock> changed, Vector3Int block)
        {
            if (!changed.TryGetValue(block, out CarvedBlock carved)) changed.Add(block, carved = Carve(block));
            return carved;
        }

        CarvedBlock Carve(Vector3Int p) => GetCarved(p)?.Copy() ?? new CarvedBlock(Blocks.Get(GetBlock(p)).IsOpen ? Blocks.Air : GetBlock(p), GetLook(p));

        void StoreCarved(Vector3Int p, CarvedBlock carved)
        {
            Vector2Int coord = ChunkOf(p.x, p.z);
            int water = Water.AmountAt(p);
            GetChunk(coord).SetCarved(p.x & Chunk.Mask, p.y, p.z & Chunk.Mask, carved);
            AfterChange(p, water);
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
