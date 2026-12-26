using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Doors
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class DoorSwing : MonoBehaviour
    {
        public enum OpenDirection
        {
            Both,
            LeafForward,
            LeafBackward,
        }

        private readonly struct PushSource
        {
            public PushSource(Vector3 point, float clearance, bool canBlockOpening)
            {
                Point = point;
                Clearance = clearance;
                CanBlockOpening = canBlockOpening;
            }

            public Vector3 Point { get; }
            public float Clearance { get; }
            public bool CanBlockOpening { get; }
        }

        private const float SettledAngle = 0.05f;
        private const float HingeScaleTolerance = 0.001f;
        private const float MaxBlockedHalfAngle = 90f;
        private const float GizmoLineThickness = 2f;
        private const float GizmoLabelHeight = 0.1f;
        private const float SideProbeAngle = 1f;
        private static readonly Color SwingRangeGizmoColor = new(1f, 1f, 1f, 0.08f);
        private static readonly Color ClosedGizmoColor = Color.white;
        private static readonly Color LimitGizmoColor = Color.red;
        private static readonly Color CurrentGizmoColor = Color.green;
        private static readonly Color ClearanceGizmoColor = Color.yellow;

        [SerializeField, Required, FoldoutGroup("References")] private BoxCollider presenceTrigger;
        [SerializeField, Required, FoldoutGroup("References")] private Transform hinge;
        [SerializeField, Required, FoldoutGroup("References")] private BoxCollider leafCollider;
        [SerializeField] private OpenDirection openDirection = OpenDirection.Both;
        [SerializeField, Range(10f, 180f)] private float maxOpenAngle = 100f;
        [SerializeField] private float pushDistance = 0.05f;
        [SerializeField] private float maxAngularSpeed = 300f;
        [SerializeField] private float closeTime = 0.6f;

        public bool IsLocked { get; set; }
        public bool IsClosed => _angle <= 0f;

        private readonly List<CharacterController> _pushers = new();
        private readonly List<PushSource> _pushSources = new();
        private Quaternion _closedLocalRotation;
        private float _leafYaw;
        private float _leafLength;
        private float _leafHalfThickness;
        private float _openSide;
        private float _angle;
        private float _closeVelocity;

#if UNITY_EDITOR
        private void OnValidate()
        {
            presenceTrigger ??= GetComponent<BoxCollider>();
        }
#endif

        public void PushFrom(Vector3 point, float clearance)
        {
            Debug.Assert(clearance > 0f, $"{name}: push clearance must be positive.", this);
            _pushSources.Add(new PushSource(point, clearance + _leafHalfThickness, false));
        }

        public bool OpensAwayFrom(Vector3 point)
        {
            return IsSideAllowed(GetPushSide(point), _leafYaw);
        }

        private void Awake()
        {
            Debug.Assert(presenceTrigger.isTrigger, $"{name}: presence collider must be a trigger.", this);
            Debug.Assert((hinge.lossyScale - Vector3.one).sqrMagnitude < HingeScaleTolerance, $"{name}: hinge must not be scaled.", this);
            _closedLocalRotation = hinge.localRotation;
            MeasureLeaf(out _leafYaw, out _leafLength, out _leafHalfThickness);
            Debug.Assert(_leafLength > 0f, $"{name}: leaf center must be offset from the hinge axis.", this);
        }

        private void OnDisable()
        {
            _pushers.Clear();
            _pushSources.Clear();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other is CharacterController controller && !_pushers.Contains(controller))
            {
                _pushers.Add(controller);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (other is CharacterController controller)
            {
                _pushers.Remove(controller);
            }
        }

        private void Update()
        {
            _pushers.RemoveAll(controller => controller == null);
            foreach (var controller in _pushers)
            {
                Vector3 bodyCenter = controller.transform.TransformPoint(controller.center);
                _pushSources.Add(new PushSource(bodyCenter, controller.radius + controller.skinWidth + pushDistance + _leafHalfThickness, true));
            }

            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f || IsLocked || (_pushSources.Count == 0 && _angle <= 0f))
            {
                _pushSources.Clear();
                return;
            }

            Quaternion closedRotation = GetClosedWorldRotation();
            if (_openSide == 0f)
            {
                _openSide = ChooseOpenSide(closedRotation);
            }

            float lowerBound = 0f;
            float upperBound = maxOpenAngle;
            if (_openSide != 0f)
            {
                foreach (var source in _pushSources)
                {
                    ApplyClearance(source, closedRotation, _openSide, ref lowerBound, ref upperBound);
                }
            }

            _pushSources.Clear();

            float targetAngle = Mathf.Min(lowerBound, maxOpenAngle);
            float angle;
            if (targetAngle > _angle)
            {
                angle = targetAngle;
                _closeVelocity = 0f;
            }
            else
            {
                angle = Mathf.SmoothDamp(_angle, targetAngle, ref _closeVelocity, closeTime, maxAngularSpeed, deltaTime);
            }

            angle = Mathf.Clamp(Mathf.Min(angle, upperBound), targetAngle, maxOpenAngle);
            _angle = Mathf.MoveTowards(_angle, angle, maxAngularSpeed * deltaTime);
            if (_angle <= SettledAngle && targetAngle <= 0f)
            {
                _angle = 0f;
                _openSide = 0f;
                _closeVelocity = 0f;
            }

            hinge.localRotation = _closedLocalRotation * Quaternion.AngleAxis(_openSide * _angle, Vector3.up);
        }

        private float ChooseOpenSide(Quaternion closedRotation)
        {
            foreach (var source in _pushSources)
            {
                float side = GetYaw(source.Point, closedRotation, out _) > 0f ? -1f : 1f;
                if (!IsSideAllowed(side, _leafYaw))
                {
                    continue;
                }

                float lowerBound = 0f;
                float upperBound = maxOpenAngle;
                ApplyClearance(source, closedRotation, side, ref lowerBound, ref upperBound);
                if (lowerBound > 0f)
                {
                    return side;
                }
            }

            return 0f;
        }

        private void ApplyClearance(PushSource source, Quaternion closedRotation, float side, ref float lowerBound, ref float upperBound)
        {
            float sourceAngle = side * GetYaw(source.Point, closedRotation, out float distance);
            if (distance >= _leafLength + source.Clearance)
            {
                return;
            }

            float blockedHalfAngle = GetBlockedHalfAngle(distance, source.Clearance);
            if (sourceAngle <= _angle)
            {
                lowerBound = Mathf.Max(lowerBound, sourceAngle + blockedHalfAngle);
            }
            else if (source.CanBlockOpening)
            {
                upperBound = Mathf.Min(upperBound, sourceAngle - blockedHalfAngle);
            }
        }

        private float GetYaw(Vector3 point, Quaternion closedRotation, out float distance)
        {
            Vector3 localPoint = Quaternion.Inverse(closedRotation) * (point - hinge.position);
            var planarOffset = new Vector2(localPoint.x, localPoint.z);
            distance = planarOffset.magnitude;
            return Mathf.DeltaAngle(_leafYaw, Mathf.Atan2(planarOffset.x, planarOffset.y) * Mathf.Rad2Deg);
        }

        private float GetBlockedHalfAngle(float distance, float clearance)
        {
            if (distance <= clearance)
            {
                return MaxBlockedHalfAngle;
            }

            float distanceSqr = distance * distance;
            float clearanceSqr = clearance * clearance;
            float leafLengthSqr = _leafLength * _leafLength;
            if (distanceSqr <= leafLengthSqr + clearanceSqr)
            {
                return Mathf.Asin(clearance / distance) * Mathf.Rad2Deg;
            }

            float tipCosine = (distanceSqr + leafLengthSqr - clearanceSqr) / (2f * distance * _leafLength);
            return Mathf.Acos(Mathf.Clamp(tipCosine, -1f, 1f)) * Mathf.Rad2Deg;
        }

        private Quaternion GetClosedWorldRotation()
        {
            var hingeParent = hinge.parent;
            Quaternion parentRotation = hingeParent != null ? hingeParent.rotation : Quaternion.identity;
            return parentRotation * _closedLocalRotation;
        }

        private float GetPushSide(Vector3 point)
        {
            return GetYaw(point, GetClosedWorldRotation(), out _) > 0f ? -1f : 1f;
        }

        private bool IsSideAllowed(float side, float leafYaw)
        {
            if (openDirection == OpenDirection.Both)
            {
                return true;
            }

            Vector3 closedDirection = Quaternion.AngleAxis(leafYaw, Vector3.up) * Vector3.forward;
            Vector3 openingMotion = Quaternion.AngleAxis(side * SideProbeAngle, Vector3.up) * closedDirection - closedDirection;
            Vector3 leafForward = Quaternion.Inverse(hinge.rotation) * leafCollider.transform.forward;
            bool opensTowardLeafForward = Vector3.Dot(openingMotion, leafForward) > 0f;
            return opensTowardLeafForward == (openDirection == OpenDirection.LeafForward);
        }

        private void MeasureLeaf(out float leafYaw, out float leafLength, out float leafHalfThickness)
        {
            var leafTransform = leafCollider.transform;
            Vector3 leafCenter = hinge.InverseTransformPoint(leafTransform.TransformPoint(leafCollider.center));
            var planarLeafCenter = new Vector2(leafCenter.x, leafCenter.z);
            leafYaw = Mathf.Atan2(planarLeafCenter.x, planarLeafCenter.y) * Mathf.Rad2Deg;
            leafLength = planarLeafCenter == Vector2.zero ? 0f : planarLeafCenter.magnitude + leafCollider.size.x * leafTransform.lossyScale.x * 0.5f;
            leafHalfThickness = leafCollider.size.z * leafTransform.lossyScale.z * 0.5f;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (hinge == null || leafCollider == null)
            {
                return;
            }

            MeasureLeaf(out float leafYaw, out float leafLength, out float leafHalfThickness);
            Quaternion closedRotation = Application.isPlaying ? GetClosedWorldRotation() : hinge.rotation;
            Vector3 origin = hinge.position;
            Vector3 up = closedRotation * Vector3.up;
            Vector3 closedDirection = closedRotation * Quaternion.AngleAxis(leafYaw, Vector3.up) * Vector3.forward;

            float minAngle = IsSideAllowed(-1f, leafYaw) ? -maxOpenAngle : 0f;
            float maxAngle = IsSideAllowed(1f, leafYaw) ? maxOpenAngle : 0f;
            UnityEditor.Handles.color = SwingRangeGizmoColor;
            UnityEditor.Handles.DrawSolidArc(origin, up, Quaternion.AngleAxis(minAngle, up) * closedDirection, maxAngle - minAngle, leafLength);
            DrawLeafGizmo(origin, up, closedDirection, 0f, leafLength, ClosedGizmoColor);
            DrawLeafGizmo(origin, up, closedDirection, maxAngle, leafLength, LimitGizmoColor);
            DrawLeafGizmo(origin, up, closedDirection, minAngle, leafLength, LimitGizmoColor);
            if (!Application.isPlaying)
            {
                return;
            }

            float currentAngle = _openSide * _angle;
            DrawLeafGizmo(origin, up, closedDirection, currentAngle, leafLength, CurrentGizmoColor);
            Vector3 labelPosition = origin + Quaternion.AngleAxis(currentAngle, up) * closedDirection * leafLength + up * GizmoLabelHeight;
            UnityEditor.Handles.Label(labelPosition, $"{currentAngle:F0}°");

            UnityEditor.Handles.color = ClearanceGizmoColor;
            foreach (var controller in _pushers)
            {
                if (controller == null)
                {
                    continue;
                }

                Vector3 bodyCenter = controller.transform.TransformPoint(controller.center);
                Vector3 floorCenter = bodyCenter - up * Vector3.Dot(bodyCenter - origin, up);
                float clearance = controller.radius + controller.skinWidth + pushDistance + leafHalfThickness;
                UnityEditor.Handles.DrawWireDisc(floorCenter, up, clearance, GizmoLineThickness);
            }
        }

        private static void DrawLeafGizmo(Vector3 origin, Vector3 up, Vector3 closedDirection, float angle, float leafLength, Color color)
        {
            UnityEditor.Handles.color = color;
            UnityEditor.Handles.DrawLine(origin, origin + Quaternion.AngleAxis(angle, up) * closedDirection * leafLength, GizmoLineThickness);
        }
#endif
    }
}
