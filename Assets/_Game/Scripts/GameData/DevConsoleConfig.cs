using System.Collections.Generic;
using DanWRTools.Audio;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.GameData
{
    [CreateAssetMenu(fileName = "DevConsoleConfig", menuName = "Night Hotel/Dev Console Config")]
    public sealed class DevConsoleConfig : ScriptableObject
    {
        [SerializeField, Required] private GameObject coffeeCupPrefab;
        [SerializeField, FoldoutGroup("Audio")] private List<MusicTrack> musicTracks = new();
        [SerializeField, FoldoutGroup("Audio")] private List<AudioSnapshot> audioSnapshots = new();
        [SerializeField, FoldoutGroup("Audio")] private List<AudioParameter> audioParameters = new();

        public GameObject CoffeeCupPrefab => coffeeCupPrefab;

        public IReadOnlyList<MusicTrack> MusicTracks => musicTracks;

        public IReadOnlyList<AudioSnapshot> AudioSnapshots => audioSnapshots;

        public IReadOnlyList<AudioParameter> AudioParameters => audioParameters;

        public static T FindByName<T>(IReadOnlyList<T> assets, string assetName) where T : Object
        {
            foreach (var asset in assets)
            {
                if (asset && string.Equals(asset.name, assetName, System.StringComparison.OrdinalIgnoreCase))
                {
                    return asset;
                }
            }

            return null;
        }
    }
}
