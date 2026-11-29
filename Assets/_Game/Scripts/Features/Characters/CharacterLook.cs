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

        public Quaternion LookRotation => Quaternion.Euler(_pitch, _yaw, 0f);
        public Transform CameraTarget => cameraTarget;

        private float _targetYaw;
        private float _yaw;
        private float _targetPitch;
        private float _pitch;
        private Vector3 _eyeVelocity;

        public void AddRotation(float yawDegrees, float pitchDegrees)
        {
            _targetYaw += yawDegrees;
            _targetPitch = Mathf.Clamp(_targetPitch - pitchDegrees, pitchLimits.x, pitchLimits.y);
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
            cameraTarget.localPosition = Vector3.SmoothDamp(cameraTarget.localPosition, targetLocalPosition, ref _eyeVelocity, eyeSmoothTime);
        }
    }
}