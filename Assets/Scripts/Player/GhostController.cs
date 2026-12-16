using UnityEngine;
using UnityEngine.InputSystem;

namespace WorldBeneathTheMoss
{
    /// <summary>
    /// Third-person controller for the ghost: camera-relative WASD movement, jump with
    /// coyote time / buffering / variable height, optional ghostly float, and respawn
    /// when falling off the islands.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class GhostController : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Movement is relative to this camera. Leave empty to use Camera.main.")]
        public Transform cameraTransform;
        [Tooltip("Optional. If assigned, the parameters below are sent to it.")]
        public Animator animator;

        [Header("Input - Keyboard")]
        public Key forwardKey = Key.W;
        public Key backKey = Key.S;
        public Key leftKey = Key.A;
        public Key rightKey = Key.D;
        public Key jumpKey = Key.Space;
        public Key sprintKey = Key.LeftShift;

        [Header("Input - Gamepad")]
        public bool enableGamepad = true;
        [Range(0f, 0.5f)] public float stickDeadZone = 0.15f;

        [Header("Movement")]
        [Tooltip("Walking speed in units per second.")]
        public float moveSpeed = 4f;
        public bool allowSprint = true;
        public float sprintSpeed = 6.5f;
        [Tooltip("How fast the ghost reaches full speed.")]
        public float acceleration = 30f;
        [Tooltip("How fast the ghost stops when there is no input.")]
        public float deceleration = 40f;
        [Tooltip("Multiplier for acceleration while in the air.")]
        [Range(0f, 1f)] public float airControl = 0.6f;

        [Header("Rotation")]
        public bool rotateTowardsMovement = true;
        [Tooltip("Degrees per second.")]
        public float rotationSpeed = 720f;

        [Header("Jump")]
        [Tooltip("Jump apex height in units.")]
        public float jumpHeight = 1.4f;
        [Tooltip("Can still jump this long after walking off a ledge.")]
        public float coyoteTime = 0.12f;
        [Tooltip("A jump pressed this long before landing still triggers.")]
        public float jumpBufferTime = 0.12f;
        [Tooltip("Gravity multiplier when the jump key is released early (shorter hop).")]
        public float lowJumpMultiplier = 2f;

        [Header("Gravity")]
        public float gravity = -25f;
        [Tooltip("Extra gravity while falling, for snappier jumps.")]
        public float fallGravityMultiplier = 1.6f;
        public float maxFallSpeed = 30f;
        [Tooltip("Small downward force that keeps the controller glued to slopes.")]
        public float groundStickForce = 2f;

        [Header("Ghost Float")]
        [Tooltip("Holding jump while falling makes the ghost drift down slowly.")]
        public bool enableFloat = true;
        public float floatFallSpeed = 1.8f;

        [Header("Respawn")]
        public bool enableRespawn = true;
        [Tooltip("Below this world height the ghost respawns at the last safe ground.")]
        public float killHeight = -30f;
        [Tooltip("Seconds grounded before a position counts as safe. Spinning rocks never count.")]
        public float safeGroundTime = 0.25f;

        [Header("Animator Parameters (optional)")]
        public string speedParam = "Speed";
        public string groundedParam = "Grounded";
        public string verticalSpeedParam = "VerticalSpeed";
        public string jumpTrigger = "Jump";

        public Vector3 Velocity => new Vector3(_horizontalVelocity.x, _verticalVelocity, _horizontalVelocity.z);
        public bool IsGrounded { get; private set; }
        public bool IsFloating { get; private set; }

        /// <summary>Fired on the frame the ghost leaves the ground with a jump.</summary>
        public event System.Action Jumped;
        /// <summary>Fired on the frame the ghost touches the ground again; the argument is the fall speed (units/s).</summary>
        public event System.Action<float> Landed;

        CharacterController _controller;
        Vector3 _horizontalVelocity;
        float _verticalVelocity;
        float _lastGroundedTime = -999f;
        float _lastJumpPressedTime = -999f;
        float _groundedTimer;
        bool _isJumping;
        Vector3 _lastSafePosition;
        FloatingMotion _platform;
        Transform _platformPart;

        int _speedHash, _groundedHash, _vSpeedHash, _jumpHash;
        bool _hasSpeed, _hasGrounded, _hasVSpeed, _hasJump;

