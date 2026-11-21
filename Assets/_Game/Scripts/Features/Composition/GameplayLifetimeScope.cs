using NightHotel.Features.Player;
using VContainer;
using VContainer.Unity;

namespace NightHotel.Features.Composition
{
    public sealed class GameplayLifetimeScope : InspectorLifetimeScope
    {
        protected override void ConfigureServices(IContainerBuilder builder)
        {
            builder.RegisterEntryPoint<PlayerController>();
        }
    }
}