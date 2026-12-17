using DanWRTools.DevConsole;
using NightHotel.Features.Rendering;
using UnityEngine;
using VContainer;

namespace NightHotel.Features.DevConsole
{
    public sealed class DebugVolumesCommand : ConsoleCommand<bool>
    {
        public override string Name => "debugvolumes";

        public override string Description => "Shows or hides collider and trigger debug volumes in game cameras.";

        private DebugVolumeVisibility _visibility;

        [Inject]
        public void Construct(DebugVolumeVisibility visibility)
        {
            _visibility = visibility;
        }

        protected override void Execute(bool isVisible)
        {
            _visibility.IsVisible = isVisible;
            Debug.Log($"Debug volumes {(isVisible ? "shown" : "hidden")}");
        }
    }
}
