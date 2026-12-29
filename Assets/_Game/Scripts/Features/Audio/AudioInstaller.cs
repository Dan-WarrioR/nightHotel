using DanWRTools.Audio.Implementations.Unity;
using NightHotel.GameData.Audio;
using NightHotel.GameData.Tags;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace NightHotel.Features.Audio
{
    public sealed class AudioInstaller : IInstaller
    {
        private readonly AudioTagReactions _tagReactions;
        private readonly GameTagEventBusAsset _eventBus;

        public AudioInstaller(AudioTagReactions tagReactions, GameTagEventBusAsset eventBus)
        {
            Debug.Assert(tagReactions, "The audio installer needs the audio tag reactions.");
            Debug.Assert(eventBus, "The audio installer needs the gameplay tag event bus.");
            _tagReactions = tagReactions;
            _eventBus = eventBus;
        }

        public void Install(IContainerBuilder builder)
        {
            builder.RegisterEntryPoint<UnityAudioService>();
            builder.RegisterEntryPoint<AudioTagListener>()
                .WithParameter(_tagReactions)
                .WithParameter(_eventBus);
        }
    }
}
