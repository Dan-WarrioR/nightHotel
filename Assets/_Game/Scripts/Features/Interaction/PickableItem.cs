using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using NightHotel.Features.Characters;
using NightHotel.Features.Characters.IK;
using NightHotel.Features.Characters.IK.Data;
using NightHotel.Features.Characters.IK.Poses;
using NightHotel.Features.Characters.IK.Solver;
using PrimeTween;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Interaction
{
    public sealed class PickableItem : MonoBehaviour, IInteractable
    {
        [SerializeField] private CharacterInventory.ItemStack item;
        [SerializeField, Required, FoldoutGroup("References")] private IKPose grabPose;
        [SerializeField, Required, FoldoutGroup("References")] private Collider[] colliders;
        [SerializeField, FoldoutGroup("References")] private Rigidbody body;
        [SerializeField, BoxGroup("Grab")] private IKBlendSettings grip = new(0.06f, Ease.OutQuad);

        public bool CanInteract => !_isPickedUp;

        private bool _isPickedUp;
        private Transform _restParent;
        private Vector3 _restScale;
        private bool _restIsKinematic;

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (colliders == null || colliders.Length == 0)
            {
                colliders = GetComponentsInChildren<Collider>();
            }

            grabPose ??= GetComponentInChildren<IKPose>();
            body ??= GetComponent<Rigidbody>();
        }
#endif

        public bool Interact(Character interactor)
        {
            Debug.Assert(grabPose.Entries.Count == 1, $"{name}: grab pose must drive exactly one hand.", this);
            if (!interactor.IK.TryPlay(grabPose, IKPriority.Interaction, out var handle))
            {
                return false;
            }

            _isPickedUp = true;
            _restParent = transform.parent;
            _restScale = transform.localScale;
            DisablePhysics();
            PickUpAsync(interactor, handle, destroyCancellationToken).Forget();
            return true;
        }

        private async UniTaskVoid PickUpAsync(Character interactor, IKPoseHandle handle, CancellationToken cancellationToken)
        {
            var grab = grabPose.Entries[0];
            try
            {
                await handle.BlendInAsync(cancellationToken);
                handle.Pin();
                var hand = interactor.IK.GetFrame(grab.Limb);
                await UniTask.WhenAll(handle.GripAsync(1f, grip, cancellationToken), HandAttachment.AttachAsync(hand, grab.Target, transform, grip, cancellationToken));

                UniTask shrink = Tween.Scale(transform, Vector3.zero, grabPose.BlendOut.Duration, Ease.InBack).ToUniTask().AttachExternalCancellation(cancellationToken).AttachExternalCancellation(handle.Token);
                await UniTask.WhenAll(handle.BlendOutAsync(cancellationToken), shrink);
                await handle.GripAsync(0f, grip, cancellationToken);
                interactor.Inventory.Add(item.Item, item.Quantity);
                Destroy(gameObject);
            }
            catch (OperationCanceledException) when (handle.IsReleased && !cancellationToken.IsCancellationRequested)
            {
                Drop();
            }
            finally
            {
                handle.Release();
            }
        }

        private void Drop()
        {
            Tween.StopAll(transform);
            transform.SetParent(_restParent, true);
            transform.localScale = _restScale;
            RestorePhysics();
            _isPickedUp = false;
        }

        private void DisablePhysics()
        {
            SetCollidersEnabled(false);
            if (body != null)
            {
                _restIsKinematic = body.isKinematic;
                body.isKinematic = true;
            }
        }

        private void RestorePhysics()
        {
            SetCollidersEnabled(true);
            if (body != null)
            {
                body.isKinematic = _restIsKinematic;
            }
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
