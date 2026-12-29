using System.Collections.Generic;
using DanWRTools.Audio;
using DanWRTools.DevConsole;
using NightHotel.GameData;
using UnityEngine;
using VContainer;

namespace NightHotel.Features.DevConsole
{
    public sealed class SnapshotCommand : ConsoleCommand<string>
    {
        private const float FadeSeconds = 0.5f;

        public override string Name => "snapshot";

        public override string Description => "Pushes an audio snapshot from the dev console config, or releases it when it is already pushed.";

        private readonly Dictionary<AudioSnapshot, SnapshotHandle> _pushedSnapshots = new();
        private IAudioService _audioService;
        private DevConsoleConfig _config;

        [Inject]
        public void Construct(IAudioService audioService, DevConsoleConfig config)
        {
            _audioService = audioService;
            _config = config;
        }

        protected override void Execute(string snapshotName)
        {
            var snapshot = DevConsoleConfig.FindByName(_config.AudioSnapshots, snapshotName);
            if (!snapshot)
            {
                Debug.LogWarning($"No audio snapshot '{snapshotName}' in the dev console config");
                return;
            }

            if (_pushedSnapshots.Remove(snapshot, out var handle))
            {
                handle.Release(FadeSeconds);
                Debug.Log($"Released snapshot {snapshot.name}");
                return;
            }

            handle = _audioService.PushSnapshot(snapshot, FadeSeconds);
            if (handle.IsValid)
            {
                _pushedSnapshots.Add(snapshot, handle);
                Debug.Log($"Pushed snapshot {snapshot.name}");
            }
        }
    }
}
