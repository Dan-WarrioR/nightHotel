using DanWRTools.Audio.Implementations.Unity;
using NightHotel.Features.DevRooms;
using NightHotel.Features.DialogueSystem;
using NightHotel.Features.GameStates;
using NightHotel.Features.Input;
using NightHotel.Features.Player;
using NightHotel.Features.Rendering;
using NightHotel.Features.SceneManagement;
using NightHotel.GameData;
using Sirenix.OdinInspector;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace NightHotel.Features.Composition
{
    public sealed class CoreLifetimeScope : InspectorLifetimeScope
    {
        [SerializeField, Required] private GameScenesConfig scenesConfig;
        [SerializeField, Required] private DevConsoleConfig devConsoleConfig;

        protected override void ConfigureServices(IContainerBuilder builder)
        {
            builder.RegisterInstance(scenesConfig);
            builder.RegisterInstance(devConsoleConfig);
            builder.Register<PlayerLink>(Lifetime.Singleton);
            builder.Register<InputService>(Lifetime.Singleton);
            builder.Register<DialogueFlags>(Lifetime.Singleton);
            builder.Register<DevHubLink>(Lifetime.Singleton);
            builder.Register<SceneLoader>(Lifetime.Singleton);
            builder.Register<SceneLoadingState>(Lifetime.Singleton);
            builder.RegisterEntryPoint<DebugVolumeVisibility>().AsSelf();
            builder.RegisterEntryPoint<UnityAudioService>();
        }
    }
}
