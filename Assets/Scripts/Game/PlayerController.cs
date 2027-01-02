using UnityEngine;
using UnityEngine.InputSystem;

namespace MinerBuilder
{
    /// <summary>First-person walking, jumping, swimming and looking. The transform sits at the player's feet.</summary>
    [DefaultExecutionOrder(-50)]
    public sealed class PlayerController : MonoBehaviour
    {
        const int LavaDamage = 2;
        const float PushFade = 20f;
        static readonly Vector3 Size = new Vector3(0.6f, 1.8f, 0.6f);

        [SerializeField] WorldView worldView;
        [SerializeField] Transform head;
        [SerializeField] float walkSpeed = 4.5f;
        [SerializeField] float sprintSpeed = 7f;
        [SerializeField] float jumpSpeed = 8.5f;
        [SerializeField] float gravity = 28f;
        [SerializeField, Tooltip("Walks up anything this high without a jump.")] float stepHeight = 0.55f;
        [SerializeField] float mouseSensitivity = 0.1f;

        float yaw, pitch, fallSpeed;
        Vector3 headRest, start, pushed;
        float headDrop;
        int controlFrame;
        bool grounded, pushing;
        readonly Stride stride = new Stride();
        AirView air;

        /// <summary>Raised with the speed of the fall when the player comes down.</summary>
        public event System.Action<float> Landed;

        /// <summary>Raised when a foot comes down while walking.</summary>
        public event System.Action Stepped;

        public Health Health { get; } = new Health();

        /// <summary>True while standing or walking on something.</summary>
        public bool Grounded => grounded;

        /// <summary>How far walking moves the view from where it rests: to the right, and up. Zero if that is turned off.</summary>
        public Vector2 Bob => BobSetting.On ? stride.Bob : Vector2.zero;

        /// <summary>False while the mouse is free, for example after pressing Escape.</summary>
        public bool HasControl { get; private set; }

        /// <summary>True while a menu has the mouse.</summary>
        public bool InMenu { get; private set; }

        /// <summary>True while the pause screen is up.</summary>
        public bool Paused => !HasControl && !InMenu;

        /// <summary>The space the player's body takes up.</summary>
        public Bounds Body => new Bounds(transform.position + Vector3.up * (Size.y / 2f), Size);

        void Start()
        {
            headRest = head.localPosition;
            air = new AirView(head.GetComponent<Camera>());
            start = transform.position;
            Health.Died += StartOver;
            WorldState state = worldView.State;
            if (state.HasPlayer)
            {
                transform.position = state.Position;
                yaw = state.Yaw;
                pitch = state.Pitch;
                Health.Reset(state.Health);
                Look(Vector2.zero);
            }
            // Also covers a saved spot that has since been filled in.
            if (!state.HasPlayer || !VoxelPhysics.IsFree(worldView.World, Body)) MoveToSurface();
            SetControl(true);
        }

        /// <summary>Brings the player back to where the world began, with everything they carry.</summary>
        void StartOver()
        {
            transform.position = start;
            MoveToSurface();
            pushed = Vector3.zero;
            fallSpeed = 0f;
            Health.Reset();
        }

        /// <summary>Throws the player back, for example after a hit.</summary>
        public void Push(Vector3 velocity)
        {
            velocity.y = 0f;
            pushed = velocity;
            if (grounded) fallSpeed = jumpSpeed * 0.5f;
        }

        void MoveToSurface()
        {
            Vector3Int spot = Vector3Int.FloorToInt(transform.position);
            transform.position = new Vector3(spot.x + 0.5f, worldView.World.SurfaceY(spot.x, spot.z) + 0.01f, spot.z + 0.5f);
        }

        public void SaveTo(WorldState state)
        {
            state.HasPlayer = true;
            state.Position = transform.position;
            state.Yaw = yaw;
            state.Pitch = pitch;
            state.Health = Health.Now;
        }

        /// <summary>Goes back to playing after a pause.</summary>
        public void Resume() => SetControl(true);

        public void SetMenuOpen(bool open)
        {
            InMenu = open;
            SetControl(!open);
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) SetControl(false);
        }

