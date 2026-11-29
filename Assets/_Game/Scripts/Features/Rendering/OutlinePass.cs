using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace NightHotel.Features.Rendering
{
    public sealed class OutlinePass : ScriptableRenderPass
    {
        private sealed class MaskPassData
        {
            public RendererListHandle RendererList;
        }

        private sealed class CompositePassData
        {
            public TextureHandle Mask;
            public Material Material;
        }

        private const int MaskShaderPassIndex = 0;
        private const int CompositeShaderPassIndex = 1;
        private const string MaskTextureName = "_InteractionOutlineMask";
        private static readonly Vector4 FullScaleBias = new(1f, 1f, 0f, 0f);
        private static readonly List<ShaderTagId> ShaderTagIds = new()
        {
            new ShaderTagId("UniversalForward"),
            new ShaderTagId("UniversalForwardOnly"),
            new ShaderTagId("SRPDefaultUnlit")
        };

        private Material _material;
        private uint _renderingLayerMask;

        public OutlinePass()
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            profilingSampler = new ProfilingSampler("Interaction Outline");
            ConfigureInput(ScriptableRenderPassInput.Depth);
        }

        public void Setup(Material material, uint renderingLayerMask)
        {
            _material = material;
            _renderingLayerMask = renderingLayerMask;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
            if (!resourceData.cameraDepthTexture.IsValid())
            {
                return;
            }

            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            RenderTextureDescriptor maskDescriptor = cameraData.cameraTargetDescriptor;
            maskDescriptor.graphicsFormat = GraphicsFormat.R8_UNorm;
            maskDescriptor.depthBufferBits = 0;
            maskDescriptor.msaaSamples = 1;
            TextureHandle mask = UniversalRenderer.CreateRenderGraphTexture(renderGraph, maskDescriptor, MaskTextureName, false);

            RecordMaskPass(renderGraph, frameData, resourceData, cameraData, mask);
            RecordCompositePass(renderGraph, resourceData, mask);
        }

        private void RecordMaskPass(RenderGraph renderGraph, ContextContainer frameData, UniversalResourceData resourceData, UniversalCameraData cameraData, TextureHandle mask)
        {
            UniversalRenderingData renderingData = frameData.Get<UniversalRenderingData>();
            UniversalLightData lightData = frameData.Get<UniversalLightData>();

            using IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass("Interaction Outline Mask", out MaskPassData passData, profilingSampler);

            DrawingSettings drawingSettings = RenderingUtils.CreateDrawingSettings(ShaderTagIds, renderingData, cameraData, lightData, SortingCriteria.CommonOpaque);
            drawingSettings.overrideMaterial = _material;
            drawingSettings.overrideMaterialPassIndex = MaskShaderPassIndex;
            var filteringSettings = new FilteringSettings(RenderQueueRange.all, -1, _renderingLayerMask);

            passData.RendererList = renderGraph.CreateRendererList(new RendererListParams(renderingData.cullResults, drawingSettings, filteringSettings));
            builder.UseRendererList(passData.RendererList);
            builder.UseTexture(resourceData.cameraDepthTexture);
            builder.SetRenderAttachment(mask, 0);
            builder.SetRenderFunc(static (MaskPassData data, RasterGraphContext context) =>
            {
                context.cmd.ClearRenderTarget(false, true, Color.clear);
                context.cmd.DrawRendererList(data.RendererList);
            });
        }

        private void RecordCompositePass(RenderGraph renderGraph, UniversalResourceData resourceData, TextureHandle mask)
        {
            using IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass("Interaction Outline Composite", out CompositePassData passData, profilingSampler);

            passData.Mask = mask;
            passData.Material = _material;
            builder.UseTexture(mask);
            builder.SetRenderAttachment(resourceData.activeColorTexture, 0);
            builder.SetRenderFunc(static (CompositePassData data, RasterGraphContext context) =>
            {
                Blitter.BlitTexture(context.cmd, data.Mask, FullScaleBias, data.Material, CompositeShaderPassIndex);
            });
        }
    }
}
