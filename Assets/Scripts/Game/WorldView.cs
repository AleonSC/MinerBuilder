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
        [SerializeField, Range(1, 32), Tooltip("How many chunks get new water when it flows.")] int waterPerFrame = 4;
        [SerializeField, Range(1, 32), Tooltip("How many chunks get new plants when they grow.")] int plantsPerFrame = 4;
        [SerializeField] Material blockMaterial;
        [SerializeField, Tooltip("See-through, seen from both sides.")] Material waterMaterial;
        [SerializeField, Tooltip("Shines by itself.")] Material lavaMaterial;
        [SerializeField, Tooltip("Leaves out the see-through pixels, seen from both sides.")] Material plantMaterial;
        [SerializeField] Transform viewer;

        /// <summary>
        /// What shows one chunk. Those without water, lava, plants or glass keep null for that part. Deep holds the caves far
        /// below and Lava belongs to it.
        /// </summary>
        sealed class ChunkView
        {
            public MeshFilter Land, Water, Plants, Glass, Deep, Lava;
            /// <summary>Places just above the lava.</summary>
            public readonly List<Vector3> Glow = new List<Vector3>();
        }

        // Seen from above the ground, the caves below only show when looking down a hole close by.
        const int DeepRadius = 3;
        const float DeepMargin = 12f;

        readonly Dictionary<Vector2Int, ChunkView> views = new Dictionary<Vector2Int, ChunkView>();
        readonly HashSet<Vector2Int> dirty = new HashSet<Vector2Int>();
        readonly Queue<Vector2Int> restyle = new Queue<Vector2Int>(), flowing = new Queue<Vector2Int>(), growing = new Queue<Vector2Int>();
        readonly List<Vector2Int> loadOrder = new List<Vector2Int>();
        readonly List<Vector2Int> toUnload = new List<Vector2Int>();
        readonly List<(Vector2Int Coord, Chunk Chunk)> made = new List<(Vector2Int, Chunk)>();
        // Chunks that have to be read from the save instead of generated.
        readonly HashSet<Vector2Int> saved = new HashSet<Vector2Int>();
        readonly MeshData meshData = new MeshData(), waterData = new MeshData(), lavaData = new MeshData(), deepData = new MeshData(), plantData = new MeshData(),
            glassData = new MeshData();
        Material material, water, lava, plants;
        int viewRadius;
        LandWorkers workers;
        // False if the world couldn't be read, so its land isn't the land that the saved chunks belong to.
        bool fitsSave;

        public VoxelWorld World { get; private set; }
        public WorldFolder Folder { get; private set; }
        public WorldState State { get; private set; }
        /// <summary>What untouched land is made by. Only for the main thread, the workers have their own.</summary>
        public LandGenerator Land { get; private set; }

        /// <summary>The light that something loose has at a point in the world. Torches and lanterns shine by themselves.</summary>
        public Color32 LightOn(Vector3 point, ushort id = Blocks.Air) => Blocks.Get(id).Glow > 0 ? Lighting.Shining : World.Light.Blend(point);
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
            lava = new Material(lavaMaterial) { mainTexture = Atlas.Texture };
            plants = new Material(plantMaterial) { mainTexture = Atlas.Texture };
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
            fitsSave = CanSave;

            State ??= new WorldState { Seed = newWorldSeed != 0 ? newWorldSeed : new System.Random().Next(1, int.MaxValue) };
            LandGenerator terrain = Land = LandGenerator.Create(State.Land, State.Seed, State.Biomes);
            World = new VoxelWorld((chunk, coord) =>
            {
                if (!LoadChunk(chunk, coord, terrain)) terrain.Generate(chunk, coord);
            }, State.Seed);
            World.Growth.Age = State.Age;
            World.BlockChanged += OnBlockChanged;
            World.Light.Changed += Restyle;
            World.Water.Changed += Flow;
            World.Growth.Changed += Grow;
            workers = new LandWorkers(() => LandGenerator.Create(State.Land, State.Seed, State.Biomes), LandWorkers.ThreadsFor(SystemInfo.processorCount));
            foreach ((ItemStack stack, Vector3 position) in State.Drops) World.Drops.Add(stack, position, Vector3.zero);
        }

        bool LoadChunk(Chunk chunk, Vector2Int coord, LandGenerator terrain)
        {
            if (!fitsSave) return false;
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
            workers?.Dispose();
            foreach (ChunkView view in views.Values) DestroyMeshes(view);
            Destroy(material);
            Destroy(water);
            Destroy(lava);
            Destroy(plants);
            Destroy(Atlas.Texture);
        }

        void LateUpdate()
        {
            // Edits rebuild right away so mining never shows a stale block.
            foreach (Vector2Int coord in dirty)
                if (views.TryGetValue(coord, out ChunkView view)) Rebuild(coord, view);

            for (int i = 0; i < restylesPerFrame && restyle.Count > 0; i++)
            {
                Vector2Int coord = restyle.Dequeue();
                if (!dirty.Contains(coord) && views.TryGetValue(coord, out ChunkView view)) Rebuild(coord, view);
            }
            dirty.Clear();

            for (int i = 0; i < waterPerFrame && flowing.Count > 0; i++)
            {
                Vector2Int coord = flowing.Dequeue();
                if (!views.TryGetValue(coord, out ChunkView view)) continue;
                ChunkMesher.BuildWater(World, Looks, coord, waterData);
                ShowPart(waterData, ref view.Water, "Water", view.Land.transform, water);
            }
            for (int i = 0; i < plantsPerFrame && growing.Count > 0; i++)
            {
                Vector2Int coord = growing.Dequeue();
                if (views.TryGetValue(coord, out ChunkView view)) ShowPlants(coord, view);
            }

            // Follows the slider, also while the game is paused.
            SetViewRadius(FogSetting.ChunksFor(FogSetting.End));
            Vector2Int center = ViewerChunk();
            Load(center);
            Unload(center);
            ShowDeep(center);
        }

        void ShowDeep(Vector2Int center)
        {
            bool below = viewer.position.y < ChunkMesher.DeepTop + DeepMargin;
            foreach (KeyValuePair<Vector2Int, ChunkView> view in views)
            {
                GameObject deep = view.Value.Deep.gameObject;
                bool show = below || (view.Key - center).sqrMagnitude <= DeepRadius * DeepRadius;
                if (deep.activeSelf != show) deep.SetActive(show);
            }
        }

        /// <summary>Finds the place with lava nearest to a point. Returns false if there is none that close.</summary>
        public bool TryFindLava(Vector3 point, float distance, out Vector3 nearest)
        {
            nearest = default;
            Vector3Int block = Vector3Int.FloorToInt(point);
            Vector2Int center = VoxelWorld.ChunkOf(block.x, block.z);
            int reach = Mathf.CeilToInt(distance / Chunk.Size);
            float closest = distance * distance;
            for (int z = -reach; z <= reach; z++)
            for (int x = -reach; x <= reach; x++)
            {
                if (!views.TryGetValue(center + new Vector2Int(x, z), out ChunkView view)) continue;
                foreach (Vector3 spot in view.Glow)
                {
                    float away = (spot - point).sqrMagnitude;
                    if (away >= closest) continue;
                    closest = away;
                    nearest = spot;
                }
            }
            return closest < distance * distance;
        }

        Vector2Int ViewerChunk()
        {
            Vector3Int position = Vector3Int.FloorToInt(viewer.position);
            return VoxelWorld.ChunkOf(position.x, position.z);
        }

        void Load(Vector2Int center)
        {
            workers.Collect(made);
            foreach ((Vector2Int coord, Chunk chunk) in made)
            {
                if (chunk != null) World.Supply(coord, chunk);
                else World.GetChunk(coord);
            }

            int budget = chunksPerFrame;
            foreach (Vector2Int offset in loadOrder)
            {
                Vector2Int coord = center + offset;
                if (views.ContainsKey(coord) || !HasLand(coord)) continue;
                views.Add(coord, CreateView(coord));
                if (--budget == 0) return;
            }
        }

        /// <summary>How many chunks away land is kept in memory.</summary>
        int KeptRadius()
        {
            // Light comes from the chunks around the ones in view. The rest is slack, so nothing is made twice on the way.
            int seen = viewRadius + 4;
            // Animals walk about farther away than a short fog reaches, and look ahead.
            int walked = Mathf.CeilToInt(Animals.GoneDistance / Chunk.Size) + 3;
            return Mathf.Max(seen, walked);
        }

        /// <summary>
        /// True if a chunk can be shown without generating land first. That takes the chunks around it too, because
        /// light shines in from there. Whatever is missing gets made in the background.
        /// </summary>
        bool HasLand(Vector2Int coord)
        {
            bool ready = true;
            for (int z = -1; z <= 1; z++)
            for (int x = -1; x <= 1; x++)
            {
                Vector2Int part = coord + new Vector2Int(x, z);
                if (World.IsLoaded(part) || saved.Contains(part)) continue;
                if (!workers.IsMaking(part))
                {
                    if (workers.IsBusy) return false;
                    if (fitsSave && Folder.HasChunk(part))
                    {
                        saved.Add(part);
                        continue;
                    }
                    workers.Request(part);
                }
                ready = false;
            }
            return ready;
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

            // One that is being made right now would come back without the changes that are in the save.
            World.Forget(center, KeptRadius(), workers.IsMaking);
        }

        ChunkView CreateView(Vector2Int coord)
        {
            var view = new ChunkView { Land = CreatePart($"Chunk {coord.x},{coord.y}", transform, material) };
            view.Land.transform.localPosition = new Vector3(coord.x * Chunk.Size, 0f, coord.y * Chunk.Size);
            view.Deep = CreatePart("Deep", view.Land.transform, material);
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
            if (view.Plants != null) Destroy(view.Plants.sharedMesh);
            if (view.Glass != null) Destroy(view.Glass.sharedMesh);
            if (view.Deep != null) Destroy(view.Deep.sharedMesh);
            if (view.Lava != null) Destroy(view.Lava.sharedMesh);
        }

        void Rebuild(Vector2Int coord, ChunkView view)
        {
            ChunkMesher.Build(World, Looks, coord, meshData, waterData, lavaData, deepData);
            meshData.CopyTo(view.Land.sharedMesh);
            deepData.CopyTo(view.Deep.sharedMesh);
            ShowPart(waterData, ref view.Water, "Water", view.Land.transform, water);
            ShowPart(lavaData, ref view.Lava, "Lava", view.Deep.transform, lava);
            ShowPlants(coord, view);
            ChunkMesher.BuildGlass(World, Looks, coord, glassData);
            ShowPart(glassData, ref view.Glass, "Glass", view.Land.transform, plants);

            Underground.FindGlow(lavaData, view.Glow);
            Vector3 corner = view.Land.transform.position;
            for (int i = 0; i < view.Glow.Count; i++) view.Glow[i] += corner;
        }

        void ShowPlants(Vector2Int coord, ChunkView view)
        {
            ChunkMesher.BuildPlants(World, Looks, coord, plantData);
            ShowPart(plantData, ref view.Plants, "Plants", view.Land.transform, plants);
        }

        /// <summary>Shows a mesh that most chunks don't need. The part for it is made the first time there is something in it.</summary>
        static void ShowPart(MeshData data, ref MeshFilter part, string label, Transform parent, Material look)
        {
            if (part == null)
            {
                if (data.Vertices.Count == 0) return;
                part = CreatePart(label, parent, look);
                part.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            data.CopyTo(part.sharedMesh);
        }

        /// <summary>Rebuilds a chunk in one of the next frames.</summary>
        void Restyle(Vector2Int coord)
        {
            if (views.ContainsKey(coord) && !restyle.Contains(coord)) restyle.Enqueue(coord);
        }

        /// <summary>Redraws the water of a chunk in one of the next frames.</summary>
        void Flow(Vector2Int coord)
        {
            if (views.ContainsKey(coord) && !flowing.Contains(coord)) flowing.Enqueue(coord);
        }

        /// <summary>Redraws the plants of a chunk in one of the next frames.</summary>
        void Grow(Vector2Int coord)
        {
            if (views.ContainsKey(coord) && !growing.Contains(coord)) growing.Enqueue(coord);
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
