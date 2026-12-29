using DanWRTools.Audio;
using DanWRTools.DevConsole;
using NightHotel.GameData;
using UnityEngine;
using VContainer;

namespace NightHotel.Features.DevConsole
{
    public sealed class AudioParameterCommand : ConsoleCommand<string, float>
    {
        public override string Name => "audioparam";

        public override string Usage => "audioparam <parameter> <value>";

        public override string Description => "Sets a global audio parameter from the dev console config.";

        private IAudioService _audioService;
        private DevConsoleConfig _config;

        [Inject]
        public void Construct(IAudioService audioService, DevConsoleConfig config)
        {
            _audioService = audioService;
            _config = config;
        }

        protected override void Execute(string parameterName, float value)
        {
            var parameter = DevConsoleConfig.FindByName(_config.AudioParameters, parameterName);
            if (!parameter)
            {
                Debug.LogWarning($"No audio parameter '{parameterName}' in the dev console config");
                return;
            }

            _audioService.SetGlobalParameter(parameter, value);
            Debug.Log($"{parameter.name} set to {_audioService.GetGlobalParameter(parameter)}");
        }
    }
}
