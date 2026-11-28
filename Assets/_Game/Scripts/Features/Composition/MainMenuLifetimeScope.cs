using NightHotel.Features.GameStates;
using VContainer;

namespace NightHotel.Features.Composition
{
    public sealed class MainMenuLifetimeScope : SceneLifetimeScope<MainMenuState>
    {
        protected override void ConfigureScene(IContainerBuilder builder)
        {
            builder.Register<MainMenuState>(Lifetime.Singleton);
        }
    }
}
