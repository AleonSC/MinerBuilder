using UnityEngine;
using UnityEngine.Rendering;

namespace MinerBuilder
{
    /// <summary>Runs the pipes and draws the items inside them as small cubes, all in one mesh.</summary>
    public sealed class PipeView : MonoBehaviour
    {
        const float ItemSize = 0.24f;
        const float ViewDistance = 64f;

        [SerializeField] WorldView worldView;
        [SerializeField] PlayerController player;

        readonly MeshData meshData = new MeshData();
        Transform items;
        Mesh mesh;
        bool wasEmpty = true;

        void Start()
        {
            mesh = new Mesh { name = "Pipe Items", indexFormat = IndexFormat.UInt32 };
            var itemsObject = new GameObject("Pipe Items");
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
            worldView.World.Pipes.Tick(Mathf.Min(Time.deltaTime, 0.1f));
            Draw();
        }

        void Draw()
        {
            // Measured from near the player, because far from the world's middle floats get too coarse.
            Vector3Int origin = Vector3Int.FloorToInt(player.transform.position);
            meshData.Clear();
            foreach ((Vector3Int position, PipeItem item) in worldView.World.Pipes.Moving)
            {
                Vector3 middle = position - origin + item.Offset;
                if (middle.sqrMagnitude > ViewDistance * ViewDistance) continue;
                ChunkMesher.AddCube(meshData, middle - Vector3.one * (ItemSize / 2f), ItemSize,
                    worldView.Looks.Resolve(item.Stack.Id, BlockLooks.Follow));
            }

            bool empty = meshData.Vertices.Count == 0;
            if (empty && wasEmpty) return;
            wasEmpty = empty;
            items.localPosition = origin;
            meshData.CopyTo(mesh);
        }
    }
}
