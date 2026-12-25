using System.Linq;
using DanWRTools.DevConsole;
using UnityEngine;
using VContainer;

namespace NightHotel.Features.DevRooms.Commands
{
    public sealed class DevRoomsCommand : ConsoleCommand
    {
        public override string Name => "rooms";

        public override string Description => "Lists the dev rooms you can teleport to.";

        private DevHubLink _link;

        [Inject]
        public void Construct(DevHubLink link)
        {
            _link = link;
        }

        protected override void Execute()
        {
            var hub = _link.Hub;
            Debug.Log(hub ? $"Dev rooms: {string.Join(", ", hub.Rooms.Select(room => room.Name))}" : "The DevHub scene is not loaded");
        }
    }
}
