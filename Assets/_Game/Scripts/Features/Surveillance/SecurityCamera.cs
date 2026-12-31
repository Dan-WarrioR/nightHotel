using Sirenix.OdinInspector;
using UniVRM10;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NightHotel.Features.Surveillance
{
    [RequireComponent(typeof(Camera))]
    public sealed class SecurityCamera : MonoBehaviour
    {
        private const int DepthBufferBits = 24;

        [SerializeField, Required, FoldoutGroup("References")] private Camera feedCamera;
        [SerializeField] private string displayName = "CAM 01";
        [SerializeField, Range(64, 1920)] private int width = 640;
        [SerializeField, Range(36, 1080)] private int height = 360;
        [SerializeField, Range(1f, 30f)] private float framesPerSecond = 12f;

        public string DisplayName => displayName;
        public float FrameInterval => 1f / framesPerSecond;
        public RenderTexture Output => _output;

        private readonly UniversalRenderPipeline.SingleCameraRequest _renderRequest = new();
        private RenderTexture _raw;
        private RenderTexture _output;
        private int _firstPersonOnlyMask;

#if UNITY_EDITOR
        private void OnValidate()
        {
            feedCamera ??= GetComponent<Camera>();
        }
#endif

        public void Render(Material feedEffect)
        {
            Debug.Assert(feedEffect, $"{name}: feed effect material is missing.", this);
            feedCamera.cullingMask &= ~_firstPersonOnlyMask;
            feedCamera.targetTexture = _raw;
            _renderRequest.destination = _raw;
            try
            {
                RenderPipeline.SubmitRenderRequest(feedCamera, _renderRequest);
            }
            finally
            {
                feedCamera.targetTexture = null;
                _renderRequest.destination = null;
            }

            Graphics.Blit(_raw, _output, feedEffect);
        }

        private void Awake()
        {
            feedCamera.enabled = false;
            _firstPersonOnlyMask = 1 << Vrm10FirstPersonLayerSettings.GetFirstPersonOnlyLayer(null);
            _raw = CreateTexture($"{name}_Raw", DepthBufferBits);
            _output = CreateTexture($"{name}_Feed", 0);
        }

        private void OnDestroy()
        {
            ReleaseTexture(_raw);
            ReleaseTexture(_output);
            _raw = null;
            _output = null;
        }

        private RenderTexture CreateTexture(string textureName, int depthBits)
        {
            var descriptor = new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGB32, depthBits)
            {
                sRGB = true,
                msaaSamples = 1,
            };
            var texture = new RenderTexture(descriptor)
            {
                name = textureName,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.Create();
            return texture;
        }

        private static void ReleaseTexture(RenderTexture texture)
        {
            if (!texture)
            {
                return;
            }

            texture.Release();
            Destroy(texture);
        }
    }
}