        void Awake()
        {
            _controller = GetComponent<CharacterController>();
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
            _lastSafePosition = transform.position;
            CacheAnimatorParams();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            // while paused / reading, no control: the ghost slows to a stop and gravity still applies
            bool locked = PlayerInputLock.IsLocked;
            Vector2 input = locked ? Vector2.zero : ReadMoveInput();
            bool jumpPressed = !locked && JumpPressedThisFrame();
            bool jumpHeld = !locked && JumpHeld();
            bool sprinting = !locked && allowSprint && SprintHeld();

            if (jumpPressed) _lastJumpPressedTime = Time.time;

            // ---------- horizontal ----------
            Vector3 moveDir = CameraRelative(input);
            float targetSpeed = sprinting ? sprintSpeed : moveSpeed;
            Vector3 targetVelocity = moveDir * targetSpeed;
            float rate = moveDir.sqrMagnitude > 0.0001f ? acceleration : deceleration;
            if (!IsGrounded) rate *= airControl;
            _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, targetVelocity, rate * dt);

            // ---------- vertical ----------
            if (IsGrounded)
            {
                _lastGroundedTime = Time.time;
                if (_verticalVelocity < 0f)
                {
                    _verticalVelocity = -groundStickForce;
                    _isJumping = false;
                }
            }

            bool canJump = Time.time - _lastGroundedTime <= coyoteTime && !_isJumping;
            bool buffered = Time.time - _lastJumpPressedTime <= jumpBufferTime;
            if (canJump && buffered)
            {
                _verticalVelocity = Mathf.Sqrt(2f * jumpHeight * -gravity);
                _isJumping = true;
                _lastJumpPressedTime = -999f;
                _lastGroundedTime = -999f;
                if (_hasJump) animator.SetTrigger(_jumpHash);
                Jumped?.Invoke();
            }

            float g = gravity;
            if (_verticalVelocity < 0f) g *= fallGravityMultiplier;
            else if (_verticalVelocity > 0f && !jumpHeld) g *= lowJumpMultiplier;
            _verticalVelocity += g * dt;

            IsFloating = enableFloat && jumpHeld && !IsGrounded && _verticalVelocity < -floatFallSpeed;
            if (IsFloating) _verticalVelocity = -floatFallSpeed;
            _verticalVelocity = Mathf.Max(_verticalVelocity, -maxFallSpeed);

            // ---------- ride floating islands ----------
            // a FloatingMotion moves before us (execution order -100); follow it while standing on it
            // shift directly (no collision): the platform has already moved into the capsule, and a
            // collision move would push the ghost out along the slope and make it slide sideways
            if (IsGrounded && _platform != null && _platform.isActiveAndEnabled && _platformPart != null)
            {
                Vector3 delta = _platform.GetFrameDelta(_platformPart);
                if (delta != Vector3.zero)
                {
                    transform.position += delta;
                    Physics.SyncTransforms();
                }
            }
            _platform = null; // re-detected by OnControllerColliderHit during the Move below
            _platformPart = null;

            // ---------- move ----------
            bool wasGrounded = IsGrounded;
            float fallSpeed = -_verticalVelocity;
            CollisionFlags flags = _controller.Move(Velocity * dt);
            IsGrounded = (flags & CollisionFlags.Below) != 0 || _controller.isGrounded;
            if (IsGrounded && !wasGrounded) Landed?.Invoke(Mathf.Max(0f, fallSpeed));
            if ((flags & CollisionFlags.Above) != 0 && _verticalVelocity > 0f) _verticalVelocity = 0f;

