using UnityEngine;
using VContainer;

namespace DanWRTools.Audio
{
    [AddComponentMenu("DanWR Tools/Audio/Ambience Zone")]
    [RequireComponent(typeof(Collider))]
    public sealed class AmbienceZone : MonoBehaviour
    {
        [SerializeField] private SoundEvent ambience;
        [SerializeField] private LayerMask listenerLayers;
        [SerializeField, Range(0f, 10f)] private float fadeInSeconds = 2f;
        [SerializeField, Range(0f, 10f)] private float fadeOutSeconds = 2f;

        public bool IsListenerInside => _insideCount > 0;

        private IAudioService _audioService;
        private SoundHandle _handle;
        private int _insideCount;

        private void OnValidate()
        {
            if (TryGetComponent(out Collider zoneCollider) && !zoneCollider.isTrigger)
            {
                Debug.LogWarning($"{name}: the ambience zone collider must be a trigger.", this);
            }

            if (ambience && !ambience.Loop)
            {
                Debug.LogWarning($"{name}: ambience {ambience.name} does not loop.", this);
            }
        }

        [Inject]
        public void Construct(IAudioService audioService)
        {
            _audioService = audioService;
            Refresh();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (IsListener(other))
            {
                _insideCount++;
                Refresh();
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (IsListener(other) && _insideCount > 0)
            {
                _insideCount--;
                Refresh();
            }
        }

        private void OnDisable()
        {
            _insideCount = 0;
            Refresh();
        }

        private bool IsListener(Collider other)
        {
            return (listenerLayers.value & (1 << other.gameObject.layer)) != 0;
        }

        private void Refresh()
        {
            if (_audioService == null)
            {
                return;
            }

            if (IsListenerInside && !_handle.IsPlaying)
            {
                if (!ambience)
                {
                    Debug.LogError($"{name}: ambience zone has no sound event.", this);
                    return;
                }

                _handle = ambience.Is3D
                    ? _audioService.Play(ambience, transform, fadeInSeconds)
                    : _audioService.Play(ambience, fadeInSeconds);
            }
            else if (!IsListenerInside && _handle.IsValid)
            {
                _handle.Stop(fadeOutSeconds);
                _handle = SoundHandle.Invalid;
            }
        }
    }
}
