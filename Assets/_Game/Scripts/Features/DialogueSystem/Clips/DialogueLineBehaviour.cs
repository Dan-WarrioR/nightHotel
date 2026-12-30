using System.Collections.Generic;
using NightHotel.GameData.DialogueSystem;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Playables;

namespace NightHotel.Features.DialogueSystem.Clips
{
    public sealed class DialogueLineBehaviour : PlayableBehaviour
    {
        private const int NoChunk = -1;

        private readonly List<string> _chunks = new();
        private readonly List<float> _chunkEnds = new();
        private DialogueCharacter _speaker;
        private LocalizedString _text;
        private string _anchor;
        private DialogueWindowPlacement _placement;
        private DialoguePresenter _presenter;
        private DialogueWindow _window;
        private bool _isPrepared;
        private int _chunkIndex = NoChunk;

        public void Setup(DialogueCharacter speaker, LocalizedString text, string anchor, DialogueWindowPlacement placement)
        {
            _speaker = speaker;
            _text = text;
            _anchor = anchor;
            _placement = placement;
        }

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            if (!Application.isPlaying || playerData is not DialogueRunner runner || !runner)
            {
                return;
            }

            if (!_isPrepared)
            {
                Prepare(runner.Presenter);
            }

            if (_chunks.Count == 0)
            {
                return;
            }

            double duration = playable.GetDuration();
            float progress = duration > 0d ? (float)(playable.GetTime() / duration) : 0f;
            int chunkIndex = FindChunk(progress);
            if (chunkIndex == _chunkIndex && _window)
            {
                return;
            }

            HideWindow();
            _chunkIndex = chunkIndex;
            _window = _presenter.ShowLine(_speaker, _chunks[chunkIndex], _anchor, _placement);
        }

        public override void OnBehaviourPause(Playable playable, FrameData info)
        {
            HideWindow();
            _chunks.Clear();
            _chunkEnds.Clear();
            _isPrepared = false;
            _chunkIndex = NoChunk;
        }

        private void Prepare(DialoguePresenter presenter)
        {
            Debug.Assert(presenter, "Dialogue line clip needs a presenter on the bound runner.");
            _presenter = presenter;
            _isPrepared = true;
            string text = _text == null || _text.IsEmpty ? string.Empty : _text.GetLocalizedString();
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            _chunks.AddRange(presenter.SplitToFit(text));
            float totalLength = 0f;
            foreach (string chunk in _chunks)
            {
                totalLength += GetDisplayLength(chunk);
            }

            float accumulated = 0f;
            foreach (string chunk in _chunks)
            {
                accumulated += GetDisplayLength(chunk);
                _chunkEnds.Add(totalLength > 0f ? accumulated / totalLength : 1f);
            }
        }

        private int FindChunk(float progress)
        {
            for (int chunkIndex = 0; chunkIndex < _chunkEnds.Count; chunkIndex++)
            {
                if (progress < _chunkEnds[chunkIndex])
                {
                    return chunkIndex;
                }
            }

            return _chunkEnds.Count - 1;
        }

        private void HideWindow()
        {
            if (_window && _presenter)
            {
                _presenter.HideLine(_window);
            }

            _window = null;
        }

        private static float GetDisplayLength(string chunk)
        {
            return Mathf.Max(1, DialogueMarkup.Parse(chunk).DisplayText.Length);
        }
    }
}
