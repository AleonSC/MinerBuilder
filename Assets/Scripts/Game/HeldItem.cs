using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Shows what the player holds, or their bare arm, in the corner of the view and swings it when they use it.</summary>
    public sealed class HeldItem : MonoBehaviour
    {
        // Close to the eye and small, so it rarely pokes into walls.
        static readonly Vector3 Place = new Vector3(0.22f, -0.15f, 0.33f);
        const float BlockSize = 0.12f;
        const float PictureSize = 0.21f;
        // Where a hand would hold it, from the middle of the item. Swings turn around this.
        static readonly Vector3 Grip = new Vector3(0.03f, -0.08f, -0.07f);
        // The arm comes in from the bottom right corner and turns around the elbow.
        static readonly Vector3 ArmPlace = new Vector3(0.28f, -0.29f, 0.3f);
        static readonly Vector3 Elbow = new Vector3(0.1f, -0.15f, -0.25f);
        static readonly Vector3 ArmTurn = new Vector3(58f, -24f, 0f);
        const float ArmSize = 0.6f;
        // The hand already moves with the head, and swings this much further.
        const float ExtraBob = 0.3f;

        [SerializeField] WorldView worldView;
        [SerializeField] PlayerController player;
        [SerializeField] BlockInteractor interactor;
        [SerializeField] Transform head;

        readonly MeshData meshData = new MeshData();
        readonly Swing swing = new Swing();
        Transform hand;
        Mesh mesh;
        MeshData shown;
        Color32 light;
        bool bare;
        // Goes from 0 to 1.
        float raised;

        /// <summary>Raised when a swing lands, whether or not it hit anything.</summary>
        public event System.Action Struck;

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

        void OnSwung() => swing.Jab();

        void Update()
        {
            if (player.Paused) return;
            ShowHeld();
            Move(Time.deltaTime);
        }

        void ShowHeld()
        {
            ItemStack held = interactor.Inventory[interactor.SelectedSlot];
            MeshData model = held.IsEmpty ? worldView.Models.Arm
                : worldView.Models.Get(held.Id, worldView.Looks.Resolve(held.Id, interactor.GetPlacingLook(held.Id)));
            Color32 now = worldView.LightOn(head.position, held.Id);
            if (model == shown && now.Equals(light)) return;
            if (model != shown) raised = 0f;
            shown = model;
            light = now;
            bare = held.IsEmpty;
            swing.Motion = bare ? Swing.Punch : Swing.Chop;
            meshData.Clear();
            meshData.Light = light;
            if (bare) meshData.Append(model, Vector3.zero, ArmSize);
            // Seen from behind, so the head of a tool points forward and to the left.
            else if (Blocks.Get(held.Id).IsPicture) meshData.Append(model, Vector3.zero, PictureSize, -110f);
            else meshData.Append(model, Vector3.zero, BlockSize, 35f);
            meshData.CopyTo(mesh);
        }

        void Move(float seconds)
        {
            if (swing.Tick(seconds, interactor.IsMining)) Struck?.Invoke();
            raised = Mathf.MoveTowards(raised, 1f, seconds * 6f);

            Swing.Pose pose = swing.Current;
            Quaternion turn = Quaternion.Euler(pose.Turn);
            Vector3 pivot = bare ? Elbow : Grip;
            hand.localPosition = (bare ? ArmPlace : Place) + pose.Offset + pivot - turn * pivot + Vector3.down * (0.15f * (1f - raised))
                + (Vector3)player.Bob * ExtraBob;
            hand.localRotation = bare ? turn * Quaternion.Euler(ArmTurn) : turn;
        }
    }
}
