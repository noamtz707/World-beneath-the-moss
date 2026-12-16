using System.Collections;
using UnityEngine;

namespace WorldBeneathTheMoss
{
    /// <summary>
    /// Per-object glow, without duplicating materials (uses a MaterialPropertyBlock, textures are untouched).
    /// Overrides the material's own emission on the affected renderers / material slots.
    ///   - Brighter than the Bloom threshold → the object blooms more.
    ///   - Glow brighter than the fog's Glow Start keeps its Bloom at a distance (see Stylized Fog).
    ///   - Brightness Limit caps the object's final brightness so it stays out of the Bloom.
    /// Full support on "World Beneath the Moss/Toon Lit". On URP Lit only the emission color works,
    /// and the material needs Emission enabled.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public class EmissionControl : MonoBehaviour
    {
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        static readonly int EmissionIntensityId = Shader.PropertyToID("_EmissionIntensity");
        static readonly int AlbedoTintId = Shader.PropertyToID("_EmissionAlbedoTint");
        static readonly int BloomLimitId = Shader.PropertyToID("_BloomLimit");

        [Header("Glow")]
        [ColorUsage(false, true)] public Color emissionColor = Color.white;
        [Tooltip("0 = no glow. Above ~1 it starts to bloom (Bloom threshold is 1). Lit white surfaces already reach ~2.7, so 2-4 reads as a clear glow that also shows through distant fog.")]
        [Min(0f)] public float intensity = 1f;
        [Tooltip("1 = the glow takes the texture's colors (keeps its detail). 0 = flat emission color. Toon Lit only.")]
        [Range(0f, 1f)] public float albedoTint = 1f;

        [Header("Bloom Control")]
        [Tooltip("Caps the object's brightness so it doesn't bloom. Try 0.9 (just under the 1.0 Bloom threshold). 0 = off. Toon Lit only.")]
        [Range(0f, 4f)] public float brightnessLimit = 0f;

        [Header("Targets")]
        [Tooltip("Also affect renderers on child objects.")]
        public bool includeChildren = true;
        [Tooltip("Only affect this material slot of each renderer (e.g. 0 = the bulb of Florluminosa, 1 = its stem). -1 = all slots.")]
        [Min(-1)] public int materialSlot = -1;

        /// <summary>Runtime multiplier on the glow (0..1), used by FadeTo.</summary>
        public float Fade { get; private set; } = 1f;

        Renderer[] _renderers;
        MaterialPropertyBlock _mpb;
        Coroutine _fadeRoutine;
        int _appliedSlot = -1;

        void OnEnable()
        {
            CacheRenderers();
            Apply();
        }

        void OnDisable() => ClearBlocks();

        void ClearBlocks()
        {
            if (_renderers == null) return;
            foreach (var r in _renderers)
            {
                if (r == null) continue;
                r.SetPropertyBlock(null);
                for (int i = 0; i < r.sharedMaterials.Length; i++) r.SetPropertyBlock(null, i);
            }
        }

        void OnValidate()
        {
            if (!isActiveAndEnabled) return;
            if (materialSlot != _appliedSlot) ClearBlocks(); // don't leave the old slot glowing
            CacheRenderers();
            Apply();
        }

        void CacheRenderers()
        {
            _renderers = includeChildren ? GetComponentsInChildren<Renderer>(true) : GetComponents<Renderer>();
            // particles have their own color, leave them alone
            _renderers = System.Array.FindAll(_renderers, r => !(r is ParticleSystemRenderer));
        }

        /// <summary>Push the current values to the renderers. Call after changing fields from code.</summary>
        public void Apply()
        {
            if (_renderers == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            Color c = emissionColor * (intensity * Fade);
            _appliedSlot = materialSlot;
            foreach (var r in _renderers)
            {
                if (r == null) continue;
                if (materialSlot < 0)
                {
                    r.GetPropertyBlock(_mpb);
                    Fill(c);
                    r.SetPropertyBlock(_mpb);
                }
                else if (materialSlot < r.sharedMaterials.Length)
                {
                    r.GetPropertyBlock(_mpb, materialSlot);
                    Fill(c);
                    r.SetPropertyBlock(_mpb, materialSlot);
                }
            }
        }

        void Fill(Color c)
        {
            _mpb.SetColor(EmissionColorId, c);
            _mpb.SetFloat(EmissionIntensityId, 1f); // intensity is already in the color
            _mpb.SetFloat(AlbedoTintId, albedoTint);
            _mpb.SetFloat(BloomLimitId, brightnessLimit);
        }

        /// <summary>Smoothly scales the glow to <paramref name="target"/> (0 = off, 1 = as set in the Inspector).</summary>
        public void FadeTo(float target, float duration)
        {
            if (!Application.isPlaying || duration <= 0f)
            {
                Fade = target;
                Apply();
                return;
            }
            if (_fadeRoutine != null) StopCoroutine(_fadeRoutine);
            _fadeRoutine = StartCoroutine(FadeRoutine(target, duration));
        }

        IEnumerator FadeRoutine(float target, float duration)
        {
            float start = Fade;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                Fade = Mathf.Lerp(start, target, t / duration);
                Apply();
                yield return null;
            }
            Fade = target;
            Apply();
            _fadeRoutine = null;
        }
    }
}
