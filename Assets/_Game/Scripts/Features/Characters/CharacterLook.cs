using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters
{
    [DefaultExecutionOrder(-100)]
    public sealed class CharacterLook : MonoBehaviour
    {
        [SerializeField, Required, FoldoutGroup("References")] private Transform cameraTarget;
        [SerializeField, BoxGroup("Rotation"), MinMaxSlider(-89f, 89f, true)] private Vector2 pitchLimits = new(-80f, 80f);
        [SerializeField, BoxGroup("Rotation")] private float rotationSharpness = 30f;
        [SerializeField, BoxGroup("Rotation")] private float pitchLimitDegreesPerSecond = 150f;

        public Quaternion LookRotation => Quaternion.Euler(_pitch, _yaw, 0f);
        public Transform CameraTarget => cameraTarget;
        public float Pitch => _pitch;

        private float _targetYaw;
        private float _yaw;
        private float _targetPitch;
        private float _pitch;
        private bool _isYawLimited;
        private float _yawLimitCenter;
        private float _maxYawOffset;
        private bool _isPitchLimited;
        private float _requestedMinPitch;
        private float _requestedMaxPitch;
        private float _activeMinPitch;
        private float _activeMaxPitch;
        private float _baseMinPitch;
        private float _baseMaxPitch;

#if UNITY_EDITOR
        private void OnValidate()
        {
            pitchLimitDegreesPerSecond = Mathf.Max(0.01f, pitchLimitDegreesPerSecond);
        }
#endif

        public void AddRotation(float yawDegrees, float pitchDegrees)
        {
            _targetYaw += yawDegrees;
            if (_isYawLimited)
            {
                float yawOffset = Mathf.Clamp(Mathf.DeltaAngle(_yawLimitCenter, _targetYaw), -_maxYawOffset, _maxYawOffset);
                _targetYaw = _yawLimitCenter + yawOffset;
            }

            _targetPitch = Mathf.Clamp(_targetPitch - pitchDegrees, Mathf.Max(_baseMinPitch, _activeMinPitch), Mathf.Min(_baseMaxPitch, _activeMaxPitch));
        }

        public void LimitPitch(float maxUpDegrees, float maxDownDegrees)
        {
            _requestedMinPitch = Mathf.Clamp(-maxUpDegrees, _baseMinPitch, _baseMaxPitch);
            _requestedMaxPitch = Mathf.Clamp(maxDownDegrees, _requestedMinPitch, _baseMaxPitch);
            if (!_isPitchLimited)
            {
                _activeMinPitch = Mathf.Min(_targetPitch, _requestedMinPitch);
                _activeMaxPitch = Mathf.Max(_targetPitch, _requestedMaxPitch);
            }

            _isPitchLimited = true;
        }

        public void ReleasePitchLimit()
        {
            _isPitchLimited = false;
        }

        public void SetBasePitchLimits(float maxUpDegrees, float maxDownDegrees)
        {
            _baseMinPitch = Mathf.Clamp(-maxUpDegrees, pitchLimits.x, pitchLimits.y);
            _baseMaxPitch = Mathf.Clamp(maxDownDegrees, _baseMinPitch, pitchLimits.y);
        }

        public void ResetBasePitchLimits()
        {
            _baseMinPitch = pitchLimits.x;
            _baseMaxPitch = pitchLimits.y;
        }

        public void FaceWithYawLimit(float centerYaw, float maxYawOffset)
        {
            LimitYaw(centerYaw, maxYawOffset);
            _yaw = _targetYaw = centerYaw;
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
        }

        public void LimitYaw(float centerYaw, float maxYawOffset)
        {
            Debug.Assert(maxYawOffset >= 0f && maxYawOffset < 180f, "Yaw limit must be within [0, 180).", this);
            _isYawLimited = true;
            _yawLimitCenter = centerYaw;
            _maxYawOffset = maxYawOffset;
            _targetYaw = centerYaw + Mathf.Clamp(Mathf.DeltaAngle(centerYaw, _targetYaw), -maxYawOffset, maxYawOffset);
        }

        private void Awake()
        {
            _yaw = _targetYaw = transform.eulerAngles.y;
            _activeMinPitch = pitchLimits.x;
            _activeMaxPitch = pitchLimits.y;
            ResetBasePitchLimits();
        }

        private void Update()
        {
            float limitStep = pitchLimitDegreesPerSecond * Time.deltaTime;
            _activeMinPitch = Mathf.MoveTowards(_activeMinPitch, _isPitchLimited ? _requestedMinPitch : _baseMinPitch, limitStep);
            _activeMaxPitch = Mathf.MoveTowards(_activeMaxPitch, _isPitchLimited ? _requestedMaxPitch : _baseMaxPitch, limitStep);
            _targetPitch = Mathf.Clamp(_targetPitch, _activeMinPitch, _activeMaxPitch);
            float blend = 1f - Mathf.Exp(-rotationSharpness * Time.deltaTime);
            _yaw = Mathf.Lerp(_yaw, _targetYaw, blend);
            _pitch = Mathf.Lerp(_pitch, _targetPitch, blend);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            cameraTarget.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }
    }
}