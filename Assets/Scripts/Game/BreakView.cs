using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Shows a block breaking: cracks that spread while it is mined and chips that fly off.</summary>
    public sealed class BreakView : MonoBehaviour
    {
        const int Stages = 12;
        const int MostChips = 300;
        const int ChipsWhenBroken = 28;
        const int ChipsPerHit = 5;
        const float Gravity = 14f;

        struct Chip
        {
            public Vector3 Position, Velocity;
            public float Size, Left;
            public BlockLook Look;
            public int Part;
        }

        [SerializeField] WorldView worldView;
        [SerializeField] PlayerController player;
        [SerializeField] BlockInteractor interactor;
        [SerializeField] HeldItem heldItem;
        [SerializeField] Material crackMaterial;

        readonly List<Chip> chips = new List<Chip>();
        readonly System.Random random = new System.Random();
        readonly MeshData crackData = new MeshData();
        GameObject cracks;
        Mesh crackMesh;
        LooseMesh chipMesh;
        Vector3Int crackedBlock;
        int crackStage;

        void Start()
        {
            crackMesh = new Mesh { name = "Cracks" };
            cracks = new GameObject("Cracks");
            cracks.transform.SetParent(transform, false);
            cracks.AddComponent<MeshFilter>().sharedMesh = crackMesh;
            var crackRenderer = cracks.AddComponent<MeshRenderer>();
            crackRenderer.sharedMaterial = crackMaterial;
            crackRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            chipMesh = new LooseMesh("Chips", transform, worldView.BlockMaterial);
            interactor.BlockBroken += OnBlockBroken;
            heldItem.Struck += OnStruck;
        }

        void OnDestroy()
        {
            interactor.BlockBroken -= OnBlockBroken;
            heldItem.Struck -= OnStruck;
            Destroy(crackMesh);
            chipMesh.Destroy();
        }

        void Update()
        {
            if (player.Paused) return;
            float seconds = Mathf.Min(Time.deltaTime, 0.1f);
            bool mining = interactor.TryGetTarget(out VoxelHit hit) && interactor.MiningProgress > 0f && !Blocks.Get(hit.Id).IsPlant;
            ShowCracks(mining ? Mathf.CeilToInt(interactor.MiningProgress * Stages) : 0, hit.Block);
            MoveChips(seconds);
        }

        void ShowCracks(int stage, Vector3Int block)
        {
            cracks.SetActive(stage > 0);
            if (stage == crackStage && block == crackedBlock) return;
            crackStage = stage;
            crackedBlock = block;
            if (stage == 0) return;

            crackData.Clear();
            Cracks.Add(crackData, worldView.World.GetShape(block), Cracks.Count * stage / Stages);
            crackData.CopyTo(crackMesh);
            cracks.transform.localPosition = block;
        }

        /// <summary>Plays the hit and throws chips off the spot being mined each time the held item hits it.</summary>
        void OnStruck()
        {
            if (!interactor.TryGetTarget(out VoxelHit hit) || interactor.MiningProgress <= 0f) return;
            Sounds.PlayAt($"{Blocks.Get(hit.Id).Sound}_hit", hit.Block + Vector3.one * 0.5f);
            Vector3 normal = hit.Normal;
            Vector3 spot = (hit.Voxel + Vector3.one * 0.5f + normal * 1.5f) / CarvedBlock.Size;
            BlockLook look = worldView.Looks.Resolve(hit.Id, hit.Look);
            for (int i = 0; i < ChipsPerHit; i++)
                AddChip(spot, normal * 1.5f + new Vector3(Spread(), 1f + Spread(), Spread()), look);
        }

        void OnBlockBroken(VoxelHit hit)
        {
            BlockLook look = worldView.Looks.Resolve(hit.Id, hit.Look);
            for (int i = 0; i < ChipsWhenBroken; i++)
            {
                var offset = new Vector3(Spread(), Spread(), Spread());
                AddChip(hit.Block + Vector3.one * 0.5f + offset * 0.42f, offset * 2.2f + Vector3.up * 1.5f, look);
            }
        }

        void AddChip(Vector3 position, Vector3 velocity, BlockLook look)
        {
            if (chips.Count >= MostChips) return;
            chips.Add(new Chip
            {
                Position = position,
                Velocity = velocity,
                Size = 0.05f + 0.05f * (float)random.NextDouble(),
                Left = 0.4f + 0.5f * (float)random.NextDouble(),
                Look = look,
                Part = random.Next(16),
            });
        }

        /// <summary>A random number from -1 to 1.</summary>
        float Spread() => (float)random.NextDouble() * 2f - 1f;

        void MoveChips(float seconds)
        {
            chipMesh.Begin(player.transform.position);
            for (int i = chips.Count - 1; i >= 0; i--)
            {
                Chip chip = chips[i];
                chip.Left -= seconds;
                if (chip.Left <= 0f)
                {
                    chips.RemoveAt(i);
                    continue;
                }

                chip.Velocity.y -= Gravity * seconds;
                Vector3 next = chip.Position + chip.Velocity * seconds;
                Vector3Int cell = Vector3Int.FloorToInt(next);
                if (worldView.World.IsSolid(cell.x, cell.y, cell.z)) chip.Velocity = Vector3.zero;
                else chip.Position = next;
                chips[i] = chip;
                // They shrink away at the end instead of vanishing.
                float size = chip.Size * Mathf.Min(1f, chip.Left * 5f);
                chipMesh.Data.Light = worldView.LightOn(chip.Position);
                ChunkMesher.AddChip(chipMesh.Data, chip.Position - chipMesh.Origin, size, chip.Look, chip.Part);
            }
            chipMesh.End();
        }
    }
}
