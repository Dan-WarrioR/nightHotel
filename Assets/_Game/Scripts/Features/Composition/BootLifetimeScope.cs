using NightHotel.Features.GameStates;
using VContainer;

namespace NightHotel.Features.Composition
{
    public sealed class BootLifetimeScope : SceneLifetimeScope<BootState>
    {
        protected override void ConfigureScene(IContainerBuilder builder)
        {
            builder.Register<BootState>(Lifetime.Singleton);
        }
    }
}
