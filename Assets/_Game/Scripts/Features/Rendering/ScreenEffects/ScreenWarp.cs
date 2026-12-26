using System;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NightHotel.Features.Rendering.ScreenEffects
{
    [Serializable, VolumeComponentMenu("Night Hotel/Screen Warp"), SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    public sealed class ScreenWarp : VolumeComponent
    {
        public ClampedFloatParameter Intensity = new(0f, 0f, 1f);
        public ClampedFloatParameter Frequency = new(9f, 1f, 40f);
        public ClampedFloatParameter Speed = new(1.2f, 0f, 6f);

        public bool IsActive()
        {
            return active && Intensity.value > 0f;
        }
    }
}
