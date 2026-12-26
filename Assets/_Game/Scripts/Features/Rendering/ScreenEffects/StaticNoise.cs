using System;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NightHotel.Features.Rendering.ScreenEffects
{
    [Serializable, VolumeComponentMenu("Night Hotel/Static Noise"), SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    public sealed class StaticNoise : VolumeComponent
    {
        public ClampedFloatParameter Intensity = new(0f, 0f, 1f);
        public ClampedFloatParameter PixelSize = new(2f, 1f, 8f);
        public ClampedFloatParameter Flicker = new(0.3f, 0f, 1f);

        public bool IsActive()
        {
            return active && Intensity.value > 0f;
        }
    }
}
