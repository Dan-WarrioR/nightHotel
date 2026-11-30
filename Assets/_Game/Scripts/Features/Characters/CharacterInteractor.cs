using System.Collections.Generic;
using NightHotel.Features.Interaction;
using NightHotel.GameData.Tags;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters
{
    [RequireComponent(typeof(Character), typeof(CharacterLook))]
    public sealed class CharacterInteractor : MonoBehaviour
    {
        private const int MaxSphereHits = 8;
        private const float LineOfSightTolerance = 0.01f;

        [SerializeField, Required, FoldoutGroup("References")] private Character character;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterLook look;
        [SerializeField, Required, FoldoutGroup("References")] private GameTagEventBusAsset eventBus;
        [SerializeField, BoxGroup("Trace")] private float traceDistance = 2.5f;
        [SerializeField, BoxGroup("Trace"), Range(0f, 0.5f)] private float traceRadius = 0.15f;
        [SerializeField, BoxGroup("Trace")] private LayerMask traceLayers = Physics.DefaultRaycastLayers;
        [SerializeField, BoxGroup("Trace")] private LayerMask interactableLayers;

        private readonly List<IInteractionFocusListener> _focusListeners = new();
        private readonly RaycastHit[] _sphereHits = new RaycastHit[MaxSphereHits];
        private Collider _tracedCollider;
        private IInteractable _tracedInteractable;
        private IInteractable _focusedInteractable;

#if UNITY_EDITOR
        private void OnValidate()
        {
            character ??= GetComponent<Character>();
            look ??= GetComponent<CharacterLook>();
        }
#endif

        public bool TryInteract()
        {
            if (!CanInteractWith(_focusedInteractable))
            {
                return false;
            }

            _focusedInteractable.Interact(character);
            eventBus.Raise(GameTag.Interaction_Interacted);
            return true;
        }

        private void Update()
        {
            IInteractable tracedInteractable = TraceInteractable();
            if (tracedInteractable == _focusedInteractable)
            {
                return;
            }

            EndFocus();
            StartFocus(tracedInteractable);
        }

        private void OnDisable()
        {
            EndFocus();
            _tracedCollider = null;
            _tracedInteractable = null;
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (look == null || look.CameraTarget == null)
            {
                return;
            }

            Transform view = look.CameraTarget;
            Gizmos.color = _focusedInteractable != null ? Color.green : Color.red;
            Vector3 traceEnd = view.position + view.forward * traceDistance;
            Gizmos.DrawLine(view.position, traceEnd);
            Gizmos.DrawWireSphere(traceEnd, traceRadius);
        }
#endif

        private IInteractable TraceInteractable()
        {
            Transform view = look.CameraTarget;
            bool isHit = Physics.Raycast(view.position, view.forward, out RaycastHit hit, traceDistance, traceLayers, QueryTriggerInteraction.Ignore);
            Collider hitCollider = isHit ? hit.collider : null;

            if (hitCollider != _tracedCollider)
            {
                _tracedCollider = hitCollider;
                _tracedInteractable = hitCollider != null ? hitCollider.GetComponentInParent<IInteractable>() : null;
            }

            if (CanInteractWith(_tracedInteractable))
            {
                return _tracedInteractable;
            }

            float maxDistance = isHit ? hit.distance : traceDistance;
            return traceRadius > 0f ? SphereTraceInteractable(view, maxDistance) : null;
        }

        private IInteractable SphereTraceInteractable(Transform view, float maxDistance)
        {
            int hitCount = Physics.SphereCastNonAlloc(view.position, traceRadius, view.forward, _sphereHits, maxDistance, interactableLayers, QueryTriggerInteraction.Ignore);
            IInteractable bestInteractable = null;
            float bestAngle = float.MaxValue;

            for (int hitIndex = 0; hitIndex < hitCount; hitIndex++)
            {
                RaycastHit sphereHit = _sphereHits[hitIndex];
                Vector3 aimPoint = sphereHit.distance > 0f ? sphereHit.point : sphereHit.collider.bounds.center;
                float aimAngle = Vector3.Angle(view.forward, aimPoint - view.position);
                if (aimAngle >= bestAngle)
                {
                    continue;
                }

                IInteractable candidate = sphereHit.collider.GetComponentInParent<IInteractable>();
                if (!CanInteractWith(candidate) || !HasLineOfSight(view.position, aimPoint, candidate))
                {
                    continue;
                }

                bestInteractable = candidate;
                bestAngle = aimAngle;
            }

            return bestInteractable;
        }

        private bool HasLineOfSight(Vector3 origin, Vector3 aimPoint, IInteractable candidate)
        {
            Vector3 toAimPoint = aimPoint - origin;
            float aimDistance = toAimPoint.magnitude;
            if (aimDistance <= Mathf.Epsilon)
            {
                return true;
            }

            bool isBlocked = Physics.Raycast(origin, toAimPoint / aimDistance, out RaycastHit blockingHit, aimDistance + LineOfSightTolerance, traceLayers, QueryTriggerInteraction.Ignore);
            return !isBlocked || blockingHit.collider.GetComponentInParent<IInteractable>() == candidate;
        }

        private void StartFocus(IInteractable interactable)
        {
            if (interactable is not Component interactableComponent)
            {
                return;
            }

            _focusedInteractable = interactable;
            interactableComponent.GetComponents(_focusListeners);

            foreach (IInteractionFocusListener listener in _focusListeners)
            {
                listener.OnFocusStarted();
            }

            eventBus.Raise(GameTag.Interaction_Focus_Started);
        }

        private void EndFocus()
        {
            if (_focusedInteractable == null)
            {
                return;
            }

            foreach (IInteractionFocusListener listener in _focusListeners)
            {
                if (IsAlive(listener))
                {
                    listener.OnFocusEnded();
                }
            }

            _focusListeners.Clear();
            _focusedInteractable = null;
            eventBus.Raise(GameTag.Interaction_Focus_Ended);
        }

        private static bool CanInteractWith(IInteractable interactable)
        {
            return IsAlive(interactable) && interactable.CanInteract;
        }

        private static bool IsAlive(object target)
        {
            return target is Object unityObject ? unityObject != null : target != null;
        }
    }
}
