using System.Text;
using UnityEngine;

namespace DanWRTools.DevConsole
{
    internal sealed class HelpCommand : ConsoleCommand
    {
        public HelpCommand(DeveloperConsole console)
        {
            _console = console;
        }

        public override string Name => "help";

        public override string Description => "Lists all commands.";

        private readonly DeveloperConsole _console;

        protected override void Execute()
        {
            StringBuilder helpText = new();
            foreach (ConsoleCommandBase command in _console.Commands)
            {
                helpText.AppendLine($"{command.Usage}  -  {command.Description}");
            }

            Debug.Log(helpText.ToString().TrimEnd());
        }
    }
}
