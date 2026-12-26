using Sirenix.OdinInspector;
using UnityEngine;
using VContainer;

namespace NightHotel.Features.Rendering
{
    public sealed class LookAwaySwap : MonoBehaviour
    {
        private const float Shown = 1f;
        private const float Hidden = 0f;
        private static readonly int SwapStrengthId = Shader.PropertyToID("_SwapStrength");
        private static readonly int PeripheralOnlyId = Shader.PropertyToID("_PeripheralOnly");

        [SerializeField, Required] private Renderer targetRenderer;
        [SerializeField, Range(20f, 90f)] private float lookAwayAngle = 60f;
        [SerializeField, Range(1f, 30f)] private float lookBackMargin = 12f;

        public bool IsArmed { get; private set; }
        public bool IsSwapped { get; private set; }

        private Transform _view;
        private MaterialPropertyBlock _propertyBlock;
        private bool _isLookingAway;

#if UNITY_EDITOR
        private void OnValidate()
        {
            targetRenderer ??= GetComponent<Renderer>();
        }
#endif

        [Inject]
        public void Construct(Camera viewCamera)
        {
            _view = viewCamera.transform;
        }

        public void Arm()
        {
            IsArmed = true;
            _isLookingAway = IsLookingAway(false);
        }

        public void Disarm()
        {
            IsArmed = false;
            SetSwapped(false);
        }

        public void Toggle()
        {
            if (IsArmed)
            {
                Disarm();
                return;
            }

            Arm();
        }

        private void Awake()
        {
            _propertyBlock = new MaterialPropertyBlock();
            Apply();
        }

        private void Update()
        {
            if (!IsArmed || !_view)
            {
                return;
            }

            bool isLookingAway = IsLookingAway(_isLookingAway);
            if (isLookingAway && !_isLookingAway)
            {
                SetSwapped(!IsSwapped);
            }

            _isLookingAway = isLookingAway;
        }

        private bool IsLookingAway(bool wasLookingAway)
        {
            if (!_view)
            {
                return false;
            }

            float angle = Vector3.Angle(_view.forward, targetRenderer.bounds.center - _view.position);
            float threshold = wasLookingAway ? lookAwayAngle - lookBackMargin : lookAwayAngle;
            return angle > threshold;
        }

        private void SetSwapped(bool isSwapped)
        {
            IsSwapped = isSwapped;
            Apply();
        }

        private void Apply()
        {
            targetRenderer.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetFloat(PeripheralOnlyId, Hidden);
            _propertyBlock.SetFloat(SwapStrengthId, IsSwapped ? Shown : Hidden);
            targetRenderer.SetPropertyBlock(_propertyBlock);
        }
    }
}
