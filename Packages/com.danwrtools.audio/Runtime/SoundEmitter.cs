using UnityEngine;
using VContainer;

namespace DanWRTools.Audio
{
    [AddComponentMenu("DanWR Tools/Audio/Sound Emitter")]
    public sealed class SoundEmitter : MonoBehaviour
    {
        [SerializeField] private SoundEvent soundEvent;
        [SerializeField] private bool playOnEnable;
        [SerializeField] private bool stopOnDisable = true;
        [SerializeField] private bool followTransform = true;
        [SerializeField, Range(0f, 10f)] private float stopFadeSeconds;

        public SoundEvent SoundEvent => soundEvent;

        public bool IsPlaying => _handle.IsPlaying;

        private IAudioService _audioService;
        private SoundHandle _handle;
        private bool _isPlayPending;

        [Inject]
        public void Construct(IAudioService audioService)
        {
            _audioService = audioService;
            if (_isPlayPending && isActiveAndEnabled)
            {
                Play();
            }

            _isPlayPending = false;
        }

        public void Play()
        {
            if (!soundEvent)
            {
                Debug.LogError($"{name}: sound emitter has no sound event.", this);
                return;
            }

            if (_audioService == null)
            {
                _isPlayPending = true;
                return;
            }

            if (soundEvent.Loop && _handle.IsPlaying)
            {
                return;
            }

            if (!soundEvent.Is3D)
            {
                _handle = _audioService.Play(soundEvent);
            }
            else if (followTransform)
            {
                _handle = _audioService.Play(soundEvent, transform);
            }
            else
            {
                _handle = _audioService.Play(soundEvent, transform.position);
            }
        }

        public void Stop()
        {
            _isPlayPending = false;
            _handle.Stop(stopFadeSeconds);
            _handle = SoundHandle.Invalid;
        }

        public void SetVolume(float volume)
        {
            _handle.SetVolume(volume);
        }

        public void SetParameter(AudioParameter parameter, float value)
        {
            _handle.SetParameter(parameter, value);
        }

        private void OnEnable()
        {
            if (playOnEnable)
            {
                Play();
            }
        }

        private void OnDisable()
        {
            if (stopOnDisable)
            {
                Stop();
            }
        }
    }
}
