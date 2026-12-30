using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// Moves items through pipes. An end that pulls takes a block out of its chest at a steady pace, as
    /// long as some other chest on the line has room. Items go to the nearest chest that can take them.
    /// Sorting pipes only let listed items in, and chests behind one that lists the item come first.
    /// Machines count as chests here, except that they only take what they can use and only give what they made.
    /// </summary>
    public sealed class PipeNetwork
    {
        /// <summary>Pipes an item goes through each second.</summary>
        public const float Speed = 4f;
        /// <summary>Seconds between two blocks taken by the same pipe.</summary>
        public const float PullInterval = 0.5f;
        const float RetryInterval = 0.5f;

        /// <summary>A chest that items can go into, and the first side to leave by to get there.</summary>
        struct Exit
        {
            public Vector3Int Container;
            public int FirstSide;
        }

        readonly VoxelWorld world;
        readonly List<(Vector3Int Position, Pipe Pipe)> pipes = new List<(Vector3Int, Pipe)>();
        readonly List<(Vector3Int Position, PipeItem Item)> moving = new List<(Vector3Int, PipeItem)>();
        // The items heading for each chest.
        readonly Dictionary<Vector3Int, List<PipeItem>> heading = new Dictionary<Vector3Int, List<PipeItem>>();
        // Where the pipes lead for one kind of item from a place, kept until one of the pipes or chests found on the way changes.
        readonly Dictionary<(Vector3Int Start, ushort Id), List<Exit>> knownExits = new Dictionary<(Vector3Int, ushort), List<Exit>>();
        readonly HashSet<Vector3Int> searched = new HashSet<Vector3Int>();
        // Scratch space for one search at a time.
        readonly HashSet<Vector3Int> seen = new HashSet<Vector3Int>();
        readonly Queue<(Vector3Int Position, int FirstSide, bool Sorted)> open = new Queue<(Vector3Int, int, bool)>();
        readonly Dictionary<ushort, int> arriving = new Dictionary<ushort, int>();
        readonly HashSet<ushort> tried = new HashSet<ushort>();

        public PipeNetwork(VoxelWorld world)
        {
            this.world = world;
            world.BlockChanged += ForgetExits;
        }

        void ForgetExits(Vector3Int changed)
        {
            BlockType block = Blocks.Get(world.GetBlock(changed));
            if (!block.IsPipe && block.Slots == 0 && !searched.Contains(changed)) return;
            knownExits.Clear();
            searched.Clear();
        }

        /// <summary>Every item in a pipe, with the position of that pipe, as of the last tick.</summary>
        public IReadOnlyList<(Vector3Int Position, PipeItem Item)> Moving => moving;

        public void Tick(float seconds)
        {
            // Work from lists made up front: items change pipes, and a search can load more of the world.
            Collect();
            for (int i = 0; i < moving.Count; i++) Advance(moving[i].Position, moving[i].Item, seconds);
            foreach ((Vector3Int position, Pipe pipe) in pipes)
            {
                if (pipe.Pulls == 0) continue;
                pipe.PullWait -= seconds;
                if (pipe.PullWait > 0f) continue;
                pipe.PullWait = PullInterval;
                for (int side = 0; side < 6; side++)
                    if ((pipe.Pulls & (1 << side)) != 0) Pull(position, pipe, side);
            }
            Collect();
        }

        void Collect()
        {
            pipes.Clear();
            moving.Clear();
            foreach (List<PipeItem> items in heading.Values) items.Clear();
            world.CollectPipes(pipes);
            foreach ((Vector3Int position, Pipe pipe) in pipes)
            foreach (PipeItem item in pipe.Items)
            {
                moving.Add((position, item));
                if (item.Target.HasValue) HeadingFor(item.Target.Value).Add(item);
            }
        }

        List<PipeItem> HeadingFor(Vector3Int container)
        {
            if (!heading.TryGetValue(container, out List<PipeItem> items)) heading.Add(container, items = new List<PipeItem>());
            return items;
        }

        void SetTarget(PipeItem item, Vector3Int? container)
        {
            if (item.Target == container) return;
            if (item.Target.HasValue) HeadingFor(item.Target.Value).Remove(item);
            item.Target = container;
            if (container.HasValue) HeadingFor(container.Value).Add(item);
        }

        void Pull(Vector3Int position, Pipe pipe, int side)
        {
            Vector3Int source = position + ChunkMesher.Directions[side];
            Inventory chest = world.GetContainer(source);
            bool fromMachine = world.GetMachine(source) != null;
            if (chest == null) return;

            tried.Clear();
            for (int slot = 0; slot < chest.Size; slot++)
            {
                ItemStack stack = chest[slot];
                if (fromMachine && slot != Machine.Output) continue;
                if (stack.IsEmpty || !pipe.LetsIn(stack.Id) || !tried.Add(stack.Id)) continue;
                stack.Voxels = Mathf.Min(stack.Voxels, CarvedBlock.Volume);

                var item = new PipeItem { Stack = stack, From = side, Source = source };
                if (!ChooseExit(position, item)) continue;
                // It picks its way again in the middle, but holds its place in the chest until then.
                item.To = PipeItem.Undecided;
                chest.TakeVoxels(slot, stack.Voxels);
                pipe.Items.Add(item);
                moving.Add((position, item));
                world.MarkUnsaved(position);
                return;
            }
        }

        void Advance(Vector3Int position, PipeItem item, float seconds)
        {
            float progress = item.Progress + Speed * seconds;
            if (item.To == PipeItem.Undecided && progress >= 0.5f)
            {
                item.Progress = Mathf.Max(item.Progress, Mathf.Min(progress, 0.5f));
                item.Wait -= seconds;
                if (item.Wait > 0f) return;
                if (!ChooseExit(position, item))
                {
                    item.Wait = RetryInterval;
                    return;
                }
                item.Wait = 0f;
            }

            item.Progress = progress;
            if (progress >= 1f) Leave(position, item);
        }

        void Leave(Vector3Int position, PipeItem item)
        {
            Vector3Int next = position + ChunkMesher.Directions[item.To];
            Pipe pipe = world.GetPipe(position);
            world.MarkUnsaved(position);

            Inventory container = world.GetContainer(next);
            if (container != null && next != item.Source && !world.PullsFrom(position, item.To))
            {
                item.Stack.Voxels = container.AddVoxels(item.Stack.Id, item.Stack.Voxels);
                if (item.Stack.IsEmpty)
                {
                    pipe.Items.Remove(item);
                    return;
                }
            }
            else if (Blocks.Get(world.GetBlock(next)).IsPipe)
            {
                pipe.Items.Remove(item);
                world.GetPipe(next).Items.Add(item);
                world.MarkUnsaved(next);
                item.From = item.To ^ 1;
                item.To = PipeItem.Undecided;
                item.Progress -= 1f;
                return;
            }

            // The way out is gone or full. Go back to the middle and look again.
            item.From = item.To;
            item.To = PipeItem.Undecided;
            SetTarget(item, null);
            item.Progress = 0f;
        }

        /// <summary>Points the item at the chest it was heading for, or else at the first other one with room.</summary>
        bool ChooseExit(Vector3Int position, PipeItem item)
        {
            List<Exit> exits = FindExits(position, item.Stack.Id);
            if (item.Target.HasValue)
                foreach (Exit exit in exits)
                    if (exit.Container == item.Target.Value && TryHead(item, exit)) return true;

            foreach (Exit exit in exits)
                if (TryHead(item, exit)) return true;
            SetTarget(item, null);
            return false;
        }

        /// <summary>Picks this exit if there is room for the item and everything else heading there.</summary>
        bool TryHead(PipeItem item, Exit exit)
        {
            if (exit.Container == item.Source) return false;
            arriving.Clear();
            arriving[item.Stack.Id] = item.Stack.Voxels;
            foreach (PipeItem other in HeadingFor(exit.Container))
            {
                if (other == item || other.Stack.IsEmpty) continue;
                arriving.TryGetValue(other.Stack.Id, out int before);
                arriving[other.Stack.Id] = before + other.Stack.Voxels;
            }

            Machine machine = world.GetMachine(exit.Container);
            if (!(machine?.WantsFromPipes(arriving) ?? world.GetContainer(exit.Container).HasRoomFor(arriving))) return false;
            item.To = exit.FirstSide;
            SetTarget(item, exit.Container);
            return true;
        }

        /// <summary>Lists every chest the pipes lead this item into from here. Sorted ones first, then nearest first.</summary>
        List<Exit> FindExits(Vector3Int start, ushort id)
        {
            if (knownExits.TryGetValue((start, id), out List<Exit> exits)) return exits;
            exits = new List<Exit>();
            int sortedExits = 0;
            seen.Clear();
            open.Clear();
            seen.Add(start);
            open.Enqueue((start, PipeItem.Undecided, false));
            while (open.Count > 0)
            {
                (Vector3Int position, int firstSide, bool sorted) = open.Dequeue();
                for (int side = 0; side < 6; side++)
                {
                    Vector3Int next = position + ChunkMesher.Directions[side];
                    BlockType block = Blocks.Get(world.GetBlock(next));
                    int first = firstSide == PipeItem.Undecided ? side : firstSide;
                    if (block.IsPipe)
                    {
                        searched.Add(next);
                        Pipe pipe = world.GetPipe(next);
                        if (pipe.LetsIn(id) && seen.Add(next)) open.Enqueue((next, first, sorted || pipe.Filter.Count > 0));
                    }
                    else if (block.Slots > 0)
                    {
                        searched.Add(next);
                        if (world.PullsFrom(position, side)) continue;
                        var exit = new Exit { Container = next, FirstSide = first };
                        if (sorted) exits.Insert(sortedExits++, exit);
                        else exits.Add(exit);
                    }
                }
            }
            searched.Add(start);
            knownExits.Add((start, id), exits);
            return exits;
        }
    }
}
