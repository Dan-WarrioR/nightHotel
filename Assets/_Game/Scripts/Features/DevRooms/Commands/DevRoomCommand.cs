using System;
using DanWRTools.DevConsole;
using UnityEngine;
using VContainer;

namespace NightHotel.Features.DevRooms.Commands
{
    public sealed class DevRoomCommand : ConsoleCommand<string>
    {
        private const string HubName = "hub";

        public override string Name => "room";

        public override string Description => "Teleports to a dev room by name, or back with: room hub";

        private DevHubLink _link;

        [Inject]
        public void Construct(DevHubLink link)
        {
            _link = link;
        }

        protected override void Execute(string roomName)
        {
            var hub = _link.Hub;
            if (!hub)
            {
                Debug.LogWarning("The DevHub scene is not loaded");
                return;
            }

            if (string.Equals(roomName, HubName, StringComparison.OrdinalIgnoreCase))
            {
                hub.ReturnToHub();
                return;
            }

            if (!hub.TryEnterRoom(roomName))
            {
                Debug.LogWarning($"Unknown dev room {roomName}. Type rooms to list them");
            }
        }
    }
}
