using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace WorldBeneathTheMoss.Rendering
{
    // Volume override rendered by StylizedRendererFeature (added to the URP renderer).
    // Add it to a Volume profile: Add Override > World Beneath the Moss. Intensity 0 = off.
    [Serializable, VolumeComponentMenu("World Beneath the Moss/Stylized Fog")]
    [SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    public sealed class StylizedFogVolume : VolumeComponent
    {
        [Tooltip("0 = off.")]
        public ClampedFloatParameter intensity = new ClampedFloatParameter(0f, 0f, 1f);

        [Header("Distance Fog")]
        public ColorParameter nearColor = new ColorParameter(new Color(0.55f, 0.78f, 0.72f, 1f), true, false, true);
        public ColorParameter farColor = new ColorParameter(new Color(0.20f, 0.42f, 0.38f, 1f), true, false, true);
        public MinFloatParameter start = new MinFloatParameter(15f, 0f);
        public MinFloatParameter end = new MinFloatParameter(110f, 0f);
        [Tooltip("Curve of the fog. >1 keeps the middle distance clearer.")]
        public ClampedFloatParameter exponent = new ClampedFloatParameter(1.4f, 0.2f, 5f);
        [Tooltip("Maximum fog amount at the end distance.")]
        public ClampedFloatParameter maxDensity = new ClampedFloatParameter(0.85f, 0f, 1f);
        [Tooltip("How many hard colour steps the fog uses. 0 = smooth.")]
        public ClampedIntParameter steps = new ClampedIntParameter(0, 0, 8);

        [Header("Height Fog (the void below the islands)")]
        public ColorParameter heightColor = new ColorParameter(new Color(0.12f, 0.30f, 0.27f, 1f), true, false, true);
        [Tooltip("World height where the low fog starts.")]
        public FloatParameter heightBase = new FloatParameter(4f);
        [Tooltip("Metres below the base until the low fog is solid.")]
        public MinFloatParameter heightFalloff = new MinFloatParameter(12f, 0.01f);
        public ClampedFloatParameter heightDensity = new ClampedFloatParameter(0.8f, 0f, 1f);

        [Header("Sky")]
        [Tooltip("How much fog colour is put over the skybox.")]
        public ClampedFloatParameter skyFog = new ClampedFloatParameter(0.35f, 0f, 1f);

        [Header("Glow")]
        [Tooltip("Brightness above which a pixel counts as glow (emission). Keep it a bit under the Bloom threshold.")]
        public MinFloatParameter glowStart = new MinFloatParameter(1f, 0.1f);
        [Tooltip("How much glow shows through the fog. 0 = fog covers glow like everything else, 1 = glow is never fogged.")]
        public ClampedFloatParameter glowThroughFog = new ClampedFloatParameter(0.8f, 0f, 1f);

        public bool IsActive() => active && intensity.value > 0f;
    }
}