            // ---------- rotation ----------
            if (rotateTowardsMovement && moveDir.sqrMagnitude > 0.0001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, rotationSpeed * dt);
            }

            UpdateRespawn(dt);
            UpdateAnimator();
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (hit.normal.y <= 0.5f) return;
            _platform = hit.collider.GetComponentInParent<FloatingMotion>();
            _platformPart = _platform != null ? hit.collider.transform : null;
        }

        Vector3 CameraRelative(Vector2 input)
        {
            if (input.sqrMagnitude < 0.0001f) return Vector3.zero;
            Vector3 fwd = Vector3.forward, right = Vector3.right;
            if (cameraTransform != null)
            {
                fwd = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized;
                right = Vector3.ProjectOnPlane(cameraTransform.right, Vector3.up).normalized;
            }
            return Vector3.ClampMagnitude(fwd * input.y + right * input.x, 1f);
        }

        // ---------- input ----------
        Vector2 ReadMoveInput()
        {
            Vector2 v = Vector2.zero;
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb[forwardKey].isPressed) v.y += 1f;
                if (kb[backKey].isPressed) v.y -= 1f;
                if (kb[rightKey].isPressed) v.x += 1f;
                if (kb[leftKey].isPressed) v.x -= 1f;
            }
            if (enableGamepad && Gamepad.current != null)
            {
                Vector2 stick = Gamepad.current.leftStick.ReadValue();
                if (stick.magnitude > stickDeadZone) v += stick;
            }
            return Vector2.ClampMagnitude(v, 1f);
        }

        bool JumpPressedThisFrame()
        {
            bool k = Keyboard.current != null && Keyboard.current[jumpKey].wasPressedThisFrame;
            bool g = enableGamepad && Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame;
            return k || g;
        }

        bool JumpHeld()
        {
            bool k = Keyboard.current != null && Keyboard.current[jumpKey].isPressed;
            bool g = enableGamepad && Gamepad.current != null && Gamepad.current.buttonSouth.isPressed;
            return k || g;
        }

        bool SprintHeld()
        {
            bool k = Keyboard.current != null && Keyboard.current[sprintKey].isPressed;
            bool g = enableGamepad && Gamepad.current != null && Gamepad.current.leftStickButton.isPressed;
            return k || g;
        }

        // ---------- respawn ----------
        void UpdateRespawn(float dt)
        {
            if (!enableRespawn) return;

            // a spinning rock can turn away while the ghost falls, so respawning above it could put
            // the ghost over empty air again (respawn loop): only still or bobbing ground counts as safe
            _groundedTimer = IsGrounded && OnSafeGround() ? _groundedTimer + dt : 0f;
            if (_groundedTimer >= safeGroundTime) _lastSafePosition = transform.position;

            if (transform.position.y < killHeight) Teleport(_lastSafePosition + Vector3.up * 0.5f);
        }

        /// <summary>True if the ground right under the feet is not a spinning rock.</summary>
        bool OnSafeGround()
        {
            Bounds b = _controller.bounds;
            float radius = b.extents.x * 0.9f;
            float down = b.extents.y - b.extents.x + 0.3f;
            if (!Physics.SphereCast(b.center, radius, Vector3.down, out RaycastHit hit, down,
                    ~(1 << gameObject.layer), QueryTriggerInteraction.Ignore))
                return false; // balanced on an edge: not a good respawn spot either
            var floating = hit.collider.GetComponentInParent<FloatingMotion>();
            return floating == null || floating.spinSpeed == 0f;
        }

        /// <summary>Moves the ghost safely (CharacterController must be disabled to teleport).</summary>
        public void Teleport(Vector3 position)
        {
            _controller.enabled = false;
            transform.position = position;
            _controller.enabled = true;
            _horizontalVelocity = Vector3.zero;
            _verticalVelocity = 0f;
        }

        // ---------- animator ----------
        void CacheAnimatorParams()
        {
            if (animator == null) return;
            foreach (var p in animator.parameters)
            {
                if (p.name == speedParam) { _speedHash = p.nameHash; _hasSpeed = true; }
                else if (p.name == groundedParam) { _groundedHash = p.nameHash; _hasGrounded = true; }
                else if (p.name == verticalSpeedParam) { _vSpeedHash = p.nameHash; _hasVSpeed = true; }
                else if (p.name == jumpTrigger) { _jumpHash = p.nameHash; _hasJump = true; }
            }
        }

        void UpdateAnimator()
        {
            if (animator == null) return;
            if (_hasSpeed) animator.SetFloat(_speedHash, _horizontalVelocity.magnitude);
            if (_hasGrounded) animator.SetBool(_groundedHash, IsGrounded);
            if (_hasVSpeed) animator.SetFloat(_vSpeedHash, _verticalVelocity);
        }

        void OnValidate()
        {
            moveSpeed = Mathf.Max(0f, moveSpeed);
            sprintSpeed = Mathf.Max(moveSpeed, sprintSpeed);
            jumpHeight = Mathf.Max(0f, jumpHeight);
            gravity = Mathf.Min(-0.01f, gravity);
            floatFallSpeed = Mathf.Max(0.01f, floatFallSpeed);
        }
    }
}
