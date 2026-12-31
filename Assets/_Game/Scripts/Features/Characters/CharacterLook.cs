using PrimeTween;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters
{
    [DefaultExecutionOrder(-100)]
    public sealed class CharacterLook : MonoBehaviour
    {
        private const float MinTurnDistance = 0.01f;

        [SerializeField, Required, FoldoutGroup("References")] private Transform cameraTarget;
        [SerializeField, BoxGroup("Rotation"), MinMaxSlider(-89f, 89f, true)] private Vector2 pitchLimits = new(-80f, 80f);
        [SerializeField, BoxGroup("Rotation")] private float rotationSharpness = 30f;
        [SerializeField, BoxGroup("Rotation")] private float pitchLimitDegreesPerSecond = 150f;
        [SerializeField, BoxGroup("Turn"), Range(0.05f, 3f)] private float turnDuration = 0.8f;
        [SerializeField, BoxGroup("Turn")] private Ease turnEase = Ease.InOutSine;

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
        private Tween _turnTween;
        private float _turnStartYaw;
        private float _turnYawDelta;
        private float _turnStartPitch;
        private float _turnGoalPitch;

#if UNITY_EDITOR
        private void OnValidate()
        {
            pitchLimitDegreesPerSecond = Mathf.Max(0.01f, pitchLimitDegreesPerSecond);
        }
#endif

        public void AddRotation(float yawDegrees, float pitchDegrees)
        {
            if (!_turnTween.isAlive)
            {
                _targetYaw += yawDegrees;
                if (_isYawLimited)
                {
                    float yawOffset = Mathf.Clamp(Mathf.DeltaAngle(_yawLimitCenter, _targetYaw), -_maxYawOffset, _maxYawOffset);
                    _targetYaw = _yawLimitCenter + yawOffset;
                }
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

        public void ReleaseYawLimit()
        {
            _isYawLimited = false;
        }

        public void TurnTowards(Transform target)
        {
            if (!target)
            {
                Debug.LogError($"{name}: cannot turn towards a missing target.", this);
                return;
            }

            Vector3 direction = target.position - cameraTarget.position;
            float horizontalDistance = new Vector2(direction.x, direction.z).magnitude;
            if (direction.magnitude < MinTurnDistance)
            {
                return;
            }

            float goalYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            if (_isYawLimited)
            {
                goalYaw = _yawLimitCenter + Mathf.Clamp(Mathf.DeltaAngle(_yawLimitCenter, goalYaw), -_maxYawOffset, _maxYawOffset);
            }

            float goalPitch = -Mathf.Atan2(direction.y, horizontalDistance) * Mathf.Rad2Deg;
            StartTurn(goalYaw, goalPitch);
        }

        public void TurnToYaw(float goalYaw)
        {
            if (_isYawLimited)
            {
                goalYaw = _yawLimitCenter + Mathf.Clamp(Mathf.DeltaAngle(_yawLimitCenter, goalYaw), -_maxYawOffset, _maxYawOffset);
            }

            StartTurn(goalYaw, _targetPitch);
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

        private void OnDisable()
        {
            _turnTween.Stop();
        }

        private void StartTurn(float goalYaw, float goalPitch)
        {
            _turnStartYaw = _targetYaw;
            _turnYawDelta = Mathf.DeltaAngle(_targetYaw, goalYaw);
            _turnStartPitch = _targetPitch;
            _turnGoalPitch = Mathf.Clamp(goalPitch, Mathf.Max(_baseMinPitch, _activeMinPitch), Mathf.Min(_baseMaxPitch, _activeMaxPitch));
            _turnTween.Stop();
            _turnTween = Tween.Custom(this, 0f, 1f, turnDuration, (look, progress) => look.ApplyTurn(progress), turnEase);
        }

        private void ApplyTurn(float progress)
        {
            _targetYaw = _turnStartYaw + _turnYawDelta * progress;
            _targetPitch = Mathf.Lerp(_turnStartPitch, _turnGoalPitch, progress);
        }
    }
}