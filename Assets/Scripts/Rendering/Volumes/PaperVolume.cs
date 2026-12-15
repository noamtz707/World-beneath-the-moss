using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace WorldBeneathTheMoss.Rendering
{
    // Volume override rendered by StylizedRendererFeature (added to the URP renderer).
    // Add it to a Volume profile: Add Override > World Beneath the Moss. Intensity 0 = off.
    [Serializable, VolumeComponentMenu("World Beneath the Moss/Paper")]
    [SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    public sealed class PaperVolume : VolumeComponent
    {
        [Tooltip("0 = off.")]
        public ClampedFloatParameter intensity = new ClampedFloatParameter(0f, 0f, 1f);
        public ColorParameter paperColor = new ColorParameter(new Color(1f, 0.97f, 0.9f, 1f), false, false, true);
        [Tooltip("Strength of the paper grain.")]
        public ClampedFloatParameter grain = new ClampedFloatParameter(0.35f, 0f, 1f);
        public ClampedFloatParameter grainScale = new ClampedFloatParameter(1.5f, 0.25f, 6f);
        [Tooltip("Long paper fibres.")]
        public ClampedFloatParameter fibers = new ClampedFloatParameter(0.25f, 0f, 1f);
        [Tooltip("Pigment collecting at colour edges (watercolour look).")]
        public ClampedFloatParameter edgePigment = new ClampedFloatParameter(0.3f, 0f, 1f);
        [Tooltip("Wobbly, bleeding edges in pixels (watercolour look).")]
        public ClampedFloatParameter wobble = new ClampedFloatParameter(0.6f, 0f, 4f);
        [Tooltip("Darker, worn paper towards the screen border.")]
        public ClampedFloatParameter borderDarken = new ClampedFloatParameter(0.25f, 0f, 1f);
        [Tooltip("Times per second the paper pattern shifts. 0 = static.")]
        public ClampedFloatParameter animationFps = new ClampedFloatParameter(0f, 0f, 24f);

        public bool IsActive() => active && intensity.value > 0f;
    }
}
