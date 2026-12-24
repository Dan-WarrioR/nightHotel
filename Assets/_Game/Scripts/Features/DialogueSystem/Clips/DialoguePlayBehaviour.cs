using System.Threading;
using Cysharp.Threading.Tasks;
using NightHotel.GameData.DialogueSystem;
using UnityEngine;
using UnityEngine.Playables;

namespace NightHotel.Features.DialogueSystem.Clips
{
    public sealed class DialoguePlayBehaviour : PlayableBehaviour
    {
        private const double PausedSpeed = 0d;
        private const double NormalSpeed = 1d;

        private Dialogue _dialogue;
        private bool _hasStarted;
        private CancellationTokenSource _cancellation;

        public void Setup(Dialogue dialogue)
        {
            _dialogue = dialogue;
        }

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            if (_hasStarted || !_dialogue || !Application.isPlaying || playerData is not DialogueRunner runner || !runner)
            {
                return;
            }

            _hasStarted = true;
            var rootPlayable = playable.GetGraph().GetRootPlayable(0);
            rootPlayable.SetSpeed(PausedSpeed);
            _cancellation = CancellationTokenSource.CreateLinkedTokenSource(runner.destroyCancellationToken);
            PlayAsync(runner, rootPlayable, _cancellation.Token).Forget();
        }

        public override void OnPlayableDestroy(Playable playable)
        {
            if (_cancellation == null)
            {
                return;
            }

            _cancellation.Cancel();
            _cancellation.Dispose();
            _cancellation = null;
        }

        private async UniTaskVoid PlayAsync(DialogueRunner runner, Playable rootPlayable, CancellationToken cancellationToken)
        {
            try
            {
                await runner.PlayAsync(_dialogue, cancellationToken);
            }
            finally
            {
                if (rootPlayable.IsValid())
                {
                    rootPlayable.SetSpeed(NormalSpeed);
                }
            }
        }
    }
}
