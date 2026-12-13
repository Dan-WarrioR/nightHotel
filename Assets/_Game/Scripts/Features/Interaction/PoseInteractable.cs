using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using NightHotel.Features.Characters;
using NightHotel.Features.Characters.IK;
using NightHotel.Features.Characters.IK.Poses;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Interaction
{
    public sealed class PoseInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField, Required, FoldoutGroup("References")] private IKPose pose;
        [SerializeField] private float holdDuration = 1.5f;

        public bool CanInteract => !_isPlaying;

        private bool _isPlaying;

#if UNITY_EDITOR
        private void OnValidate()
        {
            pose ??= GetComponentInChildren<IKPose>();
        }
#endif

        public bool Interact(Character interactor)
        {
            if (!interactor.IK.TryPlay(pose, IKPriority.Interaction, out var handle))
            {
                return false;
            }

            _isPlaying = true;
            PlayAsync(handle, destroyCancellationToken).Forget();
            return true;
        }

        private async UniTaskVoid PlayAsync(IKPoseHandle handle, CancellationToken cancellationToken)
        {
            try
            {
                await UniTask.WhenAll(handle.BlendInAsync(cancellationToken), handle.GripAsync(1f, pose.BlendIn, cancellationToken));
                await UniTask.Delay(TimeSpan.FromSeconds(holdDuration), cancellationToken: cancellationToken).AttachExternalCancellation(handle.Token);
                await UniTask.WhenAll(handle.BlendOutAsync(cancellationToken), handle.GripAsync(0f, pose.BlendOut, cancellationToken));
            }
            finally
            {
                handle.Release();
                _isPlaying = false;
            }
        }
    }
}
