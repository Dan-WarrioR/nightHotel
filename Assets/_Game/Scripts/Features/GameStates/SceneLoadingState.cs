using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using NightHotel.Core;
using NightHotel.Core.HSM;
using NightHotel.Features.Input;
using NightHotel.Features.SceneManagement;

namespace NightHotel.Features.GameStates
{
    public sealed class SceneLoadingState : State
    {
        private readonly StateMachine _stateMachine;
        private readonly InputService _inputService;
        private readonly SceneLoader _sceneLoader;
        private SceneReference _targetScene;

        public SceneLoadingState(StateMachine stateMachine, InputService inputService, SceneLoader sceneLoader)
        {
            _stateMachine = stateMachine;
            _inputService = inputService;
            _sceneLoader = sceneLoader;
        }

        public void Load(SceneReference targetScene)
        {
            _targetScene = targetScene ?? throw new ArgumentNullException(nameof(targetScene));
            _stateMachine.ChangeState(this);
        }

        protected override async UniTask OnEnterAsync(CancellationToken cancellationToken)
        {
            _inputService.DisableGameplayAndUI();
            await _sceneLoader.UnloadAllExceptCoreAsync(cancellationToken);
            await _sceneLoader.LoadAsync(_targetScene, cancellationToken);
        }
    }
}
