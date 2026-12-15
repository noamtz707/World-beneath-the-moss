using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace WorldBeneathTheMoss.Rendering
{
    // Volume override rendered by StylizedRendererFeature (added to the URP renderer).
    // Light shafts from the main directional light, blocked by geometry. Intensity 0 = off.
    [Serializable, VolumeComponentMenu("World Beneath the Moss/God Rays")]
    [SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    public sealed class GodRaysVolume : VolumeComponent
    {
        [Tooltip("0 = off.")]
        public ClampedFloatParameter intensity = new ClampedFloatParameter(0f, 0f, 3f);
        public ColorParameter color = new ColorParameter(new Color(1f, 0.9f, 0.7f, 1f), true, false, true);
        [Tooltip("How far the shafts reach across the screen.")]
        public ClampedFloatParameter length = new ClampedFloatParameter(0.6f, 0.05f, 1f);
        [Tooltip("How fast the shafts fade along their length.")]
        public ClampedFloatParameter decay = new ClampedFloatParameter(0.96f, 0.8f, 1f);
        [Tooltip("Only the sky this close to the sun emits rays (in screen units).")]
        public ClampedFloatParameter sunRadius = new ClampedFloatParameter(0.6f, 0.05f, 2f);
        [Tooltip("Hard light bands instead of smooth shafts (stylized). 0 = smooth.")]
        public ClampedIntParameter bands = new ClampedIntParameter(0, 0, 8);
        [Tooltip("Slow animated flicker in the shafts.")]
        public ClampedFloatParameter shimmer = new ClampedFloatParameter(0.3f, 0f, 1f);

        public bool IsActive() => active && intensity.value > 0f;
    }
}
