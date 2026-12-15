using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace WorldBeneathTheMoss.Rendering
{
    // Volume override rendered by StylizedRendererFeature (added to the URP renderer).
    // Add it to a Volume profile: Add Override > World Beneath the Moss. Intensity 0 = off.
    [Serializable, VolumeComponentMenu("World Beneath the Moss/Toon Outline")]
    [SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    public sealed class ToonOutlineVolume : VolumeComponent
    {
        [Tooltip("0 = off.")]
        public ClampedFloatParameter intensity = new ClampedFloatParameter(0f, 0f, 1f);
        [Tooltip("Line thickness in pixels.")]
        public ClampedFloatParameter thickness = new ClampedFloatParameter(1.2f, 0.5f, 4f);
        [Tooltip("Base ink colour.")]
        public ColorParameter lineColor = new ColorParameter(new Color(0.16f, 0.10f, 0.12f, 1f), false, false, true);
        [Tooltip("0 = flat ink colour, 1 = darkened version of the surface colour (coloured ink).")]
        public ClampedFloatParameter surfaceColorBlend = new ClampedFloatParameter(0.65f, 0f, 1f);
        [Tooltip("How dark the coloured ink is compared with the surface.")]
        public ClampedFloatParameter surfaceDarken = new ClampedFloatParameter(0.35f, 0f, 1f);

        [Header("Detection")]
        [Tooltip("Relative depth jump that counts as an edge (silhouettes).")]
        public ClampedFloatParameter depthThreshold = new ClampedFloatParameter(0.06f, 0.005f, 0.5f);
        [Tooltip("Normal angle change that counts as an edge (creases). 0 = disabled.")]
        public ClampedFloatParameter normalThreshold = new ClampedFloatParameter(0.45f, 0f, 1f);
        [Tooltip("Ignore depth edges on surfaces seen at grazing angles (avoids lines on slopes).")]
        public ClampedFloatParameter grazingAngleFix = new ClampedFloatParameter(4f, 0f, 10f);

        [Header("Distance")]
        public MinFloatParameter fadeStart = new MinFloatParameter(35f, 0f);
        public MinFloatParameter fadeEnd = new MinFloatParameter(90f, 0f);

        [Header("Hand-drawn Boil")]
        [Tooltip("Pixels the lines wiggle by. 0 = still lines.")]
        public ClampedFloatParameter boilAmount = new ClampedFloatParameter(0f, 0f, 3f);
        [Tooltip("Times per second the lines change (8-12 feels hand-drawn).")]
        public ClampedFloatParameter boilFps = new ClampedFloatParameter(8f, 1f, 30f);

        public bool IsActive() => active && intensity.value > 0f;
    }
}
