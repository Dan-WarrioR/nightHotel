using DanWRTools.Audio;
using DanWRTools.DevConsole;
using NightHotel.GameData;
using UnityEngine;
using VContainer;

namespace NightHotel.Features.DevConsole
{
    public sealed class MusicCommand : ConsoleCommand<string>
    {
        private const string OffArgument = "off";
        private const float FadeSeconds = 2f;

        public override string Name => "music";

        public override string Usage => "music <track|off>";

        public override string Description => "Requests a music track from the dev console config at Event priority, or releases that request.";

        private IAudioService _audioService;
        private DevConsoleConfig _config;
        private MusicHandle _handle;

        [Inject]
        public void Construct(IAudioService audioService, DevConsoleConfig config)
        {
            _audioService = audioService;
            _config = config;
        }

        protected override void Execute(string trackName)
        {
            _handle.Release(FadeSeconds);
            _handle = MusicHandle.Invalid;
            if (string.Equals(trackName, OffArgument, System.StringComparison.OrdinalIgnoreCase))
            {
                Debug.Log("Console music request released");
                return;
            }

            var track = DevConsoleConfig.FindByName(_config.MusicTracks, trackName);
            if (!track)
            {
                Debug.LogWarning($"No music track '{trackName}' in the dev console config");
                return;
            }

            _handle = _audioService.RequestMusic(track, MusicPriority.Event, FadeSeconds);
            Debug.Log($"Requested music {track.name}");
        }
    }
}
