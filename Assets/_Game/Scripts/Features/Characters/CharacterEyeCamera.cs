using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters
{
    [DefaultExecutionOrder(50)]
    public sealed class CharacterEyeCamera : MonoBehaviour
    {
        [SerializeField, Required, FoldoutGroup("References")] private Transform cameraTarget;
        [SerializeField, Required, FoldoutGroup("References")] private Transform leftEye;
        [SerializeField, Required, FoldoutGroup("References")] private Transform rightEye;
        [SerializeField, BoxGroup("Eyes")] private float eyeForwardOffset;
        [SerializeField, BoxGroup("Eyes")] private float eyeSmoothTime = 0.04f;
        [SerializeField, BoxGroup("Eyes")] private float eyeHeightSmoothTime = 0.2f;

        private Vector3 _eyeVelocity;
        private float _eyeHeightVelocity;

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
