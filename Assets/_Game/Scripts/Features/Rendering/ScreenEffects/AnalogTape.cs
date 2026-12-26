using System;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NightHotel.Features.Rendering.ScreenEffects
{
    [Serializable, VolumeComponentMenu("Night Hotel/Analog Tape"), SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    public sealed class AnalogTape : VolumeComponent
    {
        public ClampedFloatParameter Intensity = new(0f, 0f, 1f);
        public ClampedFloatParameter TrackingSpeed = new(1.5f, 0f, 10f);
        public ClampedFloatParameter ColorBleed = new(1f, 0f, 4f);
        public ClampedFloatParameter Noise = new(0.12f, 0f, 0.5f);

        public bool IsActive()
        {
            return active && Intensity.value > 0f;
        }
    }
}