        void Update()
        {
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keyboard == null || mouse == null) return;

            // Ignore input on the frame control comes back: the mouse can jump when it locks, and the
            // Escape that closed a menu must not pause the game as well.
            bool active = HasControl && Time.frameCount > controlFrame;
            if (active && keyboard.escapeKey.wasPressedThisFrame)
            {
                SetControl(false);
                active = false;
            }
            // Nothing moves while the game is paused, not even a fall.
            if (!Paused)
            {
                if (active) Look(mouse.delta.ReadValue());
                Walk(active ? keyboard : null);
                Health.Tick(Time.deltaTime);
            }
            // Also while paused, so the fog follows its slider.
            air.Show(worldView.World, head.position, Time.unscaledDeltaTime);
        }

        void SetControl(bool value)
        {
            HasControl = value;
            controlFrame = Time.frameCount;
            Cursor.lockState = value ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !value;
        }

        void Look(Vector2 delta)
        {
            yaw += delta.x * mouseSensitivity;
            pitch = Mathf.Clamp(pitch - delta.y * mouseSensitivity, -89f, 89f);
            transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            head.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        void Walk(Keyboard keyboard)
        {
            // A long hitch must not turn into one huge step.
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            Vector3 velocity = Vector3.zero;
            float lava = VoxelPhysics.LavaDepth(worldView.World, Body);
            float depth = Mathf.Max(lava, VoxelPhysics.WaterDepth(worldView.World, Body));
            bool swimming = Swimming.IsSwimming(depth);
            bool up = keyboard != null && keyboard.spaceKey.isPressed;

            if (keyboard != null)
            {
                float side = Axis(keyboard.dKey.isPressed, keyboard.aKey.isPressed);
                float forward = Axis(keyboard.wKey.isPressed, keyboard.sKey.isPressed);
                float speed = keyboard.leftShiftKey.isPressed ? sprintSpeed : walkSpeed;
                if (swimming) speed *= Swimming.Slowdown;
                if (lava > 0f) speed *= Swimming.LavaSlowdown;
                velocity = transform.rotation * Vector3.ClampMagnitude(new Vector3(side, 0f, forward), 1f) * speed;
            }

            bool jumping = up && Swimming.CanJump(depth, grounded, pushing);
            if (jumping) fallSpeed = jumpSpeed;
            if (!swimming) fallSpeed -= gravity * dt;
            else if (!jumping)
                fallSpeed = Swimming.Rise(fallSpeed, depth, up, keyboard != null && keyboard.leftCtrlKey.isPressed, gravity, dt);
            velocity += pushed;
            pushed = Vector3.MoveTowards(pushed, Vector3.zero, PushFade * dt);
            velocity.y = fallSpeed;

            Vector3 wanted = velocity * dt;
            Vector3 motion = wanted;
            Bounds moved = VoxelPhysics.MoveWithSteps(worldView.World, Body, ref motion, grounded ? stepHeight : 0f);
            transform.position = moved.center - Vector3.up * (Size.y / 2f);

            pushing = motion.x != wanted.x || motion.z != wanted.z;
            bool blocked = motion.y != wanted.y;
            bool landed = !grounded && blocked && wanted.y < 0f;
            grounded = blocked && wanted.y < 0f;
            if (landed) Landed?.Invoke(-fallSpeed);
            if (blocked) fallSpeed = 0f;
            if (stride.Tick(new Vector2(motion.x, motion.z).magnitude, grounded, dt)) Stepped?.Invoke();

            // The body goes up a step at once, so let the camera catch up smoothly.
            if (motion.y > 0f && wanted.y < 0f) headDrop += motion.y;
            headDrop = Mathf.MoveTowards(headDrop, 0f, Mathf.Max(headDrop * 12f, 0.5f) * dt);
            head.localPosition = headRest + Vector3.down * headDrop + (Vector3)Bob;
            if (lava > 0f) Health.Take(LavaDamage);
        }

        static float Axis(bool positive, bool negative) => (positive ? 1f : 0f) - (negative ? 1f : 0f);
    }
}
