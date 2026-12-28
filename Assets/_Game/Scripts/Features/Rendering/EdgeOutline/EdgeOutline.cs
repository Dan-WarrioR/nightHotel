using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NightHotel.Features.Rendering.EdgeOutline
{
    [Serializable, VolumeComponentMenu("Night Hotel/Edge Outline"), SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    public sealed class EdgeOutline : VolumeComponent
    {
        public ClampedFloatParameter Intensity = new(0f, 0f, 1f);
        public ColorParameter Color = new(new Color(0.1f, 0.04f, 0.16f), false, false, true);
        public ClampedFloatParameter SurfaceColor = new(0.6f, 0f, 1f);
        public ClampedFloatParameter SurfaceShade = new(0.45f, 0f, 1f);
        public ClampedFloatParameter Thickness = new(1f, 0.5f, 4f);
        public ClampedFloatParameter Threshold = new(0.05f, 0.005f, 0.5f);
        public ClampedFloatParameter FadeStart = new(3f, 0f, 50f);
        public ClampedFloatParameter FadeEnd = new(12f, 0f, 80f);

        public bool IsActive()
        {
            return active && Intensity.value > 0f;
        }
    }
}
