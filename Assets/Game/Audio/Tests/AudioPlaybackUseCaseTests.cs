using AudioEngine;
using NUnit.Framework;
using UnityEngine;

namespace Game.AudioEngine.Adapters.Tests
{
    public sealed class AudioPlaybackUseCaseTests
    {
        private const string ID = "Test/Sound";

        [Test]
        public void CanPlay_OnlyWhenReadyAndNotPaused()
        {
            Assert.IsTrue(AudioPlaybackUseCase.CanPlay(true, false));
            Assert.IsFalse(AudioPlaybackUseCase.CanPlay(true, true));
            Assert.IsFalse(AudioPlaybackUseCase.CanPlay(false, false));
        }

        [Test]
        public void Play_WithoutALevel_PlaysNothing()
        {
            Assert.IsFalse(AudioPlaybackUseCase.Play(null, ID, Vector3.zero));
            var go = new GameObject("Follow");
            try
            {
                Assert.IsFalse(AudioPlaybackUseCase.Play(null, ID, go.transform));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void StartLoop_WithoutALevel_HandsBackNoHandle()
        {
            Assert.IsFalse(AudioPlaybackUseCase.StartLoop(null, ID, Vector3.zero, out AudioEventHandle atPoint));
            Assert.IsFalse(atPoint.IsValid);
            Assert.IsFalse(AudioPlaybackUseCase.StartLoop(null, ID, (Transform)null, out AudioEventHandle following));
            Assert.IsFalse(following.IsValid);
        }

        [Test]
        public void StopLoop_ClearsTheHandle_EvenWhenTheLevelIsGoing()
        {
            AudioEventHandle handle = default;
            AudioPlaybackUseCase.StopLoop(ref handle, false, 0.3f);
            Assert.IsFalse(handle.IsValid);
            AudioPlaybackUseCase.StopLoop(ref handle, true, 0f);
            Assert.IsFalse(handle.IsValid);
        }

        [Test]
        public void SetPaused_WithoutABank_KeepsTheState()
        {
            Assert.IsFalse(AudioPlaybackUseCase.SetPaused(null, false, true));
            Assert.IsTrue(AudioPlaybackUseCase.SetPaused(null, true, false));
        }

        [Test]
        public void NeedsLoad_OnlyClipsNotInMemory()
        {
            Assert.IsTrue(AudioPlaybackUseCase.NeedsLoad(AudioDataLoadState.Unloaded));
            Assert.IsTrue(AudioPlaybackUseCase.NeedsLoad(AudioDataLoadState.Failed));
            Assert.IsFalse(AudioPlaybackUseCase.NeedsLoad(AudioDataLoadState.Loading));
            Assert.IsFalse(AudioPlaybackUseCase.NeedsLoad(AudioDataLoadState.Loaded));
        }

        [Test]
        public void Preload_LoadsUnloadedClips_AndSkipsEmptySlots()
        {
            AudioClip clip = AudioClip.Create("Preload", 441, 1, 44100, false);
            try
            {
                Assert.DoesNotThrow(() => AudioPlaybackUseCase.Preload(new[] { null, clip }));
                Assert.IsFalse(AudioPlaybackUseCase.NeedsLoad(clip.loadState));
            }
            finally
            {
                Object.DestroyImmediate(clip);
            }
        }
    }
}
