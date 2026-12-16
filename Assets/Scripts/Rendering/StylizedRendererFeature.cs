using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace WorldBeneathTheMoss.Rendering
{
    /// <summary>
    /// Stylized post effects for URP (Render Graph):
    ///   Toon Outline  - before transparents (water and the ghost are drawn on top of the lines)
    ///   Stylized Fog  - after transparents, before Unity's post-processing (so Bloom/grading apply)
    ///   God Rays      - after the fog, so the shafts sit on top of it
    ///   Paper         - after Unity's post-processing (final paper grain over everything)
    /// Each effect is driven by its Volume override; it costs nothing while its intensity is 0.
    /// </summary>
    public class StylizedRendererFeature : ScriptableRendererFeature
    {
        [Tooltip("Leave empty to find the shaders automatically.")]
        public Shader outlineShader;
        public Shader fogShader;
        public Shader paperShader;
        public Shader godRaysShader;
        [Tooltip("Also render the effects in the Scene view.")]
        public bool showInSceneView = true;

        Material _outlineMat, _fogMat, _paperMat, _godRaysMat;
        FullscreenEffectPass _outlinePass, _fogPass, _paperPass, _godRaysPass;
        Light _sun;

        static class Ids
        {
            public static readonly int Intensity = Shader.PropertyToID("_Intensity");
            // outline
            public static readonly int Thickness = Shader.PropertyToID("_Thickness");
            public static readonly int LineColor = Shader.PropertyToID("_LineColor");
            public static readonly int SurfaceBlend = Shader.PropertyToID("_SurfaceColorBlend");
            public static readonly int SurfaceDarken = Shader.PropertyToID("_SurfaceDarken");
            public static readonly int DepthThreshold = Shader.PropertyToID("_DepthThreshold");
            public static readonly int NormalThreshold = Shader.PropertyToID("_NormalThreshold");
            public static readonly int GrazingFix = Shader.PropertyToID("_GrazingFix");
            public static readonly int Fade = Shader.PropertyToID("_Fade");
            public static readonly int Boil = Shader.PropertyToID("_Boil");
            // fog
            public static readonly int NearColor = Shader.PropertyToID("_NearColor");
            public static readonly int FarColor = Shader.PropertyToID("_FarColor");
            public static readonly int FogParams = Shader.PropertyToID("_FogParams");
            public static readonly int FogSteps = Shader.PropertyToID("_FogSteps");
            public static readonly int HeightColor = Shader.PropertyToID("_HeightColor");
            public static readonly int HeightParams = Shader.PropertyToID("_HeightParams");
            public static readonly int SkyFog = Shader.PropertyToID("_SkyFog");
            public static readonly int GlowParams = Shader.PropertyToID("_GlowParams");
            // paper
            public static readonly int PaperColor = Shader.PropertyToID("_PaperColor");
            public static readonly int PaperParams = Shader.PropertyToID("_PaperParams");
            public static readonly int PaperParams2 = Shader.PropertyToID("_PaperParams2");
            // god rays
            public static readonly int RayColor = Shader.PropertyToID("_RayColor");
            public static readonly int SunScreen = Shader.PropertyToID("_SunScreen");
            public static readonly int RayParams = Shader.PropertyToID("_RayParams");
            public static readonly int Shimmer = Shader.PropertyToID("_Shimmer");
        }

        public override void Create()
        {
            if (outlineShader == null) outlineShader = Shader.Find("Hidden/World Beneath the Moss/Toon Outline");
            if (fogShader == null) fogShader = Shader.Find("Hidden/World Beneath the Moss/Stylized Fog");
            if (paperShader == null) paperShader = Shader.Find("Hidden/World Beneath the Moss/Paper");
            if (godRaysShader == null) godRaysShader = Shader.Find("Hidden/World Beneath the Moss/God Rays");

            _outlineMat = CreateMat(outlineShader);
            _fogMat = CreateMat(fogShader);
            _paperMat = CreateMat(paperShader);
            _godRaysMat = CreateMat(godRaysShader);

            _outlinePass = new FullscreenEffectPass("Toon Outline", RenderPassEvent.BeforeRenderingTransparents,
                ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal | ScriptableRenderPassInput.Color);
            _fogPass = new FullscreenEffectPass("Stylized Fog", RenderPassEvent.BeforeRenderingPostProcessing,
                ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Color);
            _godRaysPass = new FullscreenEffectPass("God Rays", RenderPassEvent.BeforeRenderingPostProcessing,
                ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Color);
            _paperPass = new FullscreenEffectPass("Paper", RenderPassEvent.AfterRenderingPostProcessing,
                ScriptableRenderPassInput.Color);
        }

        static Material CreateMat(Shader s) => s != null ? CoreUtils.CreateEngineMaterial(s) : null;

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var camType = renderingData.cameraData.cameraType;
            if (camType == CameraType.Preview || camType == CameraType.Reflection) return;
            if (camType == CameraType.SceneView && !showInSceneView) return;

            var stack = VolumeManager.instance.stack;

            var outline = stack.GetComponent<ToonOutlineVolume>();
            if (_outlineMat != null && outline != null && outline.IsActive())
            {
                SetupOutline(outline);
                _outlinePass.material = _outlineMat;
                renderer.EnqueuePass(_outlinePass);
            }

            var fog = stack.GetComponent<StylizedFogVolume>();
            if (_fogMat != null && fog != null && fog.IsActive())
            {
                SetupFog(fog);
                _fogPass.material = _fogMat;
                renderer.EnqueuePass(_fogPass);
            }

            var rays = stack.GetComponent<GodRaysVolume>();
            if (_godRaysMat != null && rays != null && rays.IsActive() && SetupGodRays(rays, renderingData.cameraData.camera))
            {
                _godRaysPass.material = _godRaysMat;
                renderer.EnqueuePass(_godRaysPass);
            }

            var paper = stack.GetComponent<PaperVolume>();
            if (_paperMat != null && paper != null && paper.IsActive())
            {
                SetupPaper(paper);
                _paperPass.material = _paperMat;
                renderer.EnqueuePass(_paperPass);
            }
        }

        void SetupOutline(ToonOutlineVolume v)
        {
            var m = _outlineMat;
            m.SetFloat(Ids.Intensity, v.intensity.value);
            m.SetFloat(Ids.Thickness, v.thickness.value);
            m.SetColor(Ids.LineColor, v.lineColor.value);
            m.SetFloat(Ids.SurfaceBlend, v.surfaceColorBlend.value);
            m.SetFloat(Ids.SurfaceDarken, v.surfaceDarken.value);
            m.SetFloat(Ids.DepthThreshold, v.depthThreshold.value);
            m.SetFloat(Ids.NormalThreshold, v.normalThreshold.value);
            m.SetFloat(Ids.GrazingFix, v.grazingAngleFix.value);
            m.SetVector(Ids.Fade, new Vector4(v.fadeStart.value, Mathf.Max(v.fadeEnd.value, v.fadeStart.value + 0.01f), 0, 0));
            m.SetVector(Ids.Boil, new Vector4(v.boilAmount.value, v.boilFps.value, 0, 0));
        }

        void SetupFog(StylizedFogVolume v)
        {
            var m = _fogMat;
            m.SetFloat(Ids.Intensity, v.intensity.value);
            m.SetColor(Ids.NearColor, v.nearColor.value);
            m.SetColor(Ids.FarColor, v.farColor.value);
            m.SetVector(Ids.FogParams, new Vector4(v.start.value, Mathf.Max(v.end.value, v.start.value + 0.01f), v.exponent.value, v.maxDensity.value));
            m.SetFloat(Ids.FogSteps, v.steps.value);
            m.SetColor(Ids.HeightColor, v.heightColor.value);
            m.SetVector(Ids.HeightParams, new Vector4(v.heightBase.value, v.heightFalloff.value, v.heightDensity.value, 0));
            m.SetFloat(Ids.SkyFog, v.skyFog.value);
            m.SetVector(Ids.GlowParams, new Vector4(v.glowStart.value, v.glowThroughFog.value, 0, 0));
        }

        void SetupPaper(PaperVolume v)
        {
            var m = _paperMat;
            m.SetFloat(Ids.Intensity, v.intensity.value);
            m.SetColor(Ids.PaperColor, v.paperColor.value);
            m.SetVector(Ids.PaperParams, new Vector4(v.grain.value, v.grainScale.value, v.fibers.value, v.edgePigment.value));
            m.SetVector(Ids.PaperParams2, new Vector4(v.wobble.value, v.borderDarken.value, v.animationFps.value, 0));
        }

        bool SetupGodRays(GodRaysVolume v, Camera cam)
        {
            if (_sun == null || !_sun.isActiveAndEnabled || _sun.type != LightType.Directional)
            {
                _sun = RenderSettings.sun;
                if (_sun == null)
                    foreach (var l in Object.FindObjectsByType<Light>())
                        if (l.type == LightType.Directional && l.isActiveAndEnabled) { _sun = l; break; }
            }
            if (_sun == null || cam == null) return false;

            Vector3 sunDir = -_sun.transform.forward; // towards the sun
            Vector3 vp = cam.WorldToViewportPoint(cam.transform.position + sunDir * cam.farClipPlane * 0.5f);
            // fade out when the sun is behind the camera or far off screen
            float facing = Mathf.Clamp01(Vector3.Dot(cam.transform.forward, sunDir) * 3f + 0.4f);
            float offscreen = Mathf.Max(Mathf.Max(-vp.x, vp.x - 1f), Mathf.Max(-vp.y, vp.y - 1f));
            float visibility = facing * Mathf.Clamp01(1f - offscreen / 1.2f);
            if (vp.z <= 0f || visibility <= 0.001f) return false;

            var m = _godRaysMat;
            m.SetFloat(Ids.Intensity, v.intensity.value);
            m.SetColor(Ids.RayColor, v.color.value);
            m.SetVector(Ids.SunScreen, new Vector4(vp.x, vp.y, visibility, 0));
            m.SetVector(Ids.RayParams, new Vector4(v.length.value, v.decay.value, v.sunRadius.value, v.bands.value));
            m.SetFloat(Ids.Shimmer, v.shimmer.value);
            return true;
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(_godRaysMat);
            CoreUtils.Destroy(_outlineMat);
            CoreUtils.Destroy(_fogMat);
            CoreUtils.Destroy(_paperMat);
        }

        /// <summary>Copies the camera colour through a full-screen material into a new texture.</summary>
        class FullscreenEffectPass : ScriptableRenderPass
        {
            public Material material;
            readonly string _name;

            class PassData
            {
                public TextureHandle source;
                public Material material;
            }

            public FullscreenEffectPass(string name, RenderPassEvent evt, ScriptableRenderPassInput inputs)
            {
                _name = name;
                profilingSampler = new ProfilingSampler(name);
                renderPassEvent = evt;
                requiresIntermediateTexture = true;
                ConfigureInput(inputs);
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (material == null) return;
                var resourceData = frameData.Get<UniversalResourceData>();
                if (resourceData.isActiveTargetBackBuffer) return;

                TextureHandle source = resourceData.activeColorTexture;
                TextureDesc desc = renderGraph.GetTextureDesc(source);
                desc.name = "_Stylized_" + _name;
                desc.clearBuffer = false;
                TextureHandle destination = renderGraph.CreateTexture(desc);

                using (var builder = renderGraph.AddRasterRenderPass<PassData>(_name, out var passData, profilingSampler))
                {
                    passData.source = source;
                    passData.material = material;
                    builder.UseTexture(source, AccessFlags.Read);
                    builder.SetRenderAttachment(destination, 0, AccessFlags.Write);
                    builder.UseAllGlobalTextures(true);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc((PassData data, RasterGraphContext ctx) =>
                    {
                        Blitter.BlitTexture(ctx.cmd, data.source, new Vector4(1, 1, 0, 0), data.material, 0);
                    });
                }

                resourceData.cameraColor = destination;
            }
        }
    }
}
