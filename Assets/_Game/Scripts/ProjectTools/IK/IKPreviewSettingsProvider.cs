using UnityEditor;
using UnityEngine;

namespace NightHotel.ProjectTools.IK
{
    public static class IKPreviewSettingsProvider
    {
        private const string SettingsPath = "Project/Night Hotel/IK Preview";
        private const string CharacterLabel = "Preview Character";

        [SettingsProvider]
        public static SettingsProvider Create()
        {
            return new SettingsProvider(SettingsPath, SettingsScope.Project)
            {
                guiHandler = _ => DrawGui(),
            };
        }

        private static void DrawGui()
        {
            var settings = IKPreviewSettings.instance;
            EditorGUI.BeginChangeCheck();
            var character = (GameObject)EditorGUILayout.ObjectField(CharacterLabel, settings.Character, typeof(GameObject), false);
            if (EditorGUI.EndChangeCheck())
            {
                settings.SetCharacter(character);
                SceneView.RepaintAll();
            }
        }
    }
}
