using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NightHotel.Features.Rendering.Darkness
{
    public sealed class DarknessRendererFeature : ScriptableRendererFeature
    {
        [SerializeField, Required] private Shader shader;
        [SerializeField] private RenderPassEvent passEvent = RenderPassEvent.BeforeRenderingPostProcessing;
        [SerializeField, BoxGroup("Look")] private Color darknessColor = new(0.004f, 0.003f, 0.006f);
        [SerializeField, BoxGroup("Look")] private float edgeWidth = 0.6f;
        [SerializeField, BoxGroup("Look")] private float noiseScale = 1.4f;
        [SerializeField, BoxGroup("Look")] private float tendrilReach = 1.2f;
        [SerializeField, BoxGroup("Look")] private float creepSpeed = 0.15f;

        private DarknessPass _pass;
        private Material _material;

        public override void Create()
        {
            _pass = new DarknessPass();
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (!shader || DarknessSource.Active.Count == 0)
            {
                return;
            }

            CameraType cameraType = renderingData.cameraData.cameraType;
            if (cameraType != CameraType.Game && cameraType != CameraType.SceneView)
            {
                return;
            }

            if (!_material)
            {
                _material = CoreUtils.CreateEngineMaterial(shader);
            }

            var parameters = new Vector4(edgeWidth, noiseScale, tendrilReach, creepSpeed);
            if (_pass.Setup(_material, DarknessSource.Active, darknessColor, parameters, passEvent))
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
