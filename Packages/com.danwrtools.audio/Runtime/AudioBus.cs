using UnityEngine;
using UnityEngine.Audio;

namespace DanWRTools.Audio
{
    [CreateAssetMenu(menuName = "DanWR Tools/Audio/Bus", fileName = "Bus")]
    public sealed class AudioBus : ScriptableObject
    {
        [SerializeField] private AudioBus parent;
        [SerializeField] private AudioMixerGroup mixerGroup;

        public AudioBus Parent => parent;

        public AudioMixerGroup MixerGroup => mixerGroup;

        private void OnValidate()
        {
            for (var ancestor = parent; ancestor; ancestor = ancestor.parent)
            {
                if (ancestor == this)
                {
                    Debug.LogError($"{name}: bus parent chain loops back to itself.", this);
                    parent = null;
                    return;
                }
            }
        }
    }
}
