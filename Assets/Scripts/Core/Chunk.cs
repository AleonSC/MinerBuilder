using System;
using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>A full-height column of blocks. Data only, no rendering.</summary>
    public sealed class Chunk
    {
        public const int Bits = 4;
        public const int Size = 1 << Bits;
        public const int Mask = Size - 1;
        public const int Height = 384;

        const int Layer = Size * Size;
        // Memory is added this many layers at a time, so the open sky costs nothing.
        const int LayerStep = 16;

        ushort[] blocks = new ushort[0];
        byte[] looks = new byte[0];
        // How much is in each block of water. Most chunks have none.
        byte[] water = new byte[0];
        readonly ushort[] opaque = new ushort[Height];
        readonly Dictionary<int, CarvedBlock> carved = new Dictionary<int, CarvedBlock>();
        readonly Dictionary<int, Inventory> containers = new Dictionary<int, Inventory>();
        readonly Dictionary<int, Machine> machines = new Dictionary<int, Machine>();
        readonly Dictionary<int, Pipe> pipes = new Dictionary<int, Pipe>();
        // How far each plant has grown.
        readonly Dictionary<int, byte> plants = new Dictionary<int, byte>();

        /// <summary>Raised when the items in any container change.</summary>
        public event Action ContentsChanged;

        /// <summary>True if pipes or machines do something here, also while the player is away.</summary>
        public bool IsWorking
        {
            get
            {
                if (pipes.Count > 0) return true;
                foreach (Machine machine in machines.Values)
                    if (machine.IsRunning) return true;
                return false;
            }
        }

        /// <summary>How many blocks have water in them.</summary>
        public int WaterCount { get; private set; }

        /// <summary>How many blocks are glass, whole or in panes.</summary>
        public int GlassCount { get; private set; }

        /// <summary>The age of the world up to which plants have grown here. See <see cref="Growth"/>.</summary>
        public double GrownUntil { get; internal set; }

        /// <summary>The stage of each plant, by its place counted through: x first, then z, then y.</summary>
        public IReadOnlyDictionary<int, byte> Plants => plants;

        /// <summary>Everything from this y up is air.</summary>
        public int Layers => blocks.Length / Layer;

        /// <summary>True if a layer has no gaps to see through. The world ends in bedrock, so everything below it counts.</summary>
        public bool IsOpaque(int y) => y < 0 || (y < Height && opaque[y] == Layer);

        public ushort this[int x, int y, int z]
        {
            get
            {
                int index = Index(x, y, z);
                return index < blocks.Length ? blocks[index] : Blocks.Air;
            }
            set
            {
                int index = Index(x, y, z);
                if (index >= blocks.Length)
                {
                    if (value == Blocks.Air) return;
                    int layers = Mathf.Min((y / LayerStep + 1) * LayerStep, Height);
                    Array.Resize(ref blocks, layers * Layer);
                    Array.Resize(ref looks, layers * Layer);
                }
                if (blocks[index] == Blocks.Carved) carved.Remove(index);
                // Setting the same block again, to change its look, keeps what is inside.
                if (blocks[index] != value)
                {
                    containers.Remove(index);
                    machines.Remove(index);
                    pipes.Remove(index);
                    if (Blocks.Get(blocks[index]).IsPlant) plants.Remove(index);
                    if (Blocks.Get(value).IsPlant) plants[index] = 1;
                }
                if (Blocks.Get(blocks[index]).Opaque) opaque[y]--;
                if (Blocks.Get(value).Opaque) opaque[y]++;
                if (Blocks.Get(blocks[index]).IsGlass) GlassCount--;
                if (Blocks.Get(value).IsGlass) GlassCount++;
                if (blocks[index] == Blocks.Water)
                {
                    WaterCount--;
                    water[index] = 0;
                }
                if (value == Blocks.Water)
                {
                    WaterCount++;
                    if (water.Length < blocks.Length) Array.Resize(ref water, blocks.Length);
                }
                blocks[index] = value;
            }
        }

        /// <summary>The block at a place counted through: x first, then z, then y.</summary>
        internal ushort At(int index) => index < blocks.Length ? blocks[index] : Blocks.Air;

        /// <summary>
        /// True if a block and the six around it have no gaps, so nothing of it can show. The place must not be on the
        /// border of the chunk or at the bottom of the world.
        /// </summary>
        internal bool IsBuried(int index)
        {
            ushort[] all = blocks;
            return index + Layer < all.Length && Blocks.IsOpaque(all[index])
                && Blocks.IsOpaque(all[index + 1]) && Blocks.IsOpaque(all[index - 1])
                && Blocks.IsOpaque(all[index + Size]) && Blocks.IsOpaque(all[index - Size])
                && Blocks.IsOpaque(all[index + Layer]) && Blocks.IsOpaque(all[index - Layer]);
        }

        /// <summary>The amount of water in a block that has some. Counted like <see cref="At"/>.</summary>
        internal byte WaterAt(int index) => water[index];

        /// <summary>Changes how much water is at a place, which is air if there is none left.</summary>
        internal void SetWater(int x, int y, int z, int amount)
        {
            ushort id = amount > 0 ? Blocks.Water : Blocks.Air;
            if (this[x, y, z] != id) this[x, y, z] = id;
            if (amount > 0) water[Index(x, y, z)] = (byte)amount;
        }

        /// <summary>How far the plant at a place has grown, from 1 to <see cref="Growth.Stages"/>, or 0 if there is none.</summary>
        public int GetStage(int x, int y, int z) => plants.TryGetValue(Index(x, y, z), out byte stage) ? stage : 0;

        /// <summary>Puts a plant at a place, or changes how far the one that is there has grown.</summary>
        internal void SetPlant(int x, int y, int z, ushort id, int stage)
        {
            if (this[x, y, z] != id) this[x, y, z] = id;
            plants[Index(x, y, z)] = (byte)stage;
        }

        /// <summary>Gives water that came without an amount as much as it has in a lake at rest.</summary>
        internal void FillWater()
        {
            if (WaterCount == 0) return;
            for (int i = 0; i < blocks.Length; i++)
                if (blocks[i] == Blocks.Water && water[i] == 0) water[i] = (byte)(At(i + Layer) == Blocks.Water ? Water.Full : Water.Still);
        }

        /// <summary>The look picked for one block. See <see cref="BlockLooks"/> for what the number means.</summary>
        public byte GetLook(int x, int y, int z)
        {
            int index = Index(x, y, z);
            return index < looks.Length ? looks[index] : BlockLooks.Follow;
        }

        public void SetLook(int x, int y, int z, byte look)
        {
            int index = Index(x, y, z);
            if (index < looks.Length) looks[index] = look;
        }

        /// <summary>The voxels at a place, or null if it holds a plain block or air.</summary>
        public CarvedBlock GetCarved(int x, int y, int z) => carved.TryGetValue(Index(x, y, z), out CarvedBlock block) ? block : null;

        /// <summary>Stores voxels, or the plain block or air they add up to.</summary>
        public void SetCarved(int x, int y, int z, CarvedBlock block)
        {
            if (block.IsUniform(out ushort id, out byte look))
            {
                this[x, y, z] = id;
                SetLook(x, y, z, look);
                return;
            }
            this[x, y, z] = Blocks.Carved;
            SetLook(x, y, z, BlockLooks.Follow);
            carved[Index(x, y, z)] = block;
        }

        /// <summary>The items in a block such as a chest, or null if this block can't hold any.</summary>
        public Inventory GetContainer(int x, int y, int z)
        {
            int index = Index(x, y, z);
            if (containers.TryGetValue(index, out Inventory container)) return container;
            BlockType block = Blocks.Get(this[x, y, z]);
            if (block.Slots == 0) return null;

            if (block.IsMachine)
            {
                var machine = new Machine(block.Id);
                machines.Add(index, machine);
                container = machine.Items;
            }
            else container = new Inventory(block.Slots);
            container.Changed += () => ContentsChanged?.Invoke();
            containers.Add(index, container);
            return container;
        }

        /// <summary>The machine at a place, or null if there is none.</summary>
        public Machine GetMachine(int x, int y, int z)
        {
            // Machines are made together with their slots.
            GetContainer(x, y, z);
            return machines.TryGetValue(Index(x, y, z), out Machine machine) ? machine : null;
        }

        /// <summary>Lists the machines that were ever used, with their positions.</summary>
        public void CollectMachines(Vector3Int corner, List<(Vector3Int Position, Machine Machine)> into)
        {
            foreach (KeyValuePair<int, Machine> machine in machines) into.Add((corner + Local(machine.Key), machine.Value));
        }

        /// <summary>The state of a pipe, or null if there is no pipe here.</summary>
        public Pipe GetPipe(int x, int y, int z)
        {
            int index = Index(x, y, z);
            if (pipes.TryGetValue(index, out Pipe pipe)) return pipe;
            if (!Blocks.Get(this[x, y, z]).IsPipe) return null;
            pipe = new Pipe();
            pipes.Add(index, pipe);
            return pipe;
        }

        public void SetPipe(int x, int y, int z, Pipe pipe) => pipes[Index(x, y, z)] = pipe;

        /// <summary>Lists the pipes that have something to do, with their positions.</summary>
        public void CollectPipes(Vector3Int corner, List<(Vector3Int Position, Pipe Pipe)> into)
        {
            foreach (KeyValuePair<int, Pipe> pipe in pipes)
                if (!pipe.Value.IsIdle)
                    into.Add((corner + Local(pipe.Key), pipe.Value));
        }

        internal static Vector3Int Local(int index) => new Vector3Int(index & Mask, index >> (Bits * 2), (index >> Bits) & Mask);
        static int Index(int x, int y, int z) => (y << (Bits * 2)) | (z << Bits) | x;
    }
}
