using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using NightHotel.Features.Characters;
using NightHotel.Features.Characters.Expressions;
using NightHotel.Features.Input;
using NightHotel.GameData.Characters;
using NightHotel.GameData.DialogueSystem;
using NightHotel.GameData.DialogueSystem.Nodes;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Localization;
using VContainer;

namespace NightHotel.Features.DialogueSystem
{
    public sealed class DialoguePresenter : MonoBehaviour
    {
        [Serializable]
        public sealed class Speaker
        {
            [SerializeField] private DialogueCharacter character;
            [SerializeField] private Transform anchor;
            [SerializeField] private CharacterExpressions expressions;
            [SerializeField] private CharacterHeadLook headLook;

            public DialogueCharacter Character => character;
            public Transform Anchor => anchor;
            public CharacterExpressions Expressions => expressions;
            public CharacterHeadLook HeadLook => headLook;
        }

        [Serializable]
        public sealed class NamedAnchor
        {
            [SerializeField] private string id;
            [SerializeField] private Transform anchor;

            public string Id => id;
            public Transform Anchor => anchor;
        }

        private const string LineAnchorName = "DialogueLineAnchor";
        private const string ChoiceAnchorName = "DialogueChoiceAnchor";

        [SerializeField, Required, FoldoutGroup("References")] private DialogueWindow windowPrefab;
        [SerializeField, Required, FoldoutGroup("References")] private DialogueChoiceGroup choiceGroup;
        [SerializeField, Required, FoldoutGroup("References")] private DialogueLetterPhysics letterPhysics;
        [SerializeField, BoxGroup("Anchors")] private List<Speaker> speakers = new();
        [SerializeField, BoxGroup("Anchors")] private List<NamedAnchor> anchors = new();
        [SerializeField, BoxGroup("Anchors")] private Vector3 defaultLineOffset = new(0f, -0.32f, 1.5f);
        [SerializeField, BoxGroup("Anchors")] private Vector3 defaultChoiceOffset = new(0f, 0.12f, 1.2f);
        [SerializeField, BoxGroup("Timing")] private float readSecondsPerCharacter = 0.045f;
        [SerializeField, BoxGroup("Timing")] private float minReadDuration = 1.4f;
        [SerializeField, BoxGroup("Timing")] private float pauseBetweenLines = 0.2f;
        [SerializeField, BoxGroup("Hearing")] private float hearingDistance = 8f;

        public event Action<DialogueCharacter, string> LineShown;
        public event Action<string> OptionChosen;

        public IReadOnlyList<Speaker> Speakers => speakers;
        public IReadOnlyList<NamedAnchor> Anchors => anchors;

        private readonly List<DialogueWindow> _windows = new();
        private readonly HashSet<CharacterHeadLook> _lookingHeads = new();
        private InputService _inputService;
        private Transform _view;
        private Transform _defaultLineAnchor;
        private Transform _defaultChoiceAnchor;
        private bool _isAdvanceRequested;

        [Inject]
        public void Construct(InputService inputService, Camera viewCamera)
        {
            _inputService = inputService;
            _view = viewCamera.transform;
            _defaultLineAnchor = CreateViewAnchor(LineAnchorName, defaultLineOffset);
            _defaultChoiceAnchor = CreateViewAnchor(ChoiceAnchorName, defaultChoiceOffset);
            _inputService.Actions.Player.AdvanceDialogue.performed += OnAdvanceDialogue;
        }

        public void EndConversation()
        {
            foreach (var headLook in _lookingHeads)
            {
                if (headLook)
                {
                    headLook.StopLooking();
                }
            }

            _lookingHeads.Clear();
        }

        public async UniTask ShowLineAsync(DialogueLineNode line, CancellationToken cancellationToken)
        {
            string text = await ResolveAsync(line.Text, cancellationToken);
            var speaker = FindSpeaker(line.Speaker);
            PrepareSpeaker(speaker, line.Emotion);
            foreach (string chunk in AcquireWindow().SplitToFit(text))
            {
                var markup = DialogueMarkup.Parse(chunk);
                var window = ShowLine(line.Speaker, chunk, line.Anchor, line.Placement);
                LineShown?.Invoke(line.Speaker, markup.DisplayText);
                try
                {
                    await PresentChunkAsync(window, speaker, markup.CharacterEffects.Count, cancellationToken);
                }
                finally
                {
                    HideLine(window);
                }

                await UniTask.Delay(TimeSpan.FromSeconds(pauseBetweenLines), cancellationToken: cancellationToken);
            }
        }

        public DialogueWindow ShowLine(DialogueCharacter speaker, string text, string anchorId, DialogueWindowPlacement placement)
        {
            var window = AcquireWindow();
            window.Show(speaker, text ?? string.Empty, ResolveAnchor(speaker, anchorId, _defaultLineAnchor), placement, _view);
            return window;
        }

        public void HideLine(DialogueWindow window)
        {
            if (window)
            {
                window.Close(letterPhysics);
            }
        }

