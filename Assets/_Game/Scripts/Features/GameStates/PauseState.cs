using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using NightHotel.Core.HSM;
using NightHotel.Features.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NightHotel.Features.GameStates
{
    public sealed class PauseState : State<GameState>
    {
        private const float PausedTimeScale = 0f;
        private const float NormalTimeScale = 1f;

        private readonly StateMachine _stateMachine;
        private readonly InputService _inputService;
        private State _resumeState;

        public PauseState(GameState parent, StateMachine stateMachine, InputService inputService) : base(parent)
        {
            _stateMachine = stateMachine;
            _inputService = inputService;
        }

        public void Pause(State resumeState)
        {
            if (resumeState == null)
            {
                throw new ArgumentNullException(nameof(resumeState));
            }

            if (_resumeState != null)
            {
                throw new InvalidOperationException($"Already paused from {_resumeState.GetType().Name}.");
            }

            _resumeState = resumeState;
            _stateMachine.ChangeState(this);
        }

        protected override UniTask OnEnterAsync(CancellationToken cancellationToken)
        {
            _inputService.EnableUI();
            _inputService.Actions.UI.Cancel.performed += OnCancelPerformed;
            Time.timeScale = PausedTimeScale;
            AudioListener.pause = true;
            return UniTask.CompletedTask;
        }

        protected override UniTask OnExitAsync(CancellationToken cancellationToken)
        {
            _inputService.Actions.UI.Cancel.performed -= OnCancelPerformed;
            Time.timeScale = NormalTimeScale;
            AudioListener.pause = false;
            _resumeState = null;
            return UniTask.CompletedTask;
        }

        private void OnCancelPerformed(InputAction.CallbackContext context)
        {
            if (_inputService.IsOverlayOpen)
            {
                return;
            }

            _stateMachine.ChangeState(_resumeState);
        }
    }
}
