using System.Threading;
using Cysharp.Threading.Tasks;
using NightHotel.Core.HSM;
using NightHotel.GameData;

namespace NightHotel.Features.GameStates
{
    public sealed class BootState : State
    {
        private readonly SceneLoadingState _sceneLoadingState;
        private readonly GameScenesConfig _scenesConfig;

        public BootState(SceneLoadingState sceneLoadingState, GameScenesConfig scenesConfig)
        {
            _sceneLoadingState = sceneLoadingState;
            _scenesConfig = scenesConfig;
        }

        protected override UniTask OnEnterAsync(CancellationToken cancellationToken)
        {
            _sceneLoadingState.Load(_scenesConfig.MainMenuScene);
            return UniTask.CompletedTask;
        }
    }
}
