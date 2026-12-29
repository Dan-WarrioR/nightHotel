using UnityEngine;
using VContainer;

namespace DanWRTools.Audio
{
    [AddComponentMenu("DanWR Tools/Audio/Random Sound Scheduler")]
    public sealed class RandomSoundScheduler : MonoBehaviour
    {
        [SerializeField] private SoundEvent soundEvent;
        [SerializeField] private float minInterval = 10f;
        [SerializeField] private float maxInterval = 30f;
        [SerializeField] private float spawnRadius;

        private IAudioService _audioService;
        private float _secondsUntilNext;

        private void OnValidate()
        {
            minInterval = Mathf.Max(0f, minInterval);
            maxInterval = Mathf.Max(minInterval, maxInterval);
            spawnRadius = Mathf.Max(0f, spawnRadius);
        }

        [Inject]
        public void Construct(IAudioService audioService)
        {
            _audioService = audioService;
        }

        public void PlayNow()
        {
            if (!soundEvent)
            {
                Debug.LogError($"{name}: random sound scheduler has no sound event.", this);
                return;
            }

            if (_audioService == null)
            {
                return;
            }

            if (soundEvent.Is3D)
            {
                _audioService.Play(soundEvent, transform.position + Random.insideUnitSphere * spawnRadius);
            }
            else
            {
                _audioService.Play(soundEvent);
            }
        }

        private void OnEnable()
        {
            ScheduleNext();
        }

        private void Update()
        {
            _secondsUntilNext -= Time.deltaTime;
            if (_secondsUntilNext > 0f)
            {
                return;
            }

            PlayNow();
            ScheduleNext();
        }

        private void ScheduleNext()
        {
            _secondsUntilNext = Random.Range(minInterval, maxInterval);
        }

        private void OnDrawGizmosSelected()
        {
            if (spawnRadius > 0f)
            {
                Gizmos.DrawWireSphere(transform.position, spawnRadius);
            }
        }
    }
}
