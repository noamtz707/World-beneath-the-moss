using System.Collections.Generic;
using UnityEngine;

namespace WorldBeneathTheMoss
{
    /// <summary>
    /// Put this on a group parent: every direct child hovers on its own (slow sine bob along
    /// world up and, optionally, a slow spin around the centre of its meshes). Each child gets
    /// its own random phase, speed and spin axis so they never move in sync; the settings here
    /// control the whole group. Anything parented under a child (e.g. flowers) moves with it.
    /// Runs before the player so <see cref="GhostController"/> can ride a child via <see cref="GetFrameDelta"/>.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class FloatingMotion : MonoBehaviour
    {
        [Header("Bob")]
        [Tooltip("How far each child moves up and down from its start position, in units.")]
        public float bobHeight = 0.25f;
        [Tooltip("Seconds for one full up-and-down cycle.")]
        public float bobPeriod = 6f;

        [Header("Spin")]
        [Tooltip("Degrees per second. 0 = no rotation.")]
        public float spinSpeed = 0f;
        [Tooltip("How far each child's random spin axis may tilt away from straight up, in degrees.")]
        [Range(0f, 90f)] public float spinAxisTilt = 35f;
        [Tooltip("Big rocks spin slower than small ones.")]
        public bool slowerSpinForBigObjects = true;

        [Header("Variation")]
        [Tooltip("How much speed / height / spin differ between children (0 = all identical).")]
        [Range(0f, 0.5f)] public float variation = 0.2f;

        class Item
        {
            public Transform t;
            public Vector3 basePos, center, axis, delta;
            public Quaternion baseRot;
            public float phase, periodScale, heightScale, spinScale, spinDir;
        }

        readonly List<Item> _items = new List<Item>();
        readonly Dictionary<Transform, Item> _map = new Dictionary<Transform, Item>();

        /// <summary>How far the floating child that contains <paramref name="part"/> moved this frame.</summary>
        public Vector3 GetFrameDelta(Transform part)
        {
            while (part != null && part.parent != transform) part = part.parent;
            return part != null && _map.TryGetValue(part, out var item) ? item.delta : Vector3.zero;
        }

        void OnEnable() => Build();

        void OnDisable() => Restore();

        /// <summary>Re-reads the children (use after adding or moving children in Play mode).</summary>
        [ContextMenu("Rebuild")]
        public void Rebuild()
        {
            Restore();
            Build();
        }

        void Build()
        {
            _items.Clear();
            _map.Clear();
            foreach (Transform child in transform)
            {
                // stable per object, so the same rock always looks the same
                var rng = new System.Random(child.name.GetHashCode() ^ child.GetSiblingIndex() * 7919);
                float R() => (float)rng.NextDouble();

                Bounds b = MainBounds(child);
                var item = new Item
                {
                    t = child,
                    basePos = child.position,
                    baseRot = child.rotation,
                    center = b.center,
                    phase = R() * Mathf.PI * 2f,
                    periodScale = 1f + (R() * 2f - 1f) * variation,
                    heightScale = 1f + (R() * 2f - 1f) * variation,
                    spinScale = 1f + (R() * 2f - 1f) * variation * 2f,
                    spinDir = R() < 0.5f ? -1f : 1f,
                };
                if (slowerSpinForBigObjects && b.size != Vector3.zero)
                    item.spinScale *= Mathf.Clamp(5f / b.size.magnitude, 0.35f, 1.5f);
                float yaw = R() * 360f, tilt = R() * spinAxisTilt;
                item.axis = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(tilt, 0f, 0f) * Vector3.up;

                _items.Add(item);
                _map[child] = item;
            }
        }

        void Restore()
        {
            foreach (var item in _items)
            {
                if (item.t == null) continue;
                item.t.SetPositionAndRotation(item.basePos, item.baseRot);
                item.delta = Vector3.zero;
            }
        }

        void Update()
        {
            float time = Time.time;
            foreach (var item in _items)
            {
                if (item.t == null) continue;

                float period = Mathf.Max(0.1f, bobPeriod * item.periodScale);
                float bob = Mathf.Sin(time * Mathf.PI * 2f / period + item.phase) * bobHeight * item.heightScale;

                Vector3 pos = item.basePos;
                Quaternion rot = item.baseRot;
                if (spinSpeed != 0f)
                {
                    Quaternion spin = Quaternion.AngleAxis(time * spinSpeed * item.spinScale * item.spinDir, item.axis);
                    pos = item.center + spin * (item.basePos - item.center);
                    rot = spin * item.baseRot;
                }
                pos += Vector3.up * bob;

                item.delta = pos - item.t.position;
                item.t.SetPositionAndRotation(pos, rot);
            }
        }

        // the biggest mesh = the rock itself, not the flowers sitting on it
        static Bounds MainBounds(Transform root)
        {
            var renderers = root.GetComponentsInChildren<MeshRenderer>();
            if (renderers.Length == 0) return new Bounds(root.position, Vector3.zero);
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                if (renderers[i].bounds.size.sqrMagnitude > b.size.sqrMagnitude) b = renderers[i].bounds;
            return b;
        }

        void OnValidate()
        {
            bobHeight = Mathf.Max(0f, bobHeight);
            bobPeriod = Mathf.Max(0.1f, bobPeriod);
        }
    }
}
