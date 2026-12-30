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
            [SerializeField, Range(MinWindowScale, MaxWindowScale)] private float windowScale = 1f;

            public DialogueCharacter Character => character;
            public Transform Anchor => anchor;
            public CharacterExpressions Expressions => expressions;
            public CharacterHeadLook HeadLook => headLook;
            public float WindowScale => windowScale;
        }

        [Serializable]
        public sealed class NamedAnchor
        {
            [SerializeField] private string id;
            [SerializeField] private Transform anchor;
            [SerializeField, Range(MinWindowScale, MaxWindowScale)] private float windowScale = 1f;

            public string Id => id;
            public Transform Anchor => anchor;
            public float WindowScale => windowScale;
        }

        private const float MinWindowScale = 0.2f;
        private const float MaxWindowScale = 3f;
        private const float DefaultWindowScale = 1f;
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

        public List<string> SplitToFit(string text)
        {
            return AcquireWindow().SplitToFit(text ?? string.Empty);
        }

        public DialogueWindow ShowLine(DialogueCharacter speaker, string text, string anchorId, DialogueWindowPlacement placement)
        {
            var window = AcquireWindow();
            var (anchor, windowScale) = ResolveAnchor(speaker, anchorId, _defaultLineAnchor);
            window.Show(speaker, text ?? string.Empty, anchor, placement, _view, windowScale);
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

            var (anchor, _) = ResolveAnchor(null, choice.Anchor, _defaultChoiceAnchor);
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

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (!windowPrefab)
            {
                return;
            }

            var mainCamera = Camera.main;
            var viewTransform = _view ? _view : mainCamera ? mainCamera.transform : null;
            Vector2 frameSize = windowPrefab.MaxTextSize;
            foreach (var speaker in speakers)
            {
                if (speaker.Anchor)
                {
                    string label = speaker.Character ? speaker.Character.DisplayName : speaker.Anchor.name;
                    Color color = speaker.Character ? speaker.Character.Color : Color.white;
                    DrawAnchorGizmo(speaker.Anchor, label, color, frameSize * speaker.WindowScale, viewTransform);
                }
            }

            foreach (var namedAnchor in anchors)
            {
                if (namedAnchor.Anchor)
                {
                    DrawAnchorGizmo(namedAnchor.Anchor, namedAnchor.Id, Color.white, frameSize * namedAnchor.WindowScale, viewTransform);
                }
            }
        }

        private static void DrawAnchorGizmo(Transform anchor, string label, Color color, Vector2 frameSize, Transform viewTransform)
        {
            Vector3 frameCenter = anchor.position;
            Vector3 viewDirection = viewTransform ? frameCenter - viewTransform.position : anchor.forward;
            Quaternion facing = viewDirection.sqrMagnitude > Mathf.Epsilon ? Quaternion.LookRotation(viewDirection, Vector3.up) : anchor.rotation;
            Gizmos.color = color;
            Gizmos.matrix = Matrix4x4.TRS(frameCenter, facing, Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(frameSize.x, frameSize.y, 0f));
            Gizmos.matrix = Matrix4x4.identity;
            UnityEditor.Handles.Label(frameCenter, label);
        }
#endif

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

        private (Transform Anchor, float WindowScale) ResolveAnchor(DialogueCharacter character, string anchorId, Transform fallback)
        {
            if (!string.IsNullOrWhiteSpace(anchorId))
            {
                foreach (var namedAnchor in anchors)
                {
                    if (namedAnchor.Id == anchorId && namedAnchor.Anchor)
                    {
                        return (namedAnchor.Anchor, namedAnchor.WindowScale);
                    }
                }

                Debug.LogWarning($"Dialogue anchor '{anchorId}' is not set up on {name}.", this);
            }

            var speaker = FindSpeaker(character);
            return speaker != null && speaker.Anchor ? (speaker.Anchor, speaker.WindowScale) : (fallback, DefaultWindowScale);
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
