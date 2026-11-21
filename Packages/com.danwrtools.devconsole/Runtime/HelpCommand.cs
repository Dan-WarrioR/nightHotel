using System.Text;
using UnityEngine;

namespace DanWRTools.DevConsole
{
    public sealed class HelpCommand : IConsoleCommand
    {
        public string Name => "help";

        public string Description => "Lists all commands.";

        public string Usage => "help";

        public void Execute(string[] arguments)
        {
            StringBuilder helpText = new();
            foreach (IConsoleCommand command in DeveloperConsole.Commands)
            {
                helpText.AppendLine($"{command.Usage}  -  {command.Description}");
            }

            Debug.Log(helpText.ToString().TrimEnd());
        }
    }
}
