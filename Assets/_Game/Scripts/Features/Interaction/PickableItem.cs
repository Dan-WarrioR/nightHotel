using System.Threading;
using Cysharp.Threading.Tasks;
using NightHotel.Features.Characters;
using NightHotel.Features.Characters.IK;
using PrimeTween;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Interaction
{
    public sealed class PickableItem : MonoBehaviour, IInteractable
    {
        [SerializeField] private CharacterInventory.ItemStack item;
        [SerializeField, Required, FoldoutGroup("References")] private Transform grabPoint;
        [SerializeField, BoxGroup("Grab")] private AvatarIKGoal hand = AvatarIKGoal.RightHand;
        [SerializeField, BoxGroup("Grab")] private IKReachSettings reach = new(0.2f, Ease.InOutQuad, 0.12f);
        [SerializeField, BoxGroup("Grab")] private float gripDuration = 0.06f;
        [SerializeField, BoxGroup("Grab")] private IKReachSettings retract = new(0.26f, Ease.InOutSine, 0.14f);

        public bool CanInteract => !_isPickedUp;

        private bool _isPickedUp;

        public bool Interact(Character interactor)
        {
            IKLimb handLimb = interactor.IK.GetLimb(hand);
            if (handLimb == null || !handLimb.TryAcquire(this))
            {
                return false;
            }

            _isPickedUp = true;
            DisablePhysics();
            PickUpAsync(interactor, handLimb, destroyCancellationToken).Forget();
            return true;
        }

        private async UniTaskVoid PickUpAsync(Character interactor, IKLimb handLimb, CancellationToken cancellationToken)
        {
            try
            {
                await handLimb.GrabAsync(grabPoint, transform, reach, gripDuration, cancellationToken);
                UniTask shrink = Tween.Scale(transform, Vector3.zero, retract.Duration, Ease.InBack).ToUniTask().AttachExternalCancellation(cancellationToken);
                await UniTask.WhenAll(handLimb.RetractAsync(retract, cancellationToken), shrink);
                await handLimb.GripAsync(0f, gripDuration, cancellationToken);
                interactor.Inventory.Add(item.Item, item.Quantity);
                Destroy(gameObject);
            }
            finally
            {
                handLimb.Release(this);
            }
        }

        private void DisablePhysics()
        {
            foreach (Collider itemCollider in GetComponentsInChildren<Collider>())
            {
                itemCollider.enabled = false;
            }

            if (TryGetComponent(out Rigidbody itemBody))
            {
                itemBody.isKinematic = true;
            }
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            Transform selected = UnityEditor.Selection.activeTransform;
            if (grabPoint != null && selected != null && selected.IsChildOf(transform))
            {
                IKGizmos.DrawHandTarget(grabPoint);
            }
        }
#endif
    }
}
