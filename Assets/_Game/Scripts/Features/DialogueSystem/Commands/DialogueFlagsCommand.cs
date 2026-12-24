using DanWRTools.DevConsole;
using UnityEngine;
using VContainer;

namespace NightHotel.Features.DialogueSystem.Commands
{
    public sealed class DialogueFlagsCommand : ConsoleCommand
    {
        public override string Name => "flags";

        public override string Description => "Lists the dialogue flags that are set.";

        private DialogueFlags _flags;

        [Inject]
        public void Construct(DialogueFlags flags)
        {
            _flags = flags;
        }

        protected override void Execute()
        {
            Debug.Log(_flags.All.Count == 0 ? "No dialogue flags are set" : $"Dialogue flags: {string.Join(", ", _flags.All)}");
        }
    }
}
