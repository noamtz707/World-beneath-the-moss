using UnityEngine;
using UnityEngine.InputSystem;

namespace WorldBeneathTheMoss
{
    /// <summary>
    /// Smooth follow camera. By default it keeps a fixed, high three-quarter angle
    /// (isometric-adventure style). Optional orbit (mouse / right stick), scroll zoom,
    /// look-ahead and obstacle avoidance.
    /// Put it on the Camera GameObject.
    /// </summary>
    public class FollowCamera : MonoBehaviour
    {
        public enum OrbitMode { Disabled, HoldRightMouse, Always }

        [Header("Target")]
        public Transform target;
        [Tooltip("Point the camera looks at, relative to the target's position.")]
        public Vector3 targetOffset = new Vector3(0f, 1f, 0f);

        [Header("Framing")]
        [Tooltip("Distance from the focus point.")]
        public float distance = 12f;
        [Tooltip("Vertical angle in degrees (higher = more top-down).")]
        [Range(-10f, 89f)] public float pitch = 40f;
        [Tooltip("Horizontal angle in degrees.")]
        public float yaw = 45f;
        public float fieldOfView = 40f;
        public bool applyFieldOfView = true;

        [Header("Smoothing")]
        [Tooltip("Seconds to catch up with the target. 0 = locked.")]
        [Range(0f, 1f)] public float followSmoothTime = 0.015f;
        [Tooltip("Seconds to smooth orbit and zoom changes.")]
        [Range(0f, 1f)] public float rotationSmoothTime = 0.03f;

        [Header("Look Ahead")]
        [Tooltip("Shifts the focus in the direction the target is moving.")]
        public float lookAheadDistance = 0.15f;
        [Range(0.01f, 2f)] public float lookAheadSmoothTime = 0.08f;

        [Header("Orbit")]
        public OrbitMode orbitMode = OrbitMode.HoldRightMouse;
        public float mouseSensitivity = 0.15f;
        [Tooltip("Degrees per second at full right-stick deflection.")]
        public float gamepadSensitivity = 120f;
        public bool invertY = false;
        [Range(-10f, 89f)] public float minPitch = 10f;
        [Range(-10f, 89f)] public float maxPitch = 75f;
        [Tooltip("Lock and hide the cursor while orbit mode is Always.")]
        public bool lockCursorWhenAlways = true;

        [Header("Zoom")]
        public bool allowZoom = true;
        public float zoomStep = 1.5f;
        public float minDistance = 5f;
        public float maxDistance = 20f;

        [Header("Obstacle Avoidance")]
        public bool avoidObstacles = true;
        [Tooltip("Layers that block the camera. Exclude the player layer.")]
        public LayerMask obstacleMask = ~0;
        public float collisionRadius = 0.3f;
        public float collisionPadding = 0.2f;
        [Tooltip("Seconds to move back out after an obstacle clears.")]
        [Range(0f, 1f)] public float collisionRecoverTime = 0.25f;

        Vector3 _focus, _focusVelocity;
        Vector3 _lookAhead, _lookAheadVelocity;
        Vector3 _lastTargetPos;
        float _currentYaw, _currentPitch, _currentDistance;
        float _yawVel, _pitchVel, _distVel;
        float _targetDistance;
        float _collisionDistance, _collisionVel;
        Collider[] _targetColliders = new Collider[0];
        readonly RaycastHit[] _hits = new RaycastHit[16];
        Camera _cam;

        void Start()
        {
            _cam = GetComponent<Camera>();
            _targetDistance = _currentDistance = _collisionDistance = distance;
            _currentYaw = yaw;
            _currentPitch = pitch;
            SetTarget(target);
            Snap();
        }

        /// <summary>Change the followed target at runtime.</summary>
        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
            _targetColliders = target != null ? target.GetComponentsInChildren<Collider>() : new Collider[0];
            if (target != null) _lastTargetPos = target.position;
        }

        /// <summary>Jump straight to the target with no smoothing (e.g. after a respawn).</summary>
        public void Snap()
        {
            if (target == null) return;
            _focus = target.position + targetOffset;
            _focusVelocity = Vector3.zero;
            _lookAhead = Vector3.zero;
            _lastTargetPos = target.position;
            ApplyTransform(_currentDistance);
        }

