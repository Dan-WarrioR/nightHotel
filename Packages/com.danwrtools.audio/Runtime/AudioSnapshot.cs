using UnityEngine;
using UnityEngine.Audio;

namespace DanWRTools.Audio
{
    [CreateAssetMenu(menuName = "DanWR Tools/Audio/Snapshot", fileName = "Snapshot")]
    public sealed class AudioSnapshot : ScriptableObject
    {
#if UNITY_EDITOR
        private const string StartSnapshotProperty = "m_StartSnapshot";
#endif

        [SerializeField] private AudioMixerSnapshot mixerSnapshot;
        [SerializeField, HideInInspector] private AudioMixerSnapshot baseSnapshot;

        public AudioMixerSnapshot MixerSnapshot => mixerSnapshot;

        public AudioMixerSnapshot BaseSnapshot => baseSnapshot;

#if UNITY_EDITOR
        private void OnValidate()
        {
            baseSnapshot = null;
            if (!mixerSnapshot)
            {
                return;
            }

            var mixerObject = new UnityEditor.SerializedObject(mixerSnapshot.audioMixer);
            baseSnapshot = mixerObject.FindProperty(StartSnapshotProperty).objectReferenceValue as AudioMixerSnapshot;
            if (baseSnapshot == mixerSnapshot)
            {
                Debug.LogError($"{name}: {mixerSnapshot.name} is the start snapshot of {mixerSnapshot.audioMixer.name}; pick another snapshot.", this);
            }
        }
#endif
    }
}