        public async UniTask<int> ChooseAsync(DialogueChoiceNode choice, IReadOnlyList<int> optionIndices, CancellationToken cancellationToken)
        {
            string primaryText = await ResolveAsync(choice.PrimaryText, cancellationToken);
            var optionalTexts = new List<string>(optionIndices.Count);
            foreach (int optionIndex in optionIndices)
            {
                optionalTexts.Add(await ResolveAsync(choice.Options[optionIndex].Text, cancellationToken));
            }

            var anchor = ResolveAnchor(null, choice.Anchor, _defaultChoiceAnchor);
            int chosenIndex = await choiceGroup.ChooseAsync(primaryText, optionalTexts, anchor, choice.Placement, _view, cancellationToken);
            bool isPrimary = chosenIndex == DialogueChoiceGroup.PrimaryChoice;
            OptionChosen?.Invoke(isPrimary ? primaryText : optionalTexts[chosenIndex]);
            return isPrimary ? DialogueChoiceGroup.PrimaryChoice : optionIndices[chosenIndex];
        }

        private void OnDestroy()
        {
            if (_inputService != null)
            {
                _inputService.Actions.Player.AdvanceDialogue.performed -= OnAdvanceDialogue;
            }

            DestroyViewAnchor(_defaultLineAnchor);
            DestroyViewAnchor(_defaultChoiceAnchor);
        }

        private async UniTask PresentChunkAsync(DialogueWindow window, Speaker speaker, int visibleCharacterCount, CancellationToken cancellationToken)
        {
            _isAdvanceRequested = false;
            float remainingReadTime = Mathf.Max(minReadDuration, visibleCharacterCount * readSecondsPerCharacter);
            while (true)
            {
                bool isAudible = IsAudible(speaker);
                bool isAdvanceRequested = _isAdvanceRequested;
                _isAdvanceRequested = false;
                window.SetAudible(isAudible);
                if (isAudible && isAdvanceRequested)
                {
                    if (!window.IsRevealing)
                    {
                        return;
                    }

                    window.CompleteReveal();
                }
                else if (isAudible && !window.IsRevealing)
                {
                    remainingReadTime -= Time.deltaTime;
                    if (remainingReadTime <= 0f)
                    {
                        return;
                    }
                }

                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
            }
        }

        private bool IsAudible(Speaker speaker)
        {
            if (speaker == null || !speaker.Anchor)
            {
                return true;
            }

            return (speaker.Anchor.position - _view.position).sqrMagnitude <= hearingDistance * hearingDistance;
        }

        private void PrepareSpeaker(Speaker speaker, Emotion emotion)
        {
            if (speaker == null)
            {
                return;
            }

            if (emotion is EmotionPreset preset && speaker.Expressions)
            {
                speaker.Expressions.Play(preset);
            }

            if (speaker.HeadLook)
            {
                speaker.HeadLook.LookAt(_view);
                _lookingHeads.Add(speaker.HeadLook);
            }
        }

        private Speaker FindSpeaker(DialogueCharacter character)
        {
            if (!character)
            {
                return null;
            }

            foreach (var speaker in speakers)
            {
                if (speaker.Character == character)
                {
                    return speaker;
                }
            }

            return null;
        }

        private Transform ResolveAnchor(DialogueCharacter character, string anchorId, Transform fallback)
        {
            if (!string.IsNullOrWhiteSpace(anchorId))
            {
                foreach (var namedAnchor in anchors)
                {
                    if (namedAnchor.Id == anchorId && namedAnchor.Anchor)
                    {
                        return namedAnchor.Anchor;
                    }
                }

                Debug.LogWarning($"Dialogue anchor '{anchorId}' is not set up on {name}.", this);
            }

            var speaker = FindSpeaker(character);
            return speaker != null && speaker.Anchor ? speaker.Anchor : fallback;
        }

        private void OnAdvanceDialogue(InputAction.CallbackContext context)
        {
            _isAdvanceRequested = true;
        }

        private DialogueWindow AcquireWindow()
        {
            foreach (var window in _windows)
            {
                if (!window.gameObject.activeSelf)
                {
                    return window;
                }
            }

            var createdWindow = Instantiate(windowPrefab, transform);
            createdWindow.gameObject.SetActive(false);
            _windows.Add(createdWindow);
            return createdWindow;
        }

        private Transform CreateViewAnchor(string anchorName, Vector3 localPosition)
        {
            var anchor = new GameObject(anchorName).transform;
            anchor.SetParent(_view, false);
            anchor.localPosition = localPosition;
            return anchor;
        }

        private static void DestroyViewAnchor(Transform anchor)
        {
            if (anchor)
            {
                Destroy(anchor.gameObject);
            }
        }

        private static async UniTask<string> ResolveAsync(LocalizedString localizedString, CancellationToken cancellationToken)
        {
            if (localizedString == null || localizedString.IsEmpty)
            {
                return string.Empty;
            }

            return await localizedString.GetLocalizedStringAsync().ToUniTask(cancellationToken: cancellationToken);
        }
    }
}