        void LateUpdate()
        {
            if (target == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (applyFieldOfView && _cam != null) _cam.fieldOfView = fieldOfView;

            if (!PlayerInputLock.IsLocked)
            {
                HandleOrbitInput(dt);
                HandleZoomInput();
            }

            // look ahead from the target's actual movement
            Vector3 targetVel = (target.position - _lastTargetPos) / dt;
            _lastTargetPos = target.position;
            targetVel.y = 0f;
            Vector3 desiredLookAhead = targetVel.sqrMagnitude > 0.01f ? targetVel.normalized * lookAheadDistance : Vector3.zero;
            _lookAhead = Vector3.SmoothDamp(_lookAhead, desiredLookAhead, ref _lookAheadVelocity, lookAheadSmoothTime);

            Vector3 desiredFocus = target.position + targetOffset + _lookAhead;
            _focus = followSmoothTime > 0f
                ? Vector3.SmoothDamp(_focus, desiredFocus, ref _focusVelocity, followSmoothTime)
                : desiredFocus;

            _currentYaw = Mathf.SmoothDampAngle(_currentYaw, yaw, ref _yawVel, rotationSmoothTime);
            _currentPitch = Mathf.SmoothDamp(_currentPitch, pitch, ref _pitchVel, rotationSmoothTime);
            _currentDistance = Mathf.SmoothDamp(_currentDistance, _targetDistance, ref _distVel, rotationSmoothTime);

            float finalDistance = _currentDistance;
            if (avoidObstacles)
            {
                float allowed = GetCollisionDistance(_currentDistance);
                // pull in instantly, ease back out
                _collisionDistance = allowed < _collisionDistance
                    ? allowed
                    : Mathf.SmoothDamp(_collisionDistance, allowed, ref _collisionVel, collisionRecoverTime);
                finalDistance = Mathf.Min(_currentDistance, _collisionDistance);
            }

            ApplyTransform(finalDistance);
        }

        void ApplyTransform(float dist)
        {
            Quaternion rot = Quaternion.Euler(_currentPitch, _currentYaw, 0f);
            transform.SetPositionAndRotation(_focus - rot * Vector3.forward * dist, rot);
        }

        void HandleOrbitInput(float dt)
        {
            if (orbitMode == OrbitMode.Disabled) return;

            Vector2 delta = Vector2.zero;
            var mouse = Mouse.current;
            if (mouse != null)
            {
                bool active = orbitMode == OrbitMode.Always || mouse.rightButton.isPressed;
                if (active) delta += mouse.delta.ReadValue() * mouseSensitivity;

                if (orbitMode == OrbitMode.Always && lockCursorWhenAlways)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }
            if (Gamepad.current != null)
                delta += Gamepad.current.rightStick.ReadValue() * gamepadSensitivity * dt;

            yaw += delta.x;
            pitch += (invertY ? delta.y : -delta.y);
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }

        void HandleZoomInput()
        {
            if (!allowZoom || Mouse.current == null) return;
            float scroll = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
                _targetDistance = Mathf.Clamp(_targetDistance - Mathf.Sign(scroll) * zoomStep, minDistance, maxDistance);
        }

        float GetCollisionDistance(float desired)
        {
            Quaternion rot = Quaternion.Euler(_currentPitch, _currentYaw, 0f);
            Vector3 dir = -(rot * Vector3.forward);
            int count = Physics.SphereCastNonAlloc(_focus, collisionRadius, dir, _hits, desired, obstacleMask, QueryTriggerInteraction.Ignore);

            float closest = desired;
            for (int i = 0; i < count; i++)
            {
                if (IsTargetCollider(_hits[i].collider)) continue;
                if (_hits[i].distance <= 0f) continue; // started inside a collider
                closest = Mathf.Min(closest, _hits[i].distance - collisionPadding);
            }
            return Mathf.Max(closest, 0.5f);
        }

        bool IsTargetCollider(Collider c)
        {
            for (int i = 0; i < _targetColliders.Length; i++)
                if (_targetColliders[i] == c) return true;
            return false;
        }

        void OnValidate()
        {
            minDistance = Mathf.Max(0.5f, minDistance);
            maxDistance = Mathf.Max(minDistance, maxDistance);
            maxPitch = Mathf.Max(minPitch, maxPitch);
            if (!Application.isPlaying) return;
            _targetDistance = Mathf.Clamp(distance, minDistance, maxDistance);
        }

        void OnDisable()
        {
            if (orbitMode == OrbitMode.Always && lockCursorWhenAlways)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }
    }
}
