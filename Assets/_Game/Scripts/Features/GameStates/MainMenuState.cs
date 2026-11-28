using System.Threading;
using Cysharp.Threading.Tasks;
using NightHotel.Core.HSM;
using NightHotel.Features.Input;

namespace NightHotel.Features.GameStates
{
    public sealed class MainMenuState : State
    {
        private readonly InputService _inputService;

        public MainMenuState(InputService inputService)
        {
            _inputService = inputService;
        }

        protected override UniTask OnEnterAsync(CancellationToken cancellationToken)
        {
            _inputService.EnableUI();
            return UniTask.CompletedTask;
        }
    }
}
