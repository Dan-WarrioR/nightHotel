using NightHotel.Core;
using UnityEngine;

namespace NightHotel.GameData
{
    [CreateAssetMenu(fileName = "GameScenesConfig", menuName = "Night Hotel/Game Scenes Config")]
    public sealed class GameScenesConfig : ScriptableObject
    {
        [SerializeField] private SceneReference coreScene = new();
        [SerializeField] private SceneReference mainMenuScene = new();
        [SerializeField] private SceneReference devHubScene = new();

        public SceneReference CoreScene => coreScene;
        public SceneReference MainMenuScene => mainMenuScene;
        public SceneReference DevHubScene => devHubScene;
    }
}
