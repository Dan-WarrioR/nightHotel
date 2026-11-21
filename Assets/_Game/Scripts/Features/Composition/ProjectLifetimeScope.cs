using NightHotel.Features.Input;
using VContainer;

namespace NightHotel.Features.Composition
{
    public sealed class ProjectLifetimeScope : InspectorLifetimeScope
    {
        protected override void ConfigureServices(IContainerBuilder builder)
        {
            builder.Register<InputService>(Lifetime.Singleton);
        }
    }
}