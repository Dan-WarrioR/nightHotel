using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Rendering;

namespace NightHotel.Features.Rendering.Mirrors
{
    [RequireComponent(typeof(Camera))]
    public sealed class MirrorRenderer : MonoBehaviour
    {
        private const string MirrorOnlyLayerName = "MirrorOnly";
        private const int MissingLayer = -1;
        private const int DefaultLayerMask = 1;

        [SerializeField, Required] private Camera reflectionCamera;
        [SerializeField, Range(1, 8)] private int maxRenderedMirrors = 5;
        [SerializeField, Range(0.25f, 1f)] private float resolutionScale = 0.5f;
        [SerializeField] private LayerMask occluderLayers = DefaultLayerMask;

        private readonly List<PlanarMirror> _mirrors = new();
        private readonly Dictionary<PlanarMirror, RenderTexture> _reflections = new();
        private readonly ViewerCameraFinder _viewerCameraFinder = new();
        private readonly MirrorSelector _mirrorSelector = new();
        private readonly ReflectionTextures _reflectionTextures = new();
        private ReflectionCamera _reflectionCamera;
        private Camera _viewerCamera;
        private int _mirrorOnlyMask;

#if UNITY_EDITOR
        private void OnValidate()
        {
            reflectionCamera ??= GetComponent<Camera>();
        }
#endif

        public void Register(PlanarMirror mirror)
        {
            if (!_mirrors.Contains(mirror))
            {
                _mirrors.Add(mirror);
            }
        }

        public void Unregister(PlanarMirror mirror)
        {
            _mirrors.Remove(mirror);
            _reflections.Remove(mirror);
        }

        private void Awake()
        {
            int mirrorOnlyLayer = LayerMask.NameToLayer(MirrorOnlyLayerName);
            Debug.Assert(mirrorOnlyLayer != MissingLayer, $"Layer {MirrorOnlyLayerName} is missing from the Tags and Layers settings.");
            _mirrorOnlyMask = mirrorOnlyLayer == MissingLayer ? 0 : 1 << mirrorOnlyLayer;
            _reflectionCamera = new ReflectionCamera(reflectionCamera);
        }

        private void OnEnable()
        {
            Application.onBeforeRender += OnBeforeRender;
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        private void OnDisable()
        {
            Application.onBeforeRender -= OnBeforeRender;
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            ReleaseReflections();
        }

        private void OnBeforeRender()
        {
            ReleaseReflections();
            _viewerCamera = _viewerCameraFinder.Find(reflectionCamera);
            if (_viewerCamera == null)
            {
                return;
            }

            var candidates = _mirrorSelector.Select(_viewerCamera, _mirrors, maxRenderedMirrors, occluderLayers);
            for (int index = 0; index < candidates.Count; index++)
            {
                var candidate = candidates[index];
                var texture = _reflectionTextures.Get(_viewerCamera, candidate.Coverage, resolutionScale);
                _reflectionCamera.Render(_viewerCamera, candidate.Mirror, texture);
                _reflections.Add(candidate.Mirror, texture);
            }
        }

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            foreach (var mirror in _mirrors)
            {
                mirror.ShowFallback();
            }

            if (camera == reflectionCamera)
            {
                return;
            }

            if (camera.cameraType == CameraType.Game)
            {
                camera.cullingMask &= ~_mirrorOnlyMask;
            }

            if (camera != _viewerCamera)
            {
                return;
            }

            foreach (var (mirror, texture) in _reflections)
            {
                mirror.ShowReflection(texture);
            }
        }

        private void ReleaseReflections()
        {
            _reflectionTextures.ReleaseAll();
            _reflections.Clear();
        }
    }
}
