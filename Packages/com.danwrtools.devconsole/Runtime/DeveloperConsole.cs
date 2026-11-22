using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace DanWRTools.DevConsole
{
    public sealed class DeveloperConsole : IDisposable
    {
        private const string InputPrefix = "> ";
        private const string WarningColor = "#EEBE5C";
        private const string ErrorColor = "#F0685C";
        private const string InputColor = "#6EA8FE";

        public DeveloperConsole()
        {
            _parsers = new ConsoleParsers();
            Register(new HelpCommand(this));

            foreach (Type commandType in ConsoleTypeScanner.FindConcreteTypes(typeof(ConsoleCommandBase)))
            {
                if (commandType != typeof(HelpCommand) && ConsoleTypeScanner.TryCreate(commandType, out ConsoleCommandBase command))
                {
                    Register(command);
                }
            }

            Application.logMessageReceived += OnLogMessageReceived;
        }

        public event Action<string> LineAdded;

        public IReadOnlyList<ConsoleCommandBase> Commands => _commands;

        private readonly ConsoleParsers _parsers;
        private readonly List<ConsoleCommandBase> _commands = new();
        private readonly Dictionary<string, ConsoleCommandBase> _commandsByName = new(StringComparer.OrdinalIgnoreCase);

        public void Submit(string input)
        {
            string trimmedInput = input.Trim();
            if (trimmedInput.Length == 0)
            {
                return;
            }

            LineAdded?.Invoke(Format(InputPrefix + trimmedInput, InputColor));

            foreach (List<string> words in ConsoleInputSplitter.Split(trimmedInput))
            {
                Execute(words);
            }
        }

        public void Dispose()
        {
            Application.logMessageReceived -= OnLogMessageReceived;
        }

        private void Register(ConsoleCommandBase command)
        {
            string commandTypeName = command.GetType().Name;
            if (!ConsoleInputSplitter.IsValidCommandName(command.Name))
            {
                Debug.LogError($"Console command {commandTypeName} has an invalid name '{command.Name}' (it must be non-empty, without spaces, quotes, ';' or '|').");
                return;
            }

            if (_commandsByName.TryGetValue(command.Name, out ConsoleCommandBase registeredCommand))
            {
                Debug.LogError($"Console command '{command.Name}' from {commandTypeName} is ignored: {registeredCommand.GetType().Name} already uses that name.");
                return;
            }

            StringBuilder generatedUsage = new(command.Name);
            foreach (Type parameterType in command.ParameterTypes)
            {
                if (!_parsers.TryGet(parameterType, out ConsoleParameterParser parser))
                {
                    Debug.LogError($"Console command '{command.Name}' from {commandTypeName} is ignored: no parser for {parameterType.Name}.");
                    return;
                }

                generatedUsage.Append(" <").Append(parser.TypeName).Append('>');
            }

            command.GeneratedUsage = generatedUsage.ToString();
            _commandsByName.Add(command.Name, command);

            int insertIndex = _commands.FindIndex(existingCommand => string.Compare(existingCommand.Name, command.Name, StringComparison.OrdinalIgnoreCase) > 0);
            _commands.Insert(insertIndex < 0 ? _commands.Count : insertIndex, command);
        }

        private void Execute(IReadOnlyList<string> words)
        {
            string commandName = words[0];
            if (!_commandsByName.TryGetValue(commandName, out ConsoleCommandBase command))
            {
                Debug.LogWarning($"Unknown command '{commandName}'.");
                return;
            }

            int argumentCount = words.Count - 1;
            if (argumentCount != command.ParameterTypes.Count)
            {
                Debug.LogWarning($"'{command.Name}' expects {command.ParameterTypes.Count} argument(s), got {argumentCount}.\nUsage: {command.Usage}");
                return;
            }

            try
            {
                command.Invoke(new ConsoleArguments(words, 1, _parsers));
            }
            catch (ConsoleArgumentException exception)
            {
                Debug.LogWarning($"{exception.Message}\nUsage: {command.Usage}");
            }
            catch (Exception exception)
            {
                Debug.LogError($"'{command.Name}' failed: {exception.Message}");
            }
        }

        private void OnLogMessageReceived(string message, string stackTrace, LogType logType)
        {
            switch (logType)
            {
                case LogType.Log:
                    LineAdded?.Invoke(Format(message, null));
                    break;
                case LogType.Warning:
                    LineAdded?.Invoke(Format(message, WarningColor));
                    break;
                default:
                    LineAdded?.Invoke(Format(message, ErrorColor));
                    break;
            }
        }

        private static string Format(string text, string color)
        {
            string literalText = $"<noparse>{text}</noparse>";
            return color == null ? literalText : $"<color={color}>{literalText}</color>";
        }
    }
}
