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
        [SerializeField, Range(1, 8)] int chunksPerFrame = 2;
        [SerializeField, Range(1, 32)] int restylesPerFrame = 3;
        [SerializeField] Material blockMaterial;
        [SerializeField, Tooltip("See-through, seen from both sides.")] Material waterMaterial;
        [SerializeField] Transform viewer;

        /// <summary>What shows one chunk. Most have no water, and then that part stays null.</summary>
        sealed class ChunkView
        {
            public MeshFilter Land, Water;
        }

        readonly Dictionary<Vector2Int, ChunkView> views = new Dictionary<Vector2Int, ChunkView>();
        readonly HashSet<Vector2Int> dirty = new HashSet<Vector2Int>();
        readonly Queue<Vector2Int> restyle = new Queue<Vector2Int>();
        readonly List<Vector2Int> loadOrder = new List<Vector2Int>();
        readonly List<Vector2Int> toUnload = new List<Vector2Int>();
        readonly MeshData meshData = new MeshData(), waterData = new MeshData();
        Material material, water;
        int viewRadius;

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
            water = new Material(waterMaterial) { mainTexture = Atlas.Texture };
        }

        void SetViewRadius(int chunks)
        {
            if (chunks == viewRadius) return;
            viewRadius = chunks;
            loadOrder.Clear();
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
            LandGenerator terrain = LandGenerator.Create(State.Land, State.Seed, State.Biomes);
            World = new VoxelWorld((chunk, coord) =>
            {
                if (!LoadChunk(chunk, coord, terrain)) terrain.Generate(chunk, coord);
            });
            World.BlockChanged += OnBlockChanged;
            foreach ((ItemStack stack, Vector3 position) in State.Drops) World.Drops.Add(stack, position, Vector3.zero);
        }

        bool LoadChunk(Chunk chunk, Vector2Int coord, LandGenerator terrain)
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
            foreach (ChunkView view in views.Values) DestroyMeshes(view);
            Destroy(material);
            Destroy(water);
            Destroy(Atlas.Texture);
        }

        void LateUpdate()
        {
            // Edits rebuild right away so mining never shows a stale block.
            foreach (Vector2Int coord in dirty)
                if (views.TryGetValue(coord, out ChunkView view)) Rebuild(coord, view);
            dirty.Clear();

            for (int i = 0; i < restylesPerFrame && restyle.Count > 0; i++)
            {
                Vector2Int coord = restyle.Dequeue();
                if (views.TryGetValue(coord, out ChunkView view)) Rebuild(coord, view);
            }

            // Follows the slider, also while the game is paused.
            SetViewRadius(FogSetting.ChunksFor(FogSetting.End));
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
                ChunkView view = views[coord];
                views.Remove(coord);
                DestroyMeshes(view);
                Destroy(view.Land.gameObject);
            }
        }

        ChunkView CreateView(Vector2Int coord)
        {
            var view = new ChunkView { Land = CreatePart($"Chunk {coord.x},{coord.y}", transform, material) };
            view.Land.transform.localPosition = new Vector3(coord.x * Chunk.Size, 0f, coord.y * Chunk.Size);
            Rebuild(coord, view);
            return view;
        }

        static MeshFilter CreatePart(string label, Transform parent, Material look)
        {
            var part = new GameObject(label);
            part.transform.SetParent(parent, false);
            part.AddComponent<MeshRenderer>().sharedMaterial = look;
            var filter = part.AddComponent<MeshFilter>();
            filter.sharedMesh = new Mesh { name = label, indexFormat = IndexFormat.UInt32 };
            return filter;
        }

        // Also runs while the scene closes, when the parts may be gone already.
        static void DestroyMeshes(ChunkView view)
        {
            if (view.Land != null) Destroy(view.Land.sharedMesh);
            if (view.Water != null) Destroy(view.Water.sharedMesh);
        }

        void Rebuild(Vector2Int coord, ChunkView view)
        {
            ChunkMesher.Build(World, Looks, coord, meshData, waterData);
            meshData.CopyTo(view.Land.sharedMesh);
            if (view.Water == null)
            {
                if (waterData.Vertices.Count == 0) return;
                view.Water = CreatePart("Water", view.Land.transform, water);
                view.Water.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            waterData.CopyTo(view.Water.sharedMesh);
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
