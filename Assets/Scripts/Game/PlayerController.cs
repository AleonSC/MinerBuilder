using UnityEngine;
using UnityEngine.InputSystem;

namespace MinerBuilder
{
    /// <summary>First-person walking, jumping and looking. The transform sits at the player's feet.</summary>
    [DefaultExecutionOrder(-50)]
    public sealed class PlayerController : MonoBehaviour
    {
        static readonly Vector3 Size = new Vector3(0.6f, 1.8f, 0.6f);

        [SerializeField] WorldView worldView;
        [SerializeField] Transform head;
        [SerializeField] float walkSpeed = 4.5f;
        [SerializeField] float sprintSpeed = 7f;
        [SerializeField] float jumpSpeed = 8.5f;
        [SerializeField] float gravity = 28f;
        [SerializeField] float mouseSensitivity = 0.1f;

        float yaw, pitch, fallSpeed;
        bool grounded;

        /// <summary>False while the mouse is free, for example after pressing Escape.</summary>
        public bool HasControl { get; private set; }

        /// <summary>True while a menu has the mouse.</summary>
        public bool InMenu { get; private set; }

        /// <summary>The space the player's body takes up.</summary>
        public Bounds Body => new Bounds(transform.position + Vector3.up * (Size.y / 2f), Size);

        void Start()
        {
            Vector3Int spawn = Vector3Int.FloorToInt(transform.position);
            transform.position = new Vector3(spawn.x + 0.5f, worldView.World.SurfaceY(spawn.x, spawn.z) + 0.01f, spawn.z + 0.5f);
            SetControl(true);
        }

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

            // The mouse can jump when it locks, so ignore input on the frame control comes back.
            bool hadControl = HasControl;
            if (!InMenu)
            {
                if (keyboard.escapeKey.wasPressedThisFrame) SetControl(false);
                else if (!HasControl && mouse.leftButton.wasPressedThisFrame) SetControl(true);
            }

            bool active = hadControl && HasControl;
            if (active) Look(mouse.delta.ReadValue());
            Walk(active ? keyboard : null);
        }

        void SetControl(bool value)
        {
            HasControl = value;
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

            if (keyboard != null)
            {
                float side = Axis(keyboard.dKey.isPressed, keyboard.aKey.isPressed);
                float forward = Axis(keyboard.wKey.isPressed, keyboard.sKey.isPressed);
                float speed = keyboard.leftShiftKey.isPressed ? sprintSpeed : walkSpeed;
                velocity = transform.rotation * Vector3.ClampMagnitude(new Vector3(side, 0f, forward), 1f) * speed;
                if (grounded && keyboard.spaceKey.isPressed) fallSpeed = jumpSpeed;
            }

            fallSpeed -= gravity * dt;
            velocity.y = fallSpeed;

            Vector3 wanted = velocity * dt;
            Vector3 motion = wanted;
            Bounds moved = VoxelPhysics.Move(worldView.World, Body, ref motion);
            transform.position = moved.center - Vector3.up * (Size.y / 2f);

            bool blocked = motion.y != wanted.y;
            grounded = blocked && wanted.y < 0f;
            if (blocked) fallSpeed = 0f;
        }

        static float Axis(bool positive, bool negative) => (positive ? 1f : 0f) - (negative ? 1f : 0f);
    }
}
