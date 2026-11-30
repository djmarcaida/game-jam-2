using UnityEngine;

namespace KnownIssues.Core
{
    /// <summary>
    /// First-person controller. Knobs change its public properties; bots find the player through
    /// <see cref="Active"/>. Looking stops while the Settings menu is open, but walking does not,
    /// because the menu never pauses the game.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerMotor : MonoBehaviour
    {
        /// <summary>The player in the scene, or null if there is none.</summary>
        public static PlayerMotor Active { get; private set; }

        [SerializeField] Camera playerCamera;
        [SerializeField, Min(0f)] float moveSpeed = 5f;
        [SerializeField, Min(0f)] float jumpHeight = 1.2f;
        [SerializeField] float gravity = -20f;
        [SerializeField, Min(0f)] float gravityScale = 1f;
        [SerializeField, Min(0f)] float lookSensitivity = 0.1f;
        [SerializeField, Range(10f, 89f)] float maxPitch = 85f;

        CharacterController controller;
        float verticalVelocity;
        float pitch;
        bool menuOpen;
        bool realPaused;
        float defaultMoveSpeed;
        float defaultJumpHeight;
        float defaultGravityScale;
        float defaultFieldOfView;

        public Camera Camera => playerCamera;
        public bool IsGrounded => controller.isGrounded;

        public float MoveSpeed
        {
            get => moveSpeed;
            set => moveSpeed = Mathf.Max(0f, value);
        }

        public float JumpHeight
        {
            get => jumpHeight;
            set => jumpHeight = Mathf.Max(0f, value);
        }

        public float GravityScale
        {
            get => gravityScale;
            set => gravityScale = Mathf.Max(0f, value);
        }

        public float FieldOfView
        {
            get => playerCamera.fieldOfView;
            set => playerCamera.fieldOfView = Mathf.Clamp(value, 30f, 120f);
        }

        /// <summary>Pushes the player upward, for vents and launch pads. Never slows an upward jump.</summary>
        public void Launch(float upwardSpeed)
        {
            verticalVelocity = Mathf.Max(verticalVelocity, upwardSpeed);
        }

        /// <summary>Moves the player instantly, keeping only the yaw of the rotation.</summary>
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
            controller.enabled = true;
            verticalVelocity = 0f;
            pitch = 0f;
            ApplyPitch();
        }

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (playerCamera == null)
            {
                playerCamera = GetComponentInChildren<Camera>();
            }

            if (playerCamera == null)
            {
                Debug.LogError($"{name}: PlayerMotor needs a child Camera.", this);
                enabled = false;
                return;
            }

            defaultMoveSpeed = moveSpeed;
            defaultJumpHeight = jumpHeight;
            defaultGravityScale = gravityScale;
            defaultFieldOfView = playerCamera.fieldOfView;
            Active = this;
        }

        /// <summary>Restores player movement/camera properties before a newly entered room applies its own knobs.</summary>
        internal void ResetKnobsToDefaults()
        {
            moveSpeed = defaultMoveSpeed;
            jumpHeight = defaultJumpHeight;
            gravityScale = defaultGravityScale;
            if (playerCamera != null)
            {
                playerCamera.fieldOfView = defaultFieldOfView;
            }
        }

        void OnEnable()
        {
            realPaused = PauseService.IsPaused;
            GameEvents.SettingsMenuToggled += OnSettingsMenuToggled;
            GameEvents.RealPauseChanged += OnRealPauseChanged;
            RefreshCursorLock();
        }

        void OnDisable()
        {
            GameEvents.SettingsMenuToggled -= OnSettingsMenuToggled;
            GameEvents.RealPauseChanged -= OnRealPauseChanged;
        }

        void OnDestroy()
        {
            if (Active == this)
            {
                Active = null;
            }
        }

        void Update()
        {
            if (PauseService.IsPaused)
            {
                return;
            }

            if (!menuOpen)
            {
                Look();
            }

            Move(Time.deltaTime);
        }

        void Look()
        {
            Vector2 delta = GameInput.Look.ReadValue<Vector2>() * lookSensitivity;
            transform.Rotate(0f, delta.x, 0f);
            pitch = Mathf.Clamp(pitch - delta.y, -maxPitch, maxPitch);
            ApplyPitch();
        }

        void Move(float deltaTime)
        {
            Vector2 input = Vector2.ClampMagnitude(GameInput.Move.ReadValue<Vector2>(), 1f);
            Vector3 horizontal = (transform.right * input.x + transform.forward * input.y) * moveSpeed;
            float scaledGravity = gravity * gravityScale;

            if (controller.isGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = -2f;
            }

            if (controller.isGrounded && GameInput.Jump.WasPressedThisFrame())
            {
                verticalVelocity = Mathf.Sqrt(2f * jumpHeight * Mathf.Max(0f, -scaledGravity));
            }

            verticalVelocity += scaledGravity * deltaTime;
            controller.Move((horizontal + Vector3.up * verticalVelocity) * deltaTime);
        }

        void ApplyPitch()
        {
            playerCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        void OnSettingsMenuToggled(bool open)
        {
            menuOpen = open;
            RefreshCursorLock();
        }

        void OnRealPauseChanged(bool paused)
        {
            realPaused = paused;
            RefreshCursorLock();
        }

        void RefreshCursorLock()
        {
            SetCursorLocked(!menuOpen && !realPaused);
        }

        static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        internal void ConfigureCamera(Camera newCamera) => playerCamera = newCamera;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() => Active = null;
    }
}
