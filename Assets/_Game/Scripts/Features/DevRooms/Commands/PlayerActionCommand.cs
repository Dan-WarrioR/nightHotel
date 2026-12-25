using DanWRTools.DevConsole;
using UnityEngine;
using VContainer;

namespace NightHotel.Features.DevRooms.Commands
{
    public sealed class PlayerActionCommand : ConsoleCommand<string>
    {
        public override string Name => "action";

        public override string Description => "Plays an arm action on the player, e.g. action CheckWatch";

        private DevHubLink _link;

        [Inject]
        public void Construct(DevHubLink link)
        {
            _link = link;
        }

        protected override void Execute(string stateName)
        {
            var hub = _link.Hub;
            if (!hub)
            {
                Debug.LogWarning("The DevHub scene is not loaded");
                return;
            }

            hub.Player.Actions.Play(stateName);
        }
    }
}
