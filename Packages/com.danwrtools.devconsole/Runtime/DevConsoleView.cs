using System;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace DanWRTools.DevConsole
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class DevConsoleView : MonoBehaviour
    {
        private const int MaxLines = 300;
        private const int MaxHints = 6;
        private const char WordSeparator = ' ';
        private const char TabCharacter = '\t';
        private const char NoCharacter = '\0';
        private const string PanelName = "dev-console";
        private const string OutputName = "dev-console-output";
        private const string InputName = "dev-console-input";
        private const string HintsName = "dev-console-hints";
        private const string ClockName = "dev-console-clock";
        private const string TitleName = "dev-console-title";
        private const string LineClassName = "dev-console__line";
        private const string LineTimeClassName = "dev-console__line-time";
        private const string LineTextClassName = "dev-console__line-text";
        private const string OpenClassName = "dev-console--open";
        private const string LineTimeFormat = "HH:mm:ss";
        private const string ClockFormat = "hh:mm tt";
        private const long ClockIntervalMilliseconds = 1000;

        [SerializeField] private UIDocument document;
        [SerializeField] private string title = "Console";

        public event Action Opened;

        public event Action Closed;

        public bool IsOpen { get; private set; }

        public DeveloperConsole Console => _console ??= new DeveloperConsole();

        private readonly StringBuilder _hintText = new();
        private string _completion;
        private bool _isOpeningKeyHeld;
        private DeveloperConsole _console;
        private VisualElement _panel;
        private ScrollView _output;
        private TextField _input;
        private Label _hints;
        private Label _clock;
        private IVisualElementScheduledItem _clockUpdate;

#if UNITY_EDITOR
        private void OnValidate()
        {
            document ??= GetComponent<UIDocument>();
        }
#endif

        public void Open()
        {
            if (IsOpen)
            {
                return;
            }

            IsOpen = true;
            _isOpeningKeyHeld = true;
            SetInputText(string.Empty);
            _panel.EnableInClassList(OpenClassName, true);
            _input.schedule.Execute(_input.Focus);
            Opened?.Invoke();
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            IsOpen = false;
            _isOpeningKeyHeld = false;
            SetInputText(string.Empty);
            _input.Blur();
            _panel.EnableInClassList(OpenClassName, false);
            Closed?.Invoke();
        }

        public void Toggle()
        {
            if (IsOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

        private void Awake()
        {
            if (!Debug.isDebugBuild)
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
            }
        }

        private void OnEnable()
        {
            VisualElement root = document.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            _panel = root.Q<VisualElement>(PanelName);
            _output = root.Q<ScrollView>(OutputName);
            _input = root.Q<TextField>(InputName);
            _hints = root.Q<Label>(HintsName);
            _clock = root.Q<Label>(ClockName);
            root.Q<Label>(TitleName).text = title;
            _panel.EnableInClassList(OpenClassName, IsOpen);
            UpdateHints(_input.value);
            UpdateClock();
            _clockUpdate = _clock.schedule.Execute(UpdateClock).Every(ClockIntervalMilliseconds);

            _input.RegisterCallback<KeyDownEvent>(OnInputKeyDown, TrickleDown.TrickleDown);
            _input.RegisterCallback<KeyUpEvent>(OnInputKeyUp, TrickleDown.TrickleDown);
            _input.RegisterCallback<NavigationMoveEvent>(OnInputNavigationMove, TrickleDown.TrickleDown);
            _input.RegisterValueChangedCallback(OnInputChanged);
            Console.LineAdded += AddLine;
        }

        private void OnDisable()
        {
            _input.UnregisterCallback<KeyDownEvent>(OnInputKeyDown, TrickleDown.TrickleDown);
            _input.UnregisterCallback<KeyUpEvent>(OnInputKeyUp, TrickleDown.TrickleDown);
            _input.UnregisterCallback<NavigationMoveEvent>(OnInputNavigationMove, TrickleDown.TrickleDown);
            _input.UnregisterValueChangedCallback(OnInputChanged);
            Console.LineAdded -= AddLine;
            _clockUpdate.Pause();
        }

        private void OnDestroy()
        {
            _console?.Dispose();
        }

        private void OnInputKeyDown(KeyDownEvent keyDownEvent)
        {
            if (_isOpeningKeyHeld && keyDownEvent.character != NoCharacter)
            {
                keyDownEvent.StopPropagation();
            }
            else if (keyDownEvent.keyCode == KeyCode.Return || keyDownEvent.keyCode == KeyCode.KeypadEnter)
            {
                string input = _input.value;
                SetInputText(string.Empty);
                Console.Submit(input);
                _input.schedule.Execute(_input.Focus);
                keyDownEvent.StopPropagation();
            }
            else if (keyDownEvent.keyCode == KeyCode.Tab || keyDownEvent.character == TabCharacter)
            {
                if (keyDownEvent.keyCode == KeyCode.Tab && _completion != null)
                {
                    SetInputText(_completion + WordSeparator);
                }

                keyDownEvent.StopPropagation();
            }
            else if (keyDownEvent.keyCode == KeyCode.Escape)
            {
                Close();
                keyDownEvent.StopPropagation();
            }
        }

        private void OnInputKeyUp(KeyUpEvent keyUpEvent)
        {
            _isOpeningKeyHeld = false;
        }

        private void OnInputNavigationMove(NavigationMoveEvent navigationMoveEvent)
        {
            navigationMoveEvent.StopPropagation();
            _input.focusController?.IgnoreEvent(navigationMoveEvent);
        }

        private void SetInputText(string text)
        {
            _input.value = text;
            _input.SelectRange(text.Length, text.Length);
        }

        private void OnInputChanged(ChangeEvent<string> changeEvent)
        {
            UpdateHints(changeEvent.newValue);
        }

        private void UpdateHints(string input)
        {
            _hintText.Clear();
            _completion = null;

            int commandStart = ConsoleInputSplitter.GetLastCommandStart(input);
            string trimmedInput = input.Substring(commandStart).TrimStart();
            string completionPrefix = input.Substring(0, input.Length - trimmedInput.Length);
            int separatorIndex = trimmedInput.IndexOf(WordSeparator);
            bool isTypingArguments = separatorIndex >= 0;
            string typedName = isTypingArguments ? trimmedInput.Substring(0, separatorIndex) : trimmedInput;
            int hintCount = 0;

            foreach (ConsoleCommandBase command in Console.Commands)
            {
                if (typedName.Length == 0 || hintCount == MaxHints)
                {
                    break;
                }

                bool isMatch = isTypingArguments
                    ? string.Equals(command.Name, typedName, StringComparison.OrdinalIgnoreCase)
                    : command.Name.StartsWith(typedName, StringComparison.OrdinalIgnoreCase);
                if (!isMatch)
                {
                    continue;
                }

                if (hintCount > 0)
                {
                    _hintText.AppendLine();
                }

                _hintText.Append($"↳ {command.Usage}  {command.Description}");
                _completion ??= completionPrefix + command.Name;
                hintCount++;
            }

            _hints.text = _hintText.ToString();
            _hints.style.display = hintCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void UpdateClock()
        {
            _clock.text = DateTime.Now.ToString(ClockFormat, CultureInfo.InvariantCulture);
        }

        private void AddLine(string text)
        {
            Label time = new(DateTime.Now.ToString(LineTimeFormat, CultureInfo.InvariantCulture));
            time.AddToClassList(LineTimeClassName);
            Label message = new(text);
            message.AddToClassList(LineTextClassName);

            VisualElement line = new();
            line.AddToClassList(LineClassName);
            line.Add(time);
            line.Add(message);
            _output.Add(line);

            if (_output.childCount > MaxLines)
            {
                _output.RemoveAt(0);
            }

            _output.schedule.Execute(() => _output.ScrollTo(line));
        }
    }
}
