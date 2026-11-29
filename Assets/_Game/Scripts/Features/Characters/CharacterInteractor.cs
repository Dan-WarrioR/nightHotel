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
        [SerializeField, Required, FoldoutGroup("References")] private Character character;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterLook look;
        [SerializeField, Required, FoldoutGroup("References")] private GameTagEventBusAsset eventBus;
        [SerializeField, BoxGroup("Trace")] private float traceDistance = 2.5f;
        [SerializeField, BoxGroup("Trace")] private LayerMask traceLayers = Physics.DefaultRaycastLayers;

        private readonly List<IInteractionFocusListener> _focusListeners = new();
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
            Gizmos.DrawLine(view.position, view.position + view.forward * traceDistance);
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

            return CanInteractWith(_tracedInteractable) ? _tracedInteractable : null;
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
