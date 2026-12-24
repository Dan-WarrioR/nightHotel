using System.Collections.Generic;
using NightHotel.Features.Input;
using NightHotel.GameData.DialogueSystem;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using VContainer;

namespace NightHotel.Features.DialogueSystem
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class DialogueHistoryView : MonoBehaviour
    {
        private const string RootElementName = "history";
        private const string EntriesElementName = "entries";
        private const string HiddenClassName = "history--hidden";
        private const string EntryClassName = "history__entry";
        private const string ChoiceEntryClassName = "history__entry--choice";
        private const string ChosenOptionPrefix = "» ";
        private const int MaxEntries = 12;

        [SerializeField, Required, FoldoutGroup("References")] private UIDocument document;

        private readonly Queue<Label> _labels = new();
        private InputService _inputService;
        private DialoguePresenter _presenter;
        private VisualElement _root;
        private VisualElement _entries;
        private bool _isOpen;

#if UNITY_EDITOR
        private void OnValidate()
        {
            document ??= GetComponent<UIDocument>();
        }
#endif

        [Inject]
        public void Construct(InputService inputService, DialoguePresenter presenter)
        {
            _inputService = inputService;
            _presenter = presenter;
            _inputService.Actions.Player.DialogueHistory.performed += OnToggle;
            _presenter.LineShown += OnLineShown;
            _presenter.OptionChosen += OnOptionChosen;
        }

        private void OnEnable()
        {
            _root = document.rootVisualElement.Q(RootElementName);
            _entries = document.rootVisualElement.Q(EntriesElementName);
            _root.EnableInClassList(HiddenClassName, !_isOpen);
            foreach (var label in _labels)
            {
                _entries.Add(label);
            }
        }

        private void OnDestroy()
        {
            if (_inputService != null)
            {
                _inputService.Actions.Player.DialogueHistory.performed -= OnToggle;
            }

            if (_presenter)
            {
                _presenter.LineShown -= OnLineShown;
                _presenter.OptionChosen -= OnOptionChosen;
            }
        }

        private void OnToggle(InputAction.CallbackContext context)
        {
            _isOpen = !_isOpen;
            _root.EnableInClassList(HiddenClassName, !_isOpen);
        }

        private void OnLineShown(DialogueCharacter speaker, string text)
        {
            string colorHex = speaker ? ColorUtility.ToHtmlStringRGB(speaker.Color) : string.Empty;
            AddEntry(speaker ? $"<color=#{colorHex}><b>{speaker.DisplayName}</b></color>  {text}" : text, false);
        }

        private void OnOptionChosen(string text)
        {
            AddEntry(ChosenOptionPrefix + text, true);
        }

        private void AddEntry(string text, bool isChoice)
        {
            var label = new Label(text) { enableRichText = true };
            label.AddToClassList(EntryClassName);
            label.EnableInClassList(ChoiceEntryClassName, isChoice);
            _labels.Enqueue(label);
            _entries?.Add(label);
            if (_labels.Count > MaxEntries)
            {
                _labels.Dequeue().RemoveFromHierarchy();
            }
        }
    }
}
