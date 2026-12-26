using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace NightHotel.Features.Rendering.Darkness
{
    public sealed class DarknessPass : ScriptableRenderPass
    {
        public const int MaxSources = 4;
        private const int ShaderPassIndex = 0;
        private const string PassName = "Creeping Darkness";
        private const string DestinationTextureName = "_CreepingDarknessColor";
        private static readonly int SourcesId = Shader.PropertyToID("_DarknessSources");
        private static readonly int SourceCountId = Shader.PropertyToID("_DarknessSourceCount");
        private static readonly int ColorId = Shader.PropertyToID("_DarknessColor");
        private static readonly int ParamsId = Shader.PropertyToID("_DarknessParams");

        private readonly Vector4[] _sources = new Vector4[MaxSources];
        private Material _material;

        public DarknessPass()
        {
            profilingSampler = new ProfilingSampler(PassName);
            requiresIntermediateTexture = true;
            ConfigureInput(ScriptableRenderPassInput.Depth);
        }

        public bool Setup(Material material, IReadOnlyList<DarknessSource> sources, Color color, Vector4 parameters, RenderPassEvent passEvent)
        {
            _material = material;
            renderPassEvent = passEvent;

            int count = 0;
            foreach (var source in sources)
            {
                if (count >= MaxSources)
                {
                    break;
                }

                if (source.Radius > 0f)
                {
                    Vector3 position = source.transform.position;
                    _sources[count] = new Vector4(position.x, position.y, position.z, source.Radius);
                    count++;
                }
            }

            if (count == 0)
            {
                return false;
            }

            _material.SetVectorArray(SourcesId, _sources);
            _material.SetInteger(SourceCountId, count);
            _material.SetColor(ColorId, color);
            _material.SetVector(ParamsId, parameters);
            return true;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var resourceData = frameData.Get<UniversalResourceData>();
            if (resourceData.isActiveTargetBackBuffer || !resourceData.cameraDepthTexture.IsValid())
            {
                return;
            }

            TextureHandle source = resourceData.activeColorTexture;
            TextureDesc destinationDescriptor = renderGraph.GetTextureDesc(source);
            destinationDescriptor.name = DestinationTextureName;
            destinationDescriptor.clearBuffer = false;
            TextureHandle destination = renderGraph.CreateTexture(destinationDescriptor);

            var blitParameters = new RenderGraphUtils.BlitMaterialParameters(source, destination, _material, ShaderPassIndex);
            renderGraph.AddBlitPass(blitParameters, PassName);
            resourceData.cameraColor = destination;
        }
    }
}
