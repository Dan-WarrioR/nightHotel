using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NightHotel.Features.Rendering.ScreenEffects
{
    public sealed class ScreenEffectsRendererFeature : ScriptableRendererFeature
    {
        [SerializeField, Required] private Shader shader;
        [SerializeField] private RenderPassEvent passEvent = RenderPassEvent.AfterRenderingPostProcessing;

        private ScreenEffectsPass _pass;
        private Material _material;

        public override void Create()
        {
            _pass = new ScreenEffectsPass();
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (!shader || renderingData.cameraData.cameraType != CameraType.Game)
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
