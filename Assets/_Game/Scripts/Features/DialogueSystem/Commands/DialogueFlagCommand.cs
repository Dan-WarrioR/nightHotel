using DanWRTools.DevConsole;
using UnityEngine;
using VContainer;

namespace NightHotel.Features.DialogueSystem.Commands
{
    public sealed class DialogueFlagCommand : ConsoleCommand<string, bool>
    {
        public override string Name => "flag";

        public override string Description => "Sets or clears a dialogue flag.";

        private DialogueFlags _flags;

        [Inject]
        public void Construct(DialogueFlags flags)
        {
            _flags = flags;
        }

        protected override void Execute(string flag, bool value)
        {
            _flags.Set(flag, value);
            Debug.Log($"Dialogue flag '{flag}' {(value ? "set" : "cleared")}");
        }
    }
}
