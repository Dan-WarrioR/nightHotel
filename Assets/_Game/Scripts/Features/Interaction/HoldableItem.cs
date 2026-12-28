using System;
using Cysharp.Threading.Tasks;
using NightHotel.Features.Characters;
using PrimeTween;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Interaction
{
    public sealed class HoldableItem : MonoBehaviour, IInteractable
    {
        private const float RotationToleranceDegrees = 0.01f;

        [SerializeField, Required, FoldoutGroup("References")] private Collider[] colliders = Array.Empty<Collider>();
        [SerializeField, FoldoutGroup("References")] private Transform handGrip;
        [SerializeField, BoxGroup("Motion")] private float moveDuration = 0.3f;
        [SerializeField, BoxGroup("Hand")] private string handHoldState = string.Empty;

        public bool CanInteract => !_isAwayFromRest;
        public bool IsMoving { get; private set; }
        public Transform HandGrip => handGrip;
        public string HandHoldState => handHoldState;

        private Transform _restParent;
        private Vector3 _restLocalPosition;
        private Quaternion _restLocalRotation;
        private bool _isAwayFromRest;

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (colliders.Length == 0)
            {
                colliders = GetComponentsInChildren<Collider>();
            }
        }
#endif

        public bool Interact(Character interactor)
        {
            if (interactor.HeldItem.IsHolding)
            {
                return false;
            }

            interactor.HeldItem.Hold(this);
            return true;
        }

        public void LeaveRest()
        {
            Tween.StopAll(transform);
            _isAwayFromRest = true;
            SetCollidersEnabled(false);
        }

        public async UniTask MoveToAsync(Transform anchor)
        {
            LeaveRest();
            IsMoving = true;
            try
            {
                await TweenToAsync(anchor, Vector3.zero, Quaternion.identity);
            }
            finally
            {
                IsMoving = false;
            }
        }

        public async UniTask ReturnToRestAsync()
        {
            IsMoving = true;
            try
            {
                await TweenToAsync(_restParent, _restLocalPosition, _restLocalRotation);
            }
            finally
            {
                IsMoving = false;
            }

            SetCollidersEnabled(true);
            _isAwayFromRest = false;
        }

        private void Awake()
        {
            _restParent = transform.parent;
            _restLocalPosition = transform.localPosition;
            _restLocalRotation = transform.localRotation;
        }

        private UniTask TweenToAsync(Transform parent, Vector3 localPosition, Quaternion localRotation)
        {
            Tween.StopAll(transform);
            transform.SetParent(parent, true);
            UniTask move = Tween.LocalPosition(transform, localPosition, moveDuration, Ease.OutQuad).ToUniTask();
            if (Quaternion.Angle(transform.localRotation, localRotation) < RotationToleranceDegrees)
            {
                return move;
            }

            return UniTask.WhenAll(move, Tween.LocalRotation(transform, localRotation, moveDuration, Ease.OutQuad).ToUniTask());
        }

        private void SetCollidersEnabled(bool isEnabled)
        {
            foreach (var itemCollider in colliders)
            {
                itemCollider.enabled = isEnabled;
            }
        }
    }
}
