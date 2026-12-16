using System.Collections.Generic;
using UnityEngine;

namespace WorldBeneathTheMoss
{
    /// <summary>
    /// Publishes the height of the water surface the player is standing in as the global
    /// shader value _MossWaterLevel. Used by "Ghost Depth Writer" so transparent characters
    /// get foam where they touch the water. Put it on every water mesh.
    ///
    /// With several water bodies: among the ones whose area contains the player, the highest
    /// surface that the player's body crosses wins (the surface you actually see).
    /// If the player is in none of them, the horizontally nearest one is used.
    /// </summary>
    [ExecuteAlways]
    public class WaterLevel : MonoBehaviour
    {
        static readonly int LevelId = Shader.PropertyToID("_MossWaterLevel");
        static readonly int LevelSetId = Shader.PropertyToID("_MossWaterLevelSet");
        static readonly List<WaterLevel> Active = new List<WaterLevel>();

        [Tooltip("Extra height offset added to the surface (e.g. to match the shader's waves).")]
        public float heightOffset = 0f;
        [Tooltip("Used to pick the right water body. Leave empty to use the object tagged Player.")]
        public Transform player;

        Renderer _renderer;

        /// <summary>True while the player's feet are below the surface of a water body they stand in.</summary>
        public static bool PlayerInWater { get; private set; }

        public float Height => (_renderer != null ? _renderer.bounds.center.y : transform.position.y) + heightOffset;

        void OnEnable()
        {
            _renderer = GetComponent<Renderer>();
            if (!Active.Contains(this)) Active.Add(this);
        }

        void OnDisable()
        {
            Active.Remove(this);
            if (Active.Count == 0)
            {
                Shader.SetGlobalFloat(LevelSetId, 0f);
                PlayerInWater = false;
            }
        }

        void LateUpdate()
        {
            Active.RemoveAll(w => w == null);
            if (Active.Count == 0 || Active[0] != this) return; // only one instance publishes

            Transform p = player;
            if (p == null)
            {
                var tagged = GameObject.FindWithTag("Player");
                if (tagged != null) p = tagged.transform;
            }

            PlayerInWater = IsInAny(p);
            WaterLevel best = Pick(p);
            Shader.SetGlobalFloat(LevelId, best.Height);
            Shader.SetGlobalFloat(LevelSetId, 1f);
        }

        static bool IsInAny(Transform p)
        {
            if (p == null) return false;
            float bottom = p.position.y, top = p.position.y + 2f;
            var col = p.GetComponent<Collider>();
            if (col != null) { bottom = col.bounds.min.y; top = col.bounds.max.y; }
            Vector2 pp = new Vector2(p.position.x, p.position.z);

            foreach (var w in Active)
            {
                if (w._renderer == null) continue;
                Bounds b = w._renderer.bounds;
                bool inside = pp.x >= b.min.x && pp.x <= b.max.x && pp.y >= b.min.z && pp.y <= b.max.z;
                float h = w.Height;
                if (inside && bottom < h && top > h) return true;
            }
            return false;
        }

        static WaterLevel Pick(Transform p)
        {
            if (p == null || Active.Count == 1) return Active[0];

            // vertical span of the player's body
            float bottom = p.position.y, top = p.position.y + 2f;
            var col = p.GetComponent<Collider>();
            if (col != null) { bottom = col.bounds.min.y; top = col.bounds.max.y; }

            WaterLevel best = null;
            float bestHeight = float.MinValue;
            WaterLevel nearest = Active[0];
            float nearestDist = float.MaxValue;

            foreach (var w in Active)
            {
                Bounds b = w._renderer != null ? w._renderer.bounds : new Bounds(w.transform.position, Vector3.zero);
                Vector2 pp = new Vector2(p.position.x, p.position.z);
                bool inside = pp.x >= b.min.x && pp.x <= b.max.x && pp.y >= b.min.z && pp.y <= b.max.z;
                float h = w.Height;

                if (inside && h >= bottom - 0.5f && h <= top && h > bestHeight)
                {
                    best = w;
                    bestHeight = h;
                }

                float dx = Mathf.Max(b.min.x - pp.x, 0f, pp.x - b.max.x);
                float dz = Mathf.Max(b.min.z - pp.y, 0f, pp.y - b.max.z);
                float d = dx * dx + dz * dz;
                if (d < nearestDist) { nearestDist = d; nearest = w; }
            }
            return best != null ? best : nearest;
        }
    }
}
