using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Runs pipes, machines and drops, and draws the items in them, all in one mesh.</summary>
    public sealed class ItemView : MonoBehaviour
    {
        const float PipeItemSize = 0.24f;
        const float MachineItemSize = 0.4f;
        const float DropSize = 0.25f;
        // Pictures are mostly empty, so they need to be bigger than blocks to look the same size.
        const float PictureScale = 1.7f;
        const float ViewDistance = 64f;

        [SerializeField] WorldView worldView;
        [SerializeField] PlayerController player;
        [SerializeField] BlockInteractor interactor;

        LooseMesh items;

        void Start()
        {
            items = new LooseMesh("Moving Items", transform, worldView.BlockMaterial);
        }

        void OnDestroy()
        {
            items.Destroy();
        }

        void Update()
        {
            if (player.Paused) return;
            // A long hitch must not fling items through several pipes at once.
            float seconds = Mathf.Min(Time.deltaTime, 0.1f);
            worldView.World.Tick(seconds);
            worldView.World.Drops.Tick(seconds, player.Body, interactor.Inventory);

            items.Begin(player.transform.position);
            AddPipeItems();
            AddMachineItems();
            AddDrops();
            items.End();
        }

        void AddPipeItems()
        {
            foreach ((Vector3Int position, PipeItem item) in worldView.World.Pipes.Moving)
                AddItem(position - items.Origin + item.Offset, PipeItemSize, item.Stack.Id);
        }

        void AddMachineItems()
        {
            foreach ((Vector3Int position, Machine machine) in worldView.World.Machines)
            {
                Process process = machine.Current;
                if (!machine.IsRunning || process == null) continue;
                // The block sinks into the top, and what it becomes rises out again.
                float done = machine.Progress / process.Seconds;
                float sunk = done < 0.5f ? done * 2f : (1f - done) * 2f;
                AddItem(position - items.Origin + new Vector3(0.5f, 1f + MachineItemSize * (0.5f - sunk), 0.5f), MachineItemSize,
                    done < 0.5f ? process.Takes : process.Makes.Id);
            }
        }

        void AddDrops()
        {
            foreach (ItemDrop drop in worldView.World.Drops.All)
            {
                float hover = DropSize * 0.75f + 0.05f * Mathf.Sin(drop.Age * 2.5f);
                Vector3 middle = drop.Position - items.Origin + Vector3.up * hover;
                // A few on top of each other stand for a pile.
                int shown = drop.Stack.Count >= 32 ? 3 : drop.Stack.Count >= 2 ? 2 : 1;
                for (int i = 0; i < shown; i++)
                    AddItem(middle + new Vector3(0.09f, 0.07f, 0.06f) * i, DropSize, drop.Stack.Id, drop.Age * 70f);
            }
        }

        void AddItem(Vector3 middle, float size, ushort id, float turn = 0f)
        {
            if (middle.sqrMagnitude > ViewDistance * ViewDistance) return;
            MeshData model = worldView.Models.Get(id, worldView.Looks.Resolve(id, BlockLooks.Follow));
            items.Data.Light = worldView.LightOn(middle + items.Origin, id);
            items.Data.Append(model, middle, Blocks.Get(id).IsPicture ? size * PictureScale : size, turn);
        }
    }
}
