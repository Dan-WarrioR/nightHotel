using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Rendering.Anomalies
{
    public sealed class AnomalyPointTracker : MonoBehaviour
    {
        [SerializeField, Required] private AnomalyMaterials materials;
        [SerializeField, Required] private Transform target;
        [SerializeField] private Vector3 worldOffset;
        [SerializeField] private string positionProperty = string.Empty;
        [SerializeField] private string heightProperty = string.Empty;
        [SerializeField, BoxGroup("Direction")] private string directionProperty = string.Empty;
        [SerializeField, BoxGroup("Direction")] private Transform directionReference;

        private int _positionId;
        private int _heightId;
        private int _directionId;
        private bool _hasPosition;
        private bool _hasHeight;
        private bool _hasDirection;
        private Vector3 _targetLocalDirection;

#if UNITY_EDITOR
        private void OnValidate()
        {
            materials ??= GetComponent<AnomalyMaterials>();
        }
#endif

        private void Awake()
        {
            _hasPosition = !string.IsNullOrWhiteSpace(positionProperty);
            _hasHeight = !string.IsNullOrWhiteSpace(heightProperty);
            _hasDirection = !string.IsNullOrWhiteSpace(directionProperty);
            Debug.Assert(_hasPosition || _hasHeight || _hasDirection, $"{name}: anomaly point tracker drives no property.", this);
            Debug.Assert(!_hasDirection || directionReference, $"{name}: anomaly point tracker has a direction property but no direction reference.", this);
            _positionId = Shader.PropertyToID(positionProperty);
            _heightId = Shader.PropertyToID(heightProperty);
            _directionId = Shader.PropertyToID(directionProperty);
            if (_hasDirection)
            {
                _targetLocalDirection = Quaternion.Inverse(target.rotation) * directionReference.forward;
            }
        }

        private void LateUpdate()
        {
            if (!materials.IsSwapped)
            {
                return;
            }

            Vector3 point = target.position + worldOffset;
            if (_hasPosition)
            {
                materials.SetVector(_positionId, point);
            }

            if (_hasHeight)
            {
                materials.SetFloat(_heightId, point.y);
            }

            if (_hasDirection)
            {
                materials.SetVector(_directionId, target.rotation * _targetLocalDirection);
            }
        }
    }
}
