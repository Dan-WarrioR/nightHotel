using System;
using UnityEngine;
using UnityEngine.Rendering;
using VContainer.Unity;

namespace NightHotel.Features.Rendering
{
    public sealed class DebugVolumeVisibility : IInitializable, IDisposable
    {
        private const string DebugVisualLayerName = "DebugVisual";
        private const int MissingLayer = -1;

        public bool IsVisible { get; set; }

        private int _debugVisualMask;

        public void Initialize()
        {
            var debugVisualLayer = LayerMask.NameToLayer(DebugVisualLayerName);
            Debug.Assert(debugVisualLayer != MissingLayer, $"Layer {DebugVisualLayerName} is missing from the Tags and Layers settings.");
            if (debugVisualLayer == MissingLayer)
            {
                return;
            }

            _debugVisualMask = 1 << debugVisualLayer;
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        }

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game)
            {
                return;
            }

            camera.cullingMask = IsVisible
                ? camera.cullingMask | _debugVisualMask
                : camera.cullingMask & ~_debugVisualMask;
        }
    }
}
