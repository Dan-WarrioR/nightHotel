using System.Threading;
using Cysharp.Threading.Tasks;
using NightHotel.Core.HSM;
using NightHotel.Features.Input;
using UnityEngine.InputSystem;

namespace NightHotel.Features.GameStates
{
    public sealed class PlayingState : State<GameState>
    {
        private readonly InputService _inputService;
        private readonly PauseState _pauseState;

        public PlayingState(GameState parent, InputService inputService, PauseState pauseState) : base(parent)
        {
            _inputService = inputService;
            _pauseState = pauseState;
        }

        protected override UniTask OnEnterAsync(CancellationToken cancellationToken)
        {
            _inputService.EnableGameplay();
            _inputService.Actions.Player.Pause.performed += OnPausePerformed;
            return UniTask.CompletedTask;
        }

        protected override UniTask OnExitAsync(CancellationToken cancellationToken)
        {
            _inputService.Actions.Player.Pause.performed -= OnPausePerformed;
            return UniTask.CompletedTask;
        }

        private void OnPausePerformed(InputAction.CallbackContext context)
        {
            _pauseState.Pause(this);
        }
    }
}
