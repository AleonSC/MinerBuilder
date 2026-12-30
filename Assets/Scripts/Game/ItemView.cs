using UnityEngine;
using UnityEngine.Rendering;

namespace MinerBuilder
{
    /// <summary>Runs pipes and machines and draws the items in them as small cubes, all in one mesh.</summary>
    public sealed class ItemView : MonoBehaviour
    {
        const float PipeItemSize = 0.24f;
        const float MachineItemSize = 0.4f;
        const float ViewDistance = 64f;

        [SerializeField] WorldView worldView;
        [SerializeField] PlayerController player;

        readonly MeshData meshData = new MeshData();
        Transform items;
        Mesh mesh;
        bool wasEmpty = true;

        void Start()
        {
            mesh = new Mesh { name = "Moving Items", indexFormat = IndexFormat.UInt32 };
            var itemsObject = new GameObject("Moving Items");
            items = itemsObject.transform;
            items.SetParent(transform, false);
            itemsObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            itemsObject.AddComponent<MeshRenderer>().sharedMaterial = worldView.BlockMaterial;
        }

        void OnDestroy()
        {
            Destroy(mesh);
        }

        void Update()
        {
            if (player.Paused) return;
            // A long hitch must not fling items through several pipes at once.
            worldView.World.Tick(Mathf.Min(Time.deltaTime, 0.1f));
            Draw();
        }

        void Draw()
        {
            // Measured from near the player, because far from the world's middle floats get too coarse.
            Vector3Int origin = Vector3Int.FloorToInt(player.transform.position);
            meshData.Clear();
            foreach ((Vector3Int position, PipeItem item) in worldView.World.Pipes.Moving)
                AddItem(position - origin + item.Offset, PipeItemSize, item.Stack.Id);

            foreach ((Vector3Int position, Machine machine) in worldView.World.Machines)
            {
                Process process = machine.Current;
                if (!machine.IsRunning || process == null) continue;
                // The block sinks into the top, and what it becomes rises out again.
                float done = machine.Progress / process.Seconds;
                float sunk = done < 0.5f ? done * 2f : (1f - done) * 2f;
                AddItem(position - origin + new Vector3(0.5f, 1f + MachineItemSize * (0.5f - sunk), 0.5f), MachineItemSize,
                    done < 0.5f ? process.Takes : process.Makes.Id);
            }

            bool empty = meshData.Vertices.Count == 0;
            if (empty && wasEmpty) return;
            wasEmpty = empty;
            items.localPosition = origin;
            meshData.CopyTo(mesh);
        }

        void AddItem(Vector3 middle, float size, ushort id)
        {
            if (middle.sqrMagnitude > ViewDistance * ViewDistance) return;
            ChunkMesher.AddCube(meshData, middle - Vector3.one * (size / 2f), size, worldView.Looks.Resolve(id, BlockLooks.Follow));
        }
    }
}
