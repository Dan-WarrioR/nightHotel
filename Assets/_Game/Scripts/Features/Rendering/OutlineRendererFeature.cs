using System;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NightHotel.Features.Rendering
{
    public sealed class OutlineRendererFeature : ScriptableRendererFeature
    {
        public const string RenderingLayerName = "Interaction Outline";
        private static readonly int ColorId = Shader.PropertyToID("_OutlineColor");
        private static readonly int ThicknessId = Shader.PropertyToID("_OutlineThickness");
        private static int _activeOutlineCount;

        [SerializeField, Required] private Shader shader;
        [SerializeField] private Color color = Color.white;
        [SerializeField, Range(1, 4)] private int thickness = 2;

        private OutlinePass _pass;
        private Material _material;
        private uint _renderingLayerMask;

        public static uint GetRenderingLayerMask()
        {
            int layerIndex = RenderingLayerMask.NameToRenderingLayer(RenderingLayerName);
            if (layerIndex < 0)
            {
                throw new InvalidOperationException($"Rendering layer '{RenderingLayerName}' is not defined in Project Settings > Tags and Layers.");
            }

            return 1u << layerIndex;
        }

        public static void AddActiveOutline()
        {
            _activeOutlineCount++;
        }

        public static void RemoveActiveOutline()
        {
            Debug.Assert(_activeOutlineCount > 0, "Removed an outline that was never added.");
            _activeOutlineCount = Mathf.Max(0, _activeOutlineCount - 1);
        }

        public override void Create()
        {
            _pass = new OutlinePass();
            _renderingLayerMask = GetRenderingLayerMask();
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (_activeOutlineCount == 0 || shader == null)
            {
                return;
            }

            CameraType cameraType = renderingData.cameraData.cameraType;
            if (cameraType != CameraType.Game && cameraType != CameraType.SceneView)
            {
                return;
            }

            if (_material == null)
            {
                _material = CoreUtils.CreateEngineMaterial(shader);
            }

            _material.SetColor(ColorId, color);
            _material.SetFloat(ThicknessId, thickness);
            _pass.Setup(_material, _renderingLayerMask);
            renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(_material);
            _material = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetActiveOutlineCount()
        {
            _activeOutlineCount = 0;
        }
    }
}
