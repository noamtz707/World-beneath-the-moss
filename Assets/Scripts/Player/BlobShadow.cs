using UnityEngine;
using UnityEngine.Rendering;

namespace WorldBeneathTheMoss
{
    /// <summary>
    /// Soft round contact shadow under the character. Follows the ground (or the water surface),
    /// shrinks and fades as the character rises. Put it on the Player.
    /// </summary>
    [ExecuteAlways]
    public class BlobShadow : MonoBehaviour
    {
        public Material material;
        [Tooltip("Shadow diameter when standing on the ground.")]
        public float size = 1.1f;
        [Tooltip("Height above the ground where the shadow has fully faded.")]
        public float fadeHeight = 4f;
        [Range(0f, 1f)] public float sizeAtFadeHeight = 0.5f;
        [Tooltip("Lift above the surface to avoid flicker.")]
        public float surfaceOffset = 0.02f;
        [Tooltip("Layers the shadow lands on (exclude the Player layer).")]
        public LayerMask groundMask = ~0;
        [Tooltip("Ray start height above the character's feet.")]
        public float rayStartHeight = 0.5f;
        [Tooltip("How fast the shadow tilts to a new ground angle (higher = snappier).")]
        public float tiltSmoothing = 8f;
        [Tooltip("How fast the shadow follows ground height changes (higher = snappier).")]
        public float heightSmoothing = 20f;
        [Tooltip("Extra rays around the centre (as a fraction of the shadow size) to average the ground angle.")]
        [Range(0f, 0.5f)] public float normalSampleRadius = 0.35f;

        static readonly int FadeId = Shader.PropertyToID("_BlobFade");

        GameObject _quad;
        MeshRenderer _renderer;
        MaterialPropertyBlock _mpb;
        static Mesh _mesh;
        Vector3 _smoothNormal = Vector3.up;
        float _smoothY;
        bool _hasSmooth;
        static readonly Vector2[] SampleDirs = { new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(0, -1) };

        void OnEnable()
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i);
                if (c.name == "Blob Shadow" && (c.gameObject.hideFlags & HideFlags.DontSave) != 0) DestroyImmediate(c.gameObject);
            }
            _quad = new GameObject("Blob Shadow") { hideFlags = HideFlags.DontSave | HideFlags.NotEditable };
            _quad.transform.SetParent(transform, false);
            _quad.AddComponent<MeshFilter>().sharedMesh = GetMesh();
            _renderer = _quad.AddComponent<MeshRenderer>();
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.sharedMaterial = material;
        }

        void OnDisable()
        {
            if (_quad != null) DestroyImmediate(_quad);
        }

        static Mesh GetMesh()
        {
            if (_mesh != null) return _mesh;
            _mesh = new Mesh { name = "BlobQuad", hideFlags = HideFlags.DontSave };
            _mesh.SetVertices(new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f) });
            _mesh.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) });
            _mesh.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
            _mesh.SetNormals(new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            _mesh.RecalculateBounds();
            return _mesh;
        }

        void LateUpdate()
        {
            if (_quad == null || _renderer == null) return;
            _renderer.sharedMaterial = material;

            Vector3 feet = transform.position;
            var cc = GetComponent<CharacterController>();
            if (cc != null) feet = cc.bounds.center - Vector3.up * cc.bounds.extents.y;

            Vector3 origin = feet + Vector3.up * rayStartHeight;
            bool found = Physics.Raycast(origin, Vector3.down, out var hit, fadeHeight + rayStartHeight + 1f, groundMask, QueryTriggerInteraction.Ignore);
            Vector3 point = found ? hit.point : feet;
            Vector3 normal = found ? hit.normal : Vector3.up;

            // average the ground angle over a few points so low-poly face edges don't flip it
            if (found && normalSampleRadius > 0f)
            {
                float r = size * normalSampleRadius;
                float maxDist = fadeHeight + rayStartHeight + 1f;
                foreach (var dir in SampleDirs)
                {
                    Vector3 o = origin + new Vector3(dir.x, 0f, dir.y) * r;
                    if (Physics.Raycast(o, Vector3.down, out var h, maxDist, groundMask, QueryTriggerInteraction.Ignore)
                        && Mathf.Abs(h.point.y - point.y) < r * 2f)
                        normal += h.normal;
                }
                normal.Normalize();
            }

            // land on the water surface instead of the pond bottom
            if (Shader.GetGlobalFloat("_MossWaterLevelSet") > 0.5f)
            {
                float water = Shader.GetGlobalFloat("_MossWaterLevel");
                if ((!found || point.y < water) && feet.y > water - 0.6f)
                {
                    point = new Vector3(feet.x, water, feet.z);
                    normal = Vector3.up;
                    found = true;
                }
            }

            float height = Mathf.Max(feet.y - point.y, 0f);
            float t = Mathf.Clamp01(height / Mathf.Max(fadeHeight, 0.01f));
            float fade = found ? 1f - t : 0f;

            _quad.SetActive(fade > 0.001f);
            if (fade <= 0.001f) { _hasSmooth = false; return; }

            // ease tilt and height toward the new ground instead of snapping
            float dt = Application.isPlaying ? Time.deltaTime : 1f;
            if (!_hasSmooth || Mathf.Abs(point.y - _smoothY) > 1f)
            {
                _smoothNormal = normal;
                _smoothY = point.y;
                _hasSmooth = true;
            }
            else
            {
                _smoothNormal = Vector3.Slerp(_smoothNormal, normal, 1f - Mathf.Exp(-tiltSmoothing * dt)).normalized;
                _smoothY = Mathf.Lerp(_smoothY, point.y, 1f - Mathf.Exp(-heightSmoothing * dt));
            }
            point.y = _smoothY;
            normal = _smoothNormal;

            _quad.transform.position = point + normal * surfaceOffset;
            _quad.transform.rotation = Quaternion.FromToRotation(Vector3.up, normal);
            float d = size * Mathf.Lerp(1f, sizeAtFadeHeight, t);
            Vector3 parentScale = transform.lossyScale;
            _quad.transform.localScale = new Vector3(d / parentScale.x, 1f / parentScale.y, d / parentScale.z);

            _mpb.SetFloat(FadeId, fade);
            _renderer.SetPropertyBlock(_mpb);
        }
    }
}
