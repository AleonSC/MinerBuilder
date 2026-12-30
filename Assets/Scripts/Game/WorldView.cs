using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MinerBuilder
{
    /// <summary>Owns the world and keeps chunk meshes built around the player.</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class WorldView : MonoBehaviour
    {
        [SerializeField] int seed = 1337;
        [SerializeField, Range(2, 16)] int viewRadius = 6;
        [SerializeField, Range(1, 8)] int chunksPerFrame = 2;
        [SerializeField] Material blockMaterial;
        [SerializeField] Transform viewer;

        readonly Dictionary<Vector2Int, MeshFilter> views = new Dictionary<Vector2Int, MeshFilter>();
        readonly HashSet<Vector2Int> dirty = new HashSet<Vector2Int>();
        readonly List<Vector2Int> loadOrder = new List<Vector2Int>();
        readonly List<Vector2Int> toUnload = new List<Vector2Int>();
        readonly MeshData meshData = new MeshData();
        Material material;

        public VoxelWorld World { get; private set; }
        public Texture2D Atlas { get; private set; }

        void Awake()
        {
            World = new VoxelWorld(new TerrainGenerator(seed).Generate);
            World.BlockChanged += OnBlockChanged;

            Atlas = BlockAtlas.Build();
            material = new Material(blockMaterial) { mainTexture = Atlas };

            for (int z = -viewRadius; z <= viewRadius; z++)
            for (int x = -viewRadius; x <= viewRadius; x++)
            {
                var offset = new Vector2Int(x, z);
                if (offset.sqrMagnitude <= viewRadius * viewRadius) loadOrder.Add(offset);
            }
            loadOrder.Sort((a, b) => a.sqrMagnitude.CompareTo(b.sqrMagnitude));
        }

        void OnDestroy()
        {
            foreach (MeshFilter view in views.Values)
                if (view != null) Destroy(view.sharedMesh);
            Destroy(material);
            Destroy(Atlas);
        }

        void LateUpdate()
        {
            // Edits rebuild right away so mining never shows a stale block.
            foreach (Vector2Int coord in dirty)
                if (views.TryGetValue(coord, out MeshFilter view)) Rebuild(coord, view);
            dirty.Clear();

            Vector3Int position = Vector3Int.FloorToInt(viewer.position);
            Vector2Int center = VoxelWorld.ChunkOf(position.x, position.z);
            Load(center);
            Unload(center);
        }

        void Load(Vector2Int center)
        {
            int budget = chunksPerFrame;
            foreach (Vector2Int offset in loadOrder)
            {
                Vector2Int coord = center + offset;
                if (views.ContainsKey(coord)) continue;
                views.Add(coord, CreateView(coord));
                if (--budget == 0) return;
            }
        }

        void Unload(Vector2Int center)
        {
            // One chunk of slack, so walking back and forth over a border doesn't rebuild meshes.
            int limit = (viewRadius + 1) * (viewRadius + 1);
            toUnload.Clear();
            foreach (Vector2Int coord in views.Keys)
                if ((coord - center).sqrMagnitude > limit) toUnload.Add(coord);

            foreach (Vector2Int coord in toUnload)
            {
                MeshFilter view = views[coord];
                views.Remove(coord);
                Destroy(view.sharedMesh);
                Destroy(view.gameObject);
            }
        }

        MeshFilter CreateView(Vector2Int coord)
        {
            var chunkObject = new GameObject($"Chunk {coord.x},{coord.y}");
            chunkObject.transform.SetParent(transform, false);
            chunkObject.transform.localPosition = new Vector3(coord.x * Chunk.Size, 0f, coord.y * Chunk.Size);
            chunkObject.AddComponent<MeshRenderer>().sharedMaterial = material;

            var view = chunkObject.AddComponent<MeshFilter>();
            view.sharedMesh = new Mesh { name = chunkObject.name, indexFormat = IndexFormat.UInt32 };
            Rebuild(coord, view);
            return view;
        }

        void Rebuild(Vector2Int coord, MeshFilter view)
        {
            ChunkMesher.Build(World, coord, meshData);
            Mesh mesh = view.sharedMesh;
            mesh.Clear();
            mesh.SetVertices(meshData.Vertices);
            mesh.SetNormals(meshData.Normals);
            mesh.SetUVs(0, meshData.Uvs);
            mesh.SetTriangles(meshData.Triangles, 0);
        }

        void OnBlockChanged(Vector3Int block)
        {
            // A block on a chunk border also shows or hides faces in the chunk next door.
            dirty.Add(VoxelWorld.ChunkOf(block.x, block.z));
            dirty.Add(VoxelWorld.ChunkOf(block.x - 1, block.z));
            dirty.Add(VoxelWorld.ChunkOf(block.x + 1, block.z));
            dirty.Add(VoxelWorld.ChunkOf(block.x, block.z - 1));
            dirty.Add(VoxelWorld.ChunkOf(block.x, block.z + 1));
        }
    }
}
