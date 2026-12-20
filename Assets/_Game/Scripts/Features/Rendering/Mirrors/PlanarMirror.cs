using Sirenix.OdinInspector;
using UnityEngine;
using VContainer;

namespace NightHotel.Features.Rendering.Mirrors
{
    public sealed class PlanarMirror : MonoBehaviour
    {
        public const int SurfaceCornerCount = 4;

        private const float HiddenReflectionWeight = 0f;
        private const float VisibleReflectionWeight = 1f;
        private const float QuadHalfExtent = 0.5f;

        private static readonly int ReflectionTextureId = Shader.PropertyToID("_ReflectionTex");
        private static readonly int ReflectionWeightId = Shader.PropertyToID("_ReflectionWeight");
        private static readonly Matrix4x4 FlipDepth = Matrix4x4.Scale(new Vector3(1f, 1f, -1f));

        [SerializeField, Required] private MeshRenderer surface;
        [SerializeField] private LayerMask reflectedLayers = ~0;
        [SerializeField] private float maxRenderDistance = 20f;
        [SerializeField] private float clipPlaneOffset = 0.02f;

        public Vector3 PlanePosition => surface.transform.position;
        public Vector3 PlaneNormal => transform.forward;
        public Bounds SurfaceBounds => surface.bounds;
        public int ReflectedLayers => reflectedLayers;
        public float MaxRenderDistance => maxRenderDistance;
        public float ClipPlaneOffset => clipPlaneOffset;

        public Matrix4x4 ReflectionMatrix
        {
            get
            {
                var mirrorToWorld = Matrix4x4.TRS(PlanePosition, transform.rotation, Vector3.one);
                return mirrorToWorld * FlipDepth * mirrorToWorld.inverse;
            }
        }

        private MirrorRenderer _mirrorRenderer;
        private MaterialPropertyBlock _propertyBlock;
        private bool _isShowingReflection;

        [Inject]
        public void Construct(MirrorRenderer mirrorRenderer)
        {
            _mirrorRenderer = mirrorRenderer;
            if (isActiveAndEnabled)
            {
                _mirrorRenderer.Register(this);
            }
        }

        public void GetSurfaceCorners(Vector3[] worldCorners)
        {
            Debug.Assert(worldCorners.Length >= SurfaceCornerCount, $"{name}: the corner buffer needs {SurfaceCornerCount} entries.");
            Transform surfaceTransform = surface.transform;
            Vector3 center = surfaceTransform.position;
            Vector3 halfRight = surfaceTransform.right * (surfaceTransform.lossyScale.x * QuadHalfExtent);
            Vector3 halfUp = surfaceTransform.up * (surfaceTransform.lossyScale.y * QuadHalfExtent);

            worldCorners[0] = center - halfRight - halfUp;
            worldCorners[1] = center + halfRight - halfUp;
            worldCorners[2] = center - halfRight + halfUp;
            worldCorners[3] = center + halfRight + halfUp;
        }

        public bool IsFacing(Vector3 viewerPosition)
        {
            return Vector3.Dot(viewerPosition - PlanePosition, PlaneNormal) > 0f;
        }

        public void ShowReflection(RenderTexture reflectionTexture)
        {
            _propertyBlock ??= new MaterialPropertyBlock();
            _propertyBlock.SetTexture(ReflectionTextureId, reflectionTexture);
            _propertyBlock.SetFloat(ReflectionWeightId, VisibleReflectionWeight);
            surface.SetPropertyBlock(_propertyBlock);
            _isShowingReflection = true;
        }

        public void ShowFallback()
        {
            if (!_isShowingReflection)
            {
                return;
            }

            _propertyBlock.SetTexture(ReflectionTextureId, Texture2D.blackTexture);
            _propertyBlock.SetFloat(ReflectionWeightId, HiddenReflectionWeight);
            surface.SetPropertyBlock(_propertyBlock);
            _isShowingReflection = false;
        }

        private void OnEnable()
        {
            if (_mirrorRenderer != null)
            {
                _mirrorRenderer.Register(this);
            }
        }

        private void OnDisable()
        {
            if (_mirrorRenderer != null)
            {
                _mirrorRenderer.Unregister(this);
            }

            ShowFallback();
        }
    }
}
