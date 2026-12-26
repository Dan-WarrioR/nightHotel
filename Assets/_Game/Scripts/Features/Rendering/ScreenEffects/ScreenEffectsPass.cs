using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace NightHotel.Features.Rendering.ScreenEffects
{
    public sealed class ScreenEffectsPass : ScriptableRenderPass
    {
        private const int ShaderPassIndex = 0;
        private const string PassName = "Screen Effects";
        private const string DestinationTextureName = "_ScreenEffectsColor";
        private static readonly int GlitchParamsId = Shader.PropertyToID("_GlitchParams");
        private static readonly int AnalogParamsId = Shader.PropertyToID("_AnalogParams");
        private static readonly int StaticParamsId = Shader.PropertyToID("_StaticParams");
        private static readonly int TunnelParamsId = Shader.PropertyToID("_TunnelParams");
        private static readonly int TunnelColorId = Shader.PropertyToID("_TunnelColor");
        private static readonly int WarpParamsId = Shader.PropertyToID("_WarpParams");

        private Material _material;

        public ScreenEffectsPass()
        {
            profilingSampler = new ProfilingSampler(PassName);
            requiresIntermediateTexture = true;
        }

        public bool Setup(Material material, VolumeStack stack, RenderPassEvent passEvent)
        {
            _material = material;
            renderPassEvent = passEvent;

            var glitch = stack.GetComponent<DigitalGlitch>();
            var analogTape = stack.GetComponent<AnalogTape>();
            var staticNoise = stack.GetComponent<StaticNoise>();
            var tunnelVision = stack.GetComponent<TunnelVision>();
            var screenWarp = stack.GetComponent<ScreenWarp>();

            bool isGlitchActive = glitch.IsActive();
            bool isAnalogActive = analogTape.IsActive();
            bool isStaticActive = staticNoise.IsActive();
            bool isTunnelActive = tunnelVision.IsActive();
            bool isWarpActive = screenWarp.IsActive();
            if (!isGlitchActive && !isAnalogActive && !isStaticActive && !isTunnelActive && !isWarpActive)
            {
                return false;
            }

            _material.SetVector(GlitchParamsId, new Vector4(isGlitchActive ? glitch.Intensity.value : 0f, glitch.BlockDensity.value, glitch.Rate.value, glitch.ColorSplit.value));
            _material.SetVector(AnalogParamsId, new Vector4(isAnalogActive ? analogTape.Intensity.value : 0f, analogTape.TrackingSpeed.value, analogTape.ColorBleed.value, analogTape.Noise.value));
            _material.SetVector(StaticParamsId, new Vector4(isStaticActive ? staticNoise.Intensity.value : 0f, staticNoise.PixelSize.value, staticNoise.Flicker.value, 0f));
            _material.SetVector(TunnelParamsId, new Vector4(isTunnelActive ? tunnelVision.Intensity.value : 0f, tunnelVision.Radius.value, tunnelVision.HeartRate.value, tunnelVision.Desaturation.value));
            _material.SetColor(TunnelColorId, tunnelVision.EdgeColor.value);
            _material.SetVector(WarpParamsId, new Vector4(isWarpActive ? screenWarp.Intensity.value : 0f, screenWarp.Frequency.value, screenWarp.Speed.value, 0f));
            return true;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var resourceData = frameData.Get<UniversalResourceData>();
            if (resourceData.isActiveTargetBackBuffer)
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
