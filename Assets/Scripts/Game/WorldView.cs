using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MinerBuilder
{
    /// <summary>Owns the world and keeps chunk meshes built around the player.</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class WorldView : MonoBehaviour
    {
        [SerializeField, Tooltip("Seed for new worlds. 0 picks a random one.")] int newWorldSeed;
        [SerializeField, Range(2, 16)] int viewRadius = 6;
        [SerializeField, Range(1, 8)] int chunksPerFrame = 2;
        [SerializeField, Range(1, 32)] int restylesPerFrame = 3;
        [SerializeField] Material blockMaterial;
        [SerializeField] Transform viewer;

        readonly Dictionary<Vector2Int, MeshFilter> views = new Dictionary<Vector2Int, MeshFilter>();
        readonly HashSet<Vector2Int> dirty = new HashSet<Vector2Int>();
        readonly Queue<Vector2Int> restyle = new Queue<Vector2Int>();
        readonly List<Vector2Int> loadOrder = new List<Vector2Int>();
        readonly List<Vector2Int> toUnload = new List<Vector2Int>();
        readonly MeshData meshData = new MeshData();
        Material material;

        public VoxelWorld World { get; private set; }
        public WorldFolder Folder { get; private set; }
        public WorldState State { get; private set; }
        /// <summary>False if this world's save couldn't be read, so writing would destroy it.</summary>
        public bool CanSave { get; private set; }
        public BlockLooks Looks { get; private set; }
        public BlockAtlas Atlas { get; private set; }
        /// <summary>What things look like in the hand, on the ground and in pipes.</summary>
        public ItemModels Models { get; private set; }
        /// <summary>Draws anything textured from <see cref="Atlas"/>.</summary>
        public Material BlockMaterial => material;

        void Awake()
        {
            Looks = new BlockLooks();
            Atlas = new BlockAtlas();
            Models = new ItemModels(Atlas.GetTile);
            LookStore.Load(Looks, Atlas);
            Atlas.Apply();
            Looks.CurrentChanged += OnCurrentLookChanged;
            OpenWorld();
            material = new Material(blockMaterial) { mainTexture = Atlas.Texture };

            for (int z = -viewRadius; z <= viewRadius; z++)
            for (int x = -viewRadius; x <= viewRadius; x++)
            {
                var offset = new Vector2Int(x, z);
                if (offset.sqrMagnitude <= viewRadius * viewRadius) loadOrder.Add(offset);
            }
            loadOrder.Sort((a, b) => a.sqrMagnitude.CompareTo(b.sqrMagnitude));
        }

        // Comes after the looks are loaded, because saved blocks refer to them.
        void OpenWorld()
        {
            Folder = new WorldFolder(WorldList.PathOf(WorldList.Current), Looks);
            CanSave = true;
            try
            {
                State = Folder.LoadState();
            }
            catch (Exception e) when (WorldFolder.IsFileProblem(e))
            {
                Debug.LogError($"Couldn't read {WorldList.Current}: {e}");
                CanSave = false;
            }

            State ??= new WorldState { Seed = newWorldSeed != 0 ? newWorldSeed : new System.Random().Next(1, int.MaxValue) };
            var terrain = new TerrainGenerator(State.Seed, State.Biomes);
            World = new VoxelWorld((chunk, coord) =>
            {
                if (!LoadChunk(chunk, coord, terrain)) terrain.Generate(chunk, coord);
            });
            World.BlockChanged += OnBlockChanged;
            foreach ((ItemStack stack, Vector3 position) in State.Drops) World.Drops.Add(stack, position, Vector3.zero);
        }

        bool LoadChunk(Chunk chunk, Vector2Int coord, TerrainGenerator terrain)
        {
            if (!CanSave) return false;
            try
            {
                return Folder.TryLoadChunk(coord, chunk, terrain.Generate);
            }
            catch (Exception e) when (WorldFolder.IsFileProblem(e))
            {
                Debug.LogError($"Couldn't read chunk {coord}, so it goes back to untouched terrain. {e}");
                KeepDamagedChunk(coord);
                return false;
            }
        }

        void KeepDamagedChunk(Vector2Int coord)
        {
            try
            {
                Folder.SetAsideChunk(coord);
            }
            catch (Exception e) when (WorldFolder.IsFileProblem(e))
            {
                // Without a copy, saving could overwrite the only version of that chunk.
                Debug.LogError($"Couldn't copy chunk {coord} either, so saving is off. {e}");
                CanSave = false;
            }
        }

        void OnDestroy()
        {
            foreach (MeshFilter view in views.Values)
                if (view != null) Destroy(view.sharedMesh);
            Destroy(material);
            Destroy(Atlas.Texture);
        }

        void LateUpdate()
        {
            // Edits rebuild right away so mining never shows a stale block.
            foreach (Vector2Int coord in dirty)
                if (views.TryGetValue(coord, out MeshFilter view)) Rebuild(coord, view);
            dirty.Clear();

            for (int i = 0; i < restylesPerFrame && restyle.Count > 0; i++)
            {
                Vector2Int coord = restyle.Dequeue();
                if (views.TryGetValue(coord, out MeshFilter view)) Rebuild(coord, view);
            }

            Vector2Int center = ViewerChunk();
            Load(center);
            Unload(center);
        }

        Vector2Int ViewerChunk()
        {
            Vector3Int position = Vector3Int.FloorToInt(viewer.position);
            return VoxelWorld.ChunkOf(position.x, position.z);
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
            ChunkMesher.Build(World, Looks, coord, meshData);
            meshData.CopyTo(view.sharedMesh);
        }

        void OnCurrentLookChanged()
        {
            // Every chunk needs a new mesh, so spread them over a few frames, nearest first.
            Vector2Int center = ViewerChunk();
            var coords = new List<Vector2Int>(views.Keys);
            coords.Sort((a, b) => (a - center).sqrMagnitude.CompareTo((b - center).sqrMagnitude));
            restyle.Clear();
            foreach (Vector2Int coord in coords) restyle.Enqueue(coord);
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
