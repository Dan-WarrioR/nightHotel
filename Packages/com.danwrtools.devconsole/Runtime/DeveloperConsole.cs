using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace DanWRTools.DevConsole
{
    public sealed class DeveloperConsole : IDisposable
    {
        private const char WordSeparator = ' ';
        private const string WarningColor = "#E8B450";
        private const string ErrorColor = "#E5604F";
        private const string InputColor = "#DEB86E";

        public DeveloperConsole()
        {
            Application.logMessageReceived += OnLogMessageReceived;
        }

        public static IReadOnlyList<IConsoleCommand> Commands => _commands ??= CreateCommands();

        public event Action<string> LineAdded;

        private static IReadOnlyList<IConsoleCommand> _commands;

        public void Submit(string input)
        {
            string[] words = input.Split(WordSeparator, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0)
            {
                return;
            }

            LineAdded?.Invoke(Format("> " + string.Join(WordSeparator, words), InputColor));

            string commandName = words[0];
            IConsoleCommand command = FindCommand(Commands, commandName);
            if (command == null)
            {
                Debug.LogWarning($"Unknown command '{commandName}'.");
                return;
            }

            try
            {
                command.Execute(words[1..]);
            }
            catch (Exception exception)
            {
                Debug.LogError($"'{command.Name}' failed: {exception.Message}\nUsage: {command.Usage}");
            }
        }

        public void Dispose()
        {
            Application.logMessageReceived -= OnLogMessageReceived;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCommands()
        {
            _commands = null;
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

        private static IConsoleCommand FindCommand(IReadOnlyList<IConsoleCommand> commands, string commandName)
        {
            foreach (IConsoleCommand command in commands)
            {
                if (string.Equals(command.Name, commandName, StringComparison.OrdinalIgnoreCase))
                {
                    return command;
                }
            }

            return null;
        }

        private static IReadOnlyList<IConsoleCommand> CreateCommands()
        {
            List<IConsoleCommand> commands = new();

            foreach (Type commandType in FindCommandTypes())
            {
                IConsoleCommand command;
                try
                {
                    command = (IConsoleCommand)Activator.CreateInstance(commandType);
                }
                catch (Exception exception)
                {
                    Debug.LogError($"Console command {commandType.Name} could not be created (it needs a public parameterless constructor): {(exception.InnerException ?? exception).Message}");
                    continue;
                }

                if (FindCommand(commands, command.Name) != null)
                {
                    Debug.LogError($"Console command '{command.Name}' from {commandType.Name} is already registered.");
                    continue;
                }

                commands.Add(command);
            }

            commands.Sort((left, right) => string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase));
            return commands;
        }

        private static IEnumerable<Type> FindCommandTypes()
        {
            Type commandInterface = typeof(IConsoleCommand);
            Assembly packageAssembly = commandInterface.Assembly;
            string packageAssemblyName = packageAssembly.GetName().Name;

            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly != packageAssembly && !ReferencesAssembly(assembly, packageAssemblyName))
                {
                    continue;
                }

                foreach (Type type in assembly.GetTypes())
                {
                    if (type.IsClass && !type.IsAbstract && commandInterface.IsAssignableFrom(type))
                    {
                        yield return type;
                    }
                }
            }
        }

        private static bool ReferencesAssembly(Assembly assembly, string assemblyName)
        {
            foreach (AssemblyName reference in assembly.GetReferencedAssemblies())
            {
                if (reference.Name == assemblyName)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
