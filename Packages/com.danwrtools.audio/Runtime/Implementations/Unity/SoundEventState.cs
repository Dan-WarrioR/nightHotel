using UnityEngine;

namespace DanWRTools.Audio.Implementations.Unity
{
    internal sealed class SoundEventState
    {
        private const int NoClip = -1;

        private readonly SoundEvent _soundEvent;
        private int _activeCount;
        private float _nextAllowedTime;
        private int _lastClipIndex = NoClip;

        public SoundEventState(SoundEvent soundEvent)
        {
            Debug.Assert(soundEvent, "Sound event state needs a sound event.");
            _soundEvent = soundEvent;
        }

        public bool CanStart(float time)
        {
            if (time < _nextAllowedTime)
            {
                return false;
            }

            return _soundEvent.MaxInstances <= 0 || _activeCount < _soundEvent.MaxInstances;
        }

        public AudioClip PickClip()
        {
            var clips = _soundEvent.Clips;
            int count = clips.Count;
            if (count == 0)
            {
                return null;
            }

            int index = count == 1 ? 0 : PickIndex(count);
            _lastClipIndex = index;
            return clips[index];
        }

        public void MarkStarted(float time)
        {
            _activeCount++;
            _nextAllowedTime = time + _soundEvent.Cooldown;
        }

        public void MarkFinished()
        {
            Debug.Assert(_activeCount > 0, $"{_soundEvent.name}: finished more instances than were started.", _soundEvent);
            _activeCount--;
        }

        private int PickIndex(int count)
        {
            switch (_soundEvent.ClipSelection)
            {
                case ClipSelectionMode.Sequential:
                    return (_lastClipIndex + 1) % count;
                case ClipSelectionMode.Random:
                    return Random.Range(0, count);
                default:
                    if (_lastClipIndex == NoClip)
                    {
                        return Random.Range(0, count);
                    }

                    int index = Random.Range(0, count - 1);
                    return index >= _lastClipIndex ? index + 1 : index;
            }
        }
    }
}
