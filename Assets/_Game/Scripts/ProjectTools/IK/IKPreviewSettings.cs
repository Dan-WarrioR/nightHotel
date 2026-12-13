using UnityEditor;
using UnityEngine;

namespace NightHotel.ProjectTools.IK
{
    [FilePath("ProjectSettings/IKPreviewSettings.asset", FilePathAttribute.Location.ProjectFolder)]
    public sealed class IKPreviewSettings : ScriptableSingleton<IKPreviewSettings>
    {
        [SerializeField] private GameObject character;

        public GameObject Character => character;

        public void SetCharacter(GameObject characterPrefab)
        {
            character = characterPrefab;
            Save(true);
        }
    }
}
