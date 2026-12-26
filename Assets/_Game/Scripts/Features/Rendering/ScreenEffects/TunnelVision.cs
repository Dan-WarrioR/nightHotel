using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NightHotel.Features.Rendering.ScreenEffects
{
    [Serializable, VolumeComponentMenu("Night Hotel/Tunnel Vision"), SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    public sealed class TunnelVision : VolumeComponent
    {
        public ClampedFloatParameter Intensity = new(0f, 0f, 1f);
        public ClampedFloatParameter Radius = new(0.35f, 0f, 1f);
        public ClampedFloatParameter HeartRate = new(1.3f, 0f, 4f);
        public ClampedFloatParameter Desaturation = new(0.7f, 0f, 1f);
        public ColorParameter EdgeColor = new(new Color(0.35f, 0.02f, 0.03f), false, false, true);

        public bool IsActive()
        {
            return active && Intensity.value > 0f;
        }
    }
}
