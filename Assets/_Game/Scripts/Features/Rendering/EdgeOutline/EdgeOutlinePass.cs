using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace NightHotel.Features.Rendering.EdgeOutline
{
    public sealed class EdgeOutlinePass : ScriptableRenderPass
    {
        private sealed class PassData
        {
            public Material Material;
        }

        private const int ShaderPassIndex = 0;
        private const string PassName = "Edge Outline";
        private const float MinimumFadeRange = 0.01f;
        private static readonly int ColorId = Shader.PropertyToID("_EdgeOutlineColor");
        private static readonly int ParamsId = Shader.PropertyToID("_EdgeOutlineParams");
        private static readonly int SurfaceId = Shader.PropertyToID("_EdgeOutlineSurface");
        private static readonly int FadeId = Shader.PropertyToID("_EdgeOutlineFade");
        private static readonly Vector4 FullScaleBias = new(1f, 1f, 0f, 0f);

        private Material _material;

        public EdgeOutlinePass()
        {
            profilingSampler = new ProfilingSampler(PassName);
            requiresIntermediateTexture = true;
        }

        public bool Setup(Material material, VolumeStack stack, RenderPassEvent passEvent)
        {
            var outline = stack.GetComponent<EdgeOutline>();
            if (!outline.IsActive())
            {
                return false;
            }

            _material = material;
            renderPassEvent = passEvent;
            ConfigureInput(ScriptableRenderPassInput.Depth);
            float fadeEnd = Mathf.Max(outline.FadeEnd.value, outline.FadeStart.value + MinimumFadeRange);
            _material.SetColor(ColorId, outline.Color.value);
            _material.SetVector(ParamsId, new Vector4(outline.Intensity.value, outline.Thickness.value, outline.Threshold.value, 0f));
            _material.SetVector(SurfaceId, new Vector4(outline.SurfaceColor.value, outline.SurfaceShade.value, 0f, 0f));
            _material.SetVector(FadeId, new Vector4(outline.FadeStart.value, fadeEnd, 0f, 0f));
            return true;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var resourceData = frameData.Get<UniversalResourceData>();
            if (resourceData.isActiveTargetBackBuffer || !resourceData.cameraDepthTexture.IsValid())
            {
                return;
            }

            using (var builder = renderGraph.AddRasterRenderPass<PassData>(PassName, out var passData, profilingSampler))
            {
                passData.Material = _material;
                builder.UseTexture(resourceData.cameraDepthTexture);
                builder.SetRenderAttachment(resourceData.activeColorTexture, 0, AccessFlags.ReadWrite);
                builder.SetRenderAttachmentDepth(resourceData.activeDepthTexture, AccessFlags.Read);
                builder.SetRenderFunc(static (PassData data, RasterGraphContext context) => Blitter.BlitTexture(context.cmd, FullScaleBias, data.Material, ShaderPassIndex));
            }
        }
    }
}
