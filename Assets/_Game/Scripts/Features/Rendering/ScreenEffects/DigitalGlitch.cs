using System;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NightHotel.Features.Rendering.ScreenEffects
{
    [Serializable, VolumeComponentMenu("Night Hotel/Digital Glitch"), SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    public sealed class DigitalGlitch : VolumeComponent
    {
        public ClampedFloatParameter Intensity = new(0f, 0f, 1f);
        public ClampedFloatParameter BlockDensity = new(16f, 2f, 64f);
        public ClampedFloatParameter Rate = new(12f, 1f, 60f);
        public ClampedFloatParameter ColorSplit = new(0.012f, 0f, 0.05f);

        public bool IsActive()
        {
            return active && Intensity.value > 0f;
        }
    }
}
