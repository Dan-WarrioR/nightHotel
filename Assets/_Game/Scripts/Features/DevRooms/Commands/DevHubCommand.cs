using DanWRTools.DevConsole;
using NightHotel.Features.GameStates;
using NightHotel.GameData;
using UnityEngine;
using VContainer;

namespace NightHotel.Features.DevRooms.Commands
{
    public sealed class DevHubCommand : ConsoleCommand
    {
        public override string Name => "hub";

        public override string Description => "Loads the DevHub test scene, or returns to its hub room when it is already loaded.";

        private DevHubLink _link;
        private SceneLoadingState _sceneLoadingState;
        private GameScenesConfig _scenesConfig;

        [Inject]
        public void Construct(DevHubLink link, SceneLoadingState sceneLoadingState, GameScenesConfig scenesConfig)
        {
            _link = link;
            _sceneLoadingState = sceneLoadingState;
            _scenesConfig = scenesConfig;
        }

        protected override void Execute()
        {
            var hub = _link.Hub;
            if (hub)
            {
                hub.ReturnToHub();
                return;
            }

            if (string.IsNullOrWhiteSpace(_scenesConfig.DevHubScene.ScenePath))
            {
                Debug.LogWarning("GameScenesConfig has no DevHub scene");
                return;
            }

            _sceneLoadingState.Load(_scenesConfig.DevHubScene);
        }
    }
}
