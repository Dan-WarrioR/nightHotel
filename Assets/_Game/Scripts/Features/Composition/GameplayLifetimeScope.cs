using NightHotel.Features.GameStates;
using NightHotel.Features.Player;
using VContainer;
using VContainer.Unity;

namespace NightHotel.Features.Composition
{
    public sealed class GameplayLifetimeScope : SceneLifetimeScope<PlayingState>
    {
        protected override void ConfigureScene(IContainerBuilder builder)
        {
            builder.Register<GameState>(Lifetime.Singleton);
            builder.Register<PlayingState>(Lifetime.Singleton);
            builder.Register<PauseState>(Lifetime.Singleton);
            builder.RegisterEntryPoint<PlayerController>();
        }
    }
}
