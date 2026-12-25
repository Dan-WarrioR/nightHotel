using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters
{
    [DefaultExecutionOrder(-100)]
    public sealed class CharacterLook : MonoBehaviour
    {
        [SerializeField, Required, FoldoutGroup("References")] private Transform cameraTarget;
        [SerializeField, Required, FoldoutGroup("References")] private Transform leftEye;
        [SerializeField, Required, FoldoutGroup("References")] private Transform rightEye;
        [SerializeField, BoxGroup("Rotation"), MinMaxSlider(-89f, 89f, true)] private Vector2 pitchLimits = new(-80f, 80f);
        [SerializeField, BoxGroup("Rotation")] private float rotationSharpness = 30f;
        [SerializeField, BoxGroup("Eyes")] private float eyeForwardOffset;
        [SerializeField, BoxGroup("Eyes")] private float eyeSmoothTime = 0.04f;
        [SerializeField, BoxGroup("Eyes")] private float eyeHeightSmoothTime = 0.2f;

        public Quaternion LookRotation => Quaternion.Euler(_pitch, _yaw, 0f);
        public Transform CameraTarget => cameraTarget;

        private float _targetYaw;
        private float _yaw;
        private float _targetPitch;
        private float _pitch;
        private Vector3 _eyeVelocity;
        private float _eyeHeightVelocity;
        private bool _isYawLimited;
        private float _yawLimitCenter;
        private float _maxYawOffset;

        public void AddRotation(float yawDegrees, float pitchDegrees)
        {
            _targetYaw += yawDegrees;
            if (_isYawLimited)
            {
                float yawOffset = Mathf.Clamp(Mathf.DeltaAngle(_yawLimitCenter, _targetYaw), -_maxYawOffset, _maxYawOffset);
                _targetYaw = _yawLimitCenter + yawOffset;
            }

            _targetPitch = Mathf.Clamp(_targetPitch - pitchDegrees, pitchLimits.x, pitchLimits.y);
        }

        public void FaceWithYawLimit(float centerYaw, float maxYawOffset)
        {
            Debug.Assert(maxYawOffset >= 0f && maxYawOffset < 180f, "Yaw limit must be within [0, 180).", this);
            _isYawLimited = true;
            _yawLimitCenter = centerYaw;
            _maxYawOffset = maxYawOffset;
            _yaw = _targetYaw = centerYaw;
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
        }

        private void Awake()
        {
            _yaw = _targetYaw = transform.eulerAngles.y;
        }

        private void Update()
        {
            float blend = 1f - Mathf.Exp(-rotationSharpness * Time.deltaTime);
            _yaw = Mathf.Lerp(_yaw, _targetYaw, blend);
            _pitch = Mathf.Lerp(_pitch, _targetPitch, blend);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            cameraTarget.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        private void LateUpdate()
        {
            Vector3 eyeWorldPosition = (leftEye.position + rightEye.position) * 0.5f;
            Vector3 targetLocalPosition = transform.InverseTransformPoint(eyeWorldPosition) + new Vector3(0f, 0f, eyeForwardOffset);
            Vector3 currentLocalPosition = cameraTarget.localPosition;
            Vector3 horizontalPosition = Vector3.SmoothDamp(
                new Vector3(currentLocalPosition.x, 0f, currentLocalPosition.z),
                new Vector3(targetLocalPosition.x, 0f, targetLocalPosition.z),
                ref _eyeVelocity,
                eyeSmoothTime);
            float height = Mathf.SmoothDamp(currentLocalPosition.y, targetLocalPosition.y, ref _eyeHeightVelocity, eyeHeightSmoothTime);
            cameraTarget.localPosition = new Vector3(horizontalPosition.x, height, horizontalPosition.z);
        }
    }
}