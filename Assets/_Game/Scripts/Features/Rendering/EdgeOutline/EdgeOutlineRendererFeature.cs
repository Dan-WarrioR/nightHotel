using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NightHotel.Features.Rendering.EdgeOutline
{
    public sealed class EdgeOutlineRendererFeature : ScriptableRendererFeature
    {
        [SerializeField, Required] private Shader shader;
        [SerializeField] private RenderPassEvent passEvent = RenderPassEvent.BeforeRenderingPostProcessing;

        private EdgeOutlinePass _pass;
        private Material _material;

        public override void Create()
        {
            _pass = new EdgeOutlinePass();
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            CameraType cameraType = renderingData.cameraData.cameraType;
            if (!shader || (cameraType != CameraType.Game && cameraType != CameraType.SceneView))
            {
                return;
            }

            if (!_material)
            {
                _material = CoreUtils.CreateEngineMaterial(shader);
            }

            if (_pass.Setup(_material, VolumeManager.instance.stack, passEvent))
            {
                renderer.EnqueuePass(_pass);
            }
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(_material);
            _material = null;
        }
    }
}
