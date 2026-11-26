using NUnit.Framework;

namespace Game.Tests
{
    public sealed class AudioSettingsUseCaseTests
    {
        [Test]
        public void Set_EachChannel_WritesOnlyItsOwnField()
        {
            AudioSettingsData audio = new();

            AudioSettingsUseCase.Set(audio, AudioChannel.Music, 0.3f);

            Assert.That(AudioSettingsUseCase.Get(audio, AudioChannel.Music), Is.EqualTo(0.3f));
            Assert.That(audio.music, Is.EqualTo(0.3f));
            Assert.That(audio.master, Is.EqualTo(1f));
            Assert.That(audio.effects, Is.EqualTo(1f));
        }

        [Test]
        public void Set_OutOfRange_IsClampedToZeroOne()
        {
            AudioSettingsData audio = new();

            AudioSettingsUseCase.Set(audio, AudioChannel.Ui, 1.7f);
            AudioSettingsUseCase.Set(audio, AudioChannel.Ambient, -0.5f);

            Assert.That(audio.ui, Is.EqualTo(1f));
            Assert.That(audio.ambient, Is.EqualTo(0f));
        }

        [Test]
        public void ApplyAll_SetsEveryChannelOnceWithItsOwnVolume()
        {
            AudioSettingsData audio = new() { master = 0.9f, music = 0.1f, effects = 0.2f, ui = 0.3f, ambient = 0.4f };
            FakeAudioVolumes volumes = new();

            AudioSettingsUseCase.ApplyAll(audio, volumes);

            Assert.That(volumes.Calls.Count, Is.EqualTo(5));
            Assert.That(volumes.GetVolume(AudioChannel.Master), Is.EqualTo(0.9f));
            Assert.That(volumes.GetVolume(AudioChannel.Music), Is.EqualTo(0.1f));
            Assert.That(volumes.GetVolume(AudioChannel.Effects), Is.EqualTo(0.2f));
            Assert.That(volumes.GetVolume(AudioChannel.Ui), Is.EqualTo(0.3f));
            Assert.That(volumes.GetVolume(AudioChannel.Ambient), Is.EqualTo(0.4f));
        }

        [Test]
        public void ApplyAll_MasterFirst()
        {
            FakeAudioVolumes volumes = new();

            AudioSettingsUseCase.ApplyAll(new AudioSettingsData(), volumes);

            Assert.That(volumes.Calls[0].Channel, Is.EqualTo(AudioChannel.Master));
        }

        [Test]
        public void ApplyAll_Silence_SetsZeros()
        {
            AudioSettingsData audio = new() { master = 0f, music = 0f, effects = 0f, ui = 0f, ambient = 0f };
            FakeAudioVolumes volumes = new();

            AudioSettingsUseCase.ApplyAll(audio, volumes);

            Assert.That(volumes.Calls.Count, Is.EqualTo(5));
            foreach ((AudioChannel _, float volume) in volumes.Calls)
                Assert.That(volume, Is.EqualTo(0f));
        }

        [Test]
        public void ApplyAll_NoVolumes_DoesNothing() =>
            Assert.DoesNotThrow(() => AudioSettingsUseCase.ApplyAll(new AudioSettingsData(), null));
    }
}
