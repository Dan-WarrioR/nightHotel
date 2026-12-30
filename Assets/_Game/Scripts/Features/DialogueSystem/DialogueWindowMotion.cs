using NightHotel.GameData.DialogueSystem;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.DialogueSystem
{
    public sealed class DialogueWindowMotion : MonoBehaviour
    {
        private const float MinViewDistance = 0.12f;
        private const float BoxDepth = 0.04f;
        private const int PullSearchIterations = 8;

        [SerializeField, BoxGroup("Follow")] private float followSmoothTime = 0.25f;
        [SerializeField, BoxGroup("Follow")] private float turnSharpness = 10f;
        [SerializeField, BoxGroup("Follow")] private Vector3 spawnOffset = new(0f, 0.2f, 0f);
        [SerializeField, BoxGroup("Follow"), Range(0f, 90f)] private float recenterAngle = 30f;
        [SerializeField, BoxGroup("Obstacles")] private LayerMask obstacleLayers = 1;
        [SerializeField, BoxGroup("Obstacles")] private float obstacleProbeRadius = 0.08f;

        private Transform _anchor;
        private Transform _view;
        private DialogueWindowPlacement _placement;
        private Vector3 _targetPosition;
        private Vector3 _viewOffset;
        private Vector3 _velocity;
        private Vector2 _boundsCenter;
        private Vector2 _boundsSize;
        private float _scale = 1f;
        private float _scaleVelocity;
        private float _baseScale = 1f;

        public void SetBounds(Vector2 center, Vector2 size)
        {
            _boundsCenter = center;
            _boundsSize = size;
        }

        public void Attach(Transform anchor, DialogueWindowPlacement placement, Transform view, float baseScale = 1f)
        {
            Debug.Assert(anchor, "Dialogue window anchor is missing.", this);
            Debug.Assert(view, "Dialogue view is missing.", this);
            Debug.Assert(baseScale > 0f, "Dialogue window scale must be positive.", this);
            _baseScale = baseScale;
            _anchor = anchor;
            _view = view;
            _placement = placement;
            _targetPosition = anchor.position;
            _viewOffset = anchor.position - view.position;
            _velocity = Vector3.zero;
            _scaleVelocity = 0f;
            var (spawnPosition, spawnScale) = FindClearPlacement(anchor.position + spawnOffset * _baseScale);
            _scale = spawnScale;
            transform.SetPositionAndRotation(spawnPosition, GetFacingRotation(spawnPosition));
            transform.localScale = Vector3.one * (_scale * _baseScale);
        }

        private void LateUpdate()
        {
            if (!_view)
            {
                return;
            }

            UpdateTargetPosition();
            var (clearPosition, clearScale) = FindClearPlacement(_targetPosition);
            Vector3 position = Vector3.SmoothDamp(transform.position, clearPosition, ref _velocity, followSmoothTime);
            _scale = Mathf.SmoothDamp(_scale, clearScale, ref _scaleVelocity, followSmoothTime);
            float turnBlend = 1f - Mathf.Exp(-turnSharpness * Time.deltaTime);
            Quaternion rotation = Quaternion.Slerp(transform.rotation, GetFacingRotation(position), turnBlend);
            transform.SetPositionAndRotation(position, rotation);
            transform.localScale = Vector3.one * (_scale * _baseScale);
        }

        private void UpdateTargetPosition()
        {
            switch (_placement)
            {
                case DialogueWindowPlacement.FollowAnchor when _anchor:
                    _targetPosition = _anchor.position;
                    break;
                case DialogueWindowPlacement.FollowViewPosition:
                    KeepOffsetInFrontOfView();
                    _targetPosition = _view.position + _viewOffset;
                    break;
            }
        }

        private void KeepOffsetInFrontOfView()
        {
            Vector3 viewForward = Vector3.ProjectOnPlane(_view.forward, Vector3.up);
            Vector3 flatOffset = Vector3.ProjectOnPlane(_viewOffset, Vector3.up);
            if (viewForward.sqrMagnitude <= Mathf.Epsilon || flatOffset.sqrMagnitude <= Mathf.Epsilon)
            {
                return;
            }

            float angle = Vector3.SignedAngle(flatOffset, viewForward, Vector3.up);
            float excessAngle = Mathf.Abs(angle) - recenterAngle;
            if (excessAngle > 0f)
            {
                _viewOffset = Quaternion.AngleAxis(Mathf.Sign(angle) * excessAngle, Vector3.up) * _viewOffset;
            }
        }

        private (Vector3 Position, float Scale) FindClearPlacement(Vector3 desiredPosition)
        {
            Quaternion facing = GetFacingRotation(desiredPosition);
            if (IsClear(desiredPosition, facing, 1f))
            {
                return (desiredPosition, 1f);
            }

            Vector3 viewPosition = _view.position;
            Vector3 toDesired = desiredPosition - viewPosition;
            float desiredDistance = toDesired.magnitude;
            if (desiredDistance <= MinViewDistance)
            {
                return (desiredPosition, 1f);
            }

            Vector3 direction = toDesired / desiredDistance;
            float clearDistance = MinViewDistance;
            float blockedDistance = desiredDistance;
            for (int iteration = 0; iteration < PullSearchIterations; iteration++)
            {
                float distance = (clearDistance + blockedDistance) * 0.5f;
                if (IsClear(viewPosition + direction * distance, facing, distance / desiredDistance))
                {
                    clearDistance = distance;
                }
                else
                {
                    blockedDistance = distance;
                }
            }

            return (viewPosition + direction * clearDistance, clearDistance / desiredDistance);
        }

        private bool IsClear(Vector3 position, Quaternion facing, float scale)
        {
            float worldScale = scale * _baseScale;
            Vector3 boxCenter = position + facing * (_boundsCenter * worldScale);
            Vector3 halfExtents = new(_boundsSize.x * 0.5f * worldScale, _boundsSize.y * 0.5f * worldScale, BoxDepth);
            if (Physics.CheckBox(boxCenter, halfExtents, facing, obstacleLayers, QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            Vector3 toBox = boxCenter - _view.position;
            float distance = toBox.magnitude;
            return distance <= MinViewDistance
                || !Physics.SphereCast(_view.position, obstacleProbeRadius, toBox / distance, out _, distance, obstacleLayers, QueryTriggerInteraction.Ignore);
        }

        private Quaternion GetFacingRotation(Vector3 position)
        {
            Vector3 viewDirection = position - _view.position;
            return viewDirection.sqrMagnitude > Mathf.Epsilon ? Quaternion.LookRotation(viewDirection, Vector3.up) : transform.rotation;
        }
    }
}
