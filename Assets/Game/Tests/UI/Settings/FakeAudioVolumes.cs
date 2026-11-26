using System.Collections.Generic;

namespace Game.Tests
{
    /// <summary>Remembers every SetVolume call, in order: no AudioListener or mixer is touched.</summary>
    public sealed class FakeAudioVolumes : IAudioVolumes
    {
        public readonly List<(AudioChannel Channel, float Volume)> Calls = new();
        private readonly Dictionary<AudioChannel, float> _volumes = new();

        public float GetVolume(AudioChannel channel) => _volumes.TryGetValue(channel, out float volume) ? volume : 1f;

        public void SetVolume(AudioChannel channel, float volume)
        {
            Calls.Add((channel, volume));
            _volumes[channel] = volume;
        }
    }
}
