using System;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NightHotel.Core
{
    [Serializable]
    public sealed class SceneReference : ISerializationCallbackReceiver
    {
        [SerializeField] private Object sceneAsset;
        [SerializeField, HideInInspector] private string scenePath = string.Empty;

        public string ScenePath => scenePath;
        public string SceneName => Path.GetFileNameWithoutExtension(scenePath);
        public bool IsAssigned => !string.IsNullOrEmpty(scenePath);

        void ISerializationCallbackReceiver.OnBeforeSerialize()
        {
#if UNITY_EDITOR
            if (sceneAsset != null && sceneAsset is not UnityEditor.SceneAsset)
            {
                sceneAsset = null;
            }

            scenePath = sceneAsset != null ? UnityEditor.AssetDatabase.GetAssetPath(sceneAsset) : string.Empty;
#endif
        }

        void ISerializationCallbackReceiver.OnAfterDeserialize()
        {
        }
    }
}
