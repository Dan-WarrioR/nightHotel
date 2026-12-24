using NightHotel.GameData.DialogueSystem;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Playables;

namespace NightHotel.Features.DialogueSystem.Clips
{
    public sealed class DialogueLineBehaviour : PlayableBehaviour
    {
        private DialogueCharacter _speaker;
        private LocalizedString _text;
        private string _anchor;
        private DialogueWindowPlacement _placement;
        private DialoguePresenter _presenter;
        private DialogueWindow _window;

        public void Setup(DialogueCharacter speaker, LocalizedString text, string anchor, DialogueWindowPlacement placement)
        {
            _speaker = speaker;
            _text = text;
            _anchor = anchor;
            _placement = placement;
        }

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            if (_window || !Application.isPlaying || playerData is not DialogueRunner runner || !runner)
            {
                return;
            }

            _presenter = runner.Presenter;
            string text = _text == null || _text.IsEmpty ? string.Empty : _text.GetLocalizedString();
            _window = _presenter.ShowLine(_speaker, text, _anchor, _placement);
        }

        public override void OnBehaviourPause(Playable playable, FrameData info)
        {
            if (!_window)
            {
                return;
            }

            if (_presenter)
            {
                _presenter.HideLine(_window);
            }

            _window = null;
        }
    }
}
