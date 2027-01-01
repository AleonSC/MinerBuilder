using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Shows what the player holds in the corner of the view and swings it when they use it.</summary>
    public sealed class HeldItem : MonoBehaviour
    {
        // Close to the eye and small, so it rarely pokes into walls.
        static readonly Vector3 Place = new Vector3(0.22f, -0.15f, 0.33f);
        const float BlockSize = 0.12f;
        const float PictureSize = 0.21f;
        const float SwingsPerSecond = 3.5f;
        const float SwingAngle = 40f;

        [SerializeField] WorldView worldView;
        [SerializeField] PlayerController player;
        [SerializeField] BlockInteractor interactor;
        [SerializeField] Transform head;

        readonly MeshData meshData = new MeshData();
        Transform hand;
        Mesh mesh;
        MeshData shown;
        // Both go from 0 to 1.
        float swing, raised;
        bool swinging;

        void Start()
        {
            hand = new GameObject("Hand").transform;
            hand.SetParent(head, false);
            mesh = new Mesh { name = "Held Item" };
            hand.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var handRenderer = hand.gameObject.AddComponent<MeshRenderer>();
            handRenderer.sharedMaterial = worldView.BlockMaterial;
            handRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            interactor.Swung += OnSwung;
        }

        void OnDestroy()
        {
            interactor.Swung -= OnSwung;
            Destroy(mesh);
        }

        void OnSwung() => swinging = true;

        void Update()
        {
            if (player.Paused) return;
            ShowHeld();
            Swing(Time.deltaTime);
        }

        void ShowHeld()
        {
            ItemStack held = interactor.Inventory[interactor.SelectedSlot];
            MeshData model = held.IsEmpty ? null
                : worldView.Models.Get(held.Id, worldView.Looks.Resolve(held.Id, interactor.GetPlacingLook(held.Id)));
            if (model == shown) return;
            shown = model;
            raised = 0f;
            meshData.Clear();
            // Seen from behind, so the head of a tool points forward and to the left.
            if (model != null && Blocks.Get(held.Id).IsPicture) meshData.Append(model, Vector3.zero, PictureSize, -110f);
            else if (model != null) meshData.Append(model, Vector3.zero, BlockSize, 35f);
            meshData.CopyTo(mesh);
        }

        void Swing(float seconds)
        {
            if (interactor.IsMining) swinging = true;
            float before = swing;
            if (swinging) swing += seconds * SwingsPerSecond;
            // The tool reaches the block halfway through.
            if (before < 0.5f && swing >= 0.5f && interactor.MiningProgress > 0f && interactor.TryGetTarget(out VoxelHit hit))
                Sounds.PlayAt($"{Blocks.Get(hit.Id).Sound}_hit", hit.Block + Vector3.one * 0.5f);
            if (swing >= 1f)
            {
                swing = 0f;
                swinging = false;
            }
            raised = Mathf.MoveTowards(raised, 1f, seconds * 6f);

            float reach = Mathf.Sin(swing * Mathf.PI);
            hand.localPosition = Place + new Vector3(-0.05f * reach, 0.03f * reach - 0.15f * (1f - raised), 0.05f * reach);
            hand.localRotation = Quaternion.Euler(reach * SwingAngle, 0f, 0f);
        }
    }
}
