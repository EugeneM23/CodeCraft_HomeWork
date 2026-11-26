using AudioEngine;
using NUnit.Framework;
using UnityEngine;

namespace Game.AudioEngine.Adapters.Tests
{
    public sealed class GameAudioUseCaseTests
    {
        private const string ID = "Test/Sound";

        [Test]
        public void CanPlay_OnlyWhenReadyAndNotPaused()
        {
            Assert.IsTrue(GameAudioUseCase.CanPlay(true, false));
            Assert.IsFalse(GameAudioUseCase.CanPlay(true, true));
            Assert.IsFalse(GameAudioUseCase.CanPlay(false, false));
        }

        [Test]
        public void Play_WithoutALevel_PlaysNothing()
        {
            Assert.IsFalse(GameAudioUseCase.Play(null, ID, Vector3.zero));
            var go = new GameObject("Follow");
            try
            {
                Assert.IsFalse(GameAudioUseCase.Play(null, ID, go.transform));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void StartLoop_WithoutALevel_HandsBackNoHandle()
        {
            Assert.IsFalse(GameAudioUseCase.StartLoop(null, ID, Vector3.zero, out AudioEventHandle atPoint));
            Assert.IsFalse(atPoint.IsValid);
            Assert.IsFalse(GameAudioUseCase.StartLoop(null, ID, (Transform)null, out AudioEventHandle following));
            Assert.IsFalse(following.IsValid);
        }

        [Test]
        public void StopLoop_ClearsTheHandle_EvenWhenTheLevelIsGoing()
        {
            AudioEventHandle handle = default;
            GameAudioUseCase.StopLoop(ref handle, false, 0.3f);
            Assert.IsFalse(handle.IsValid);
            GameAudioUseCase.StopLoop(ref handle, true, 0f);
            Assert.IsFalse(handle.IsValid);
        }

        [Test]
        public void SetPaused_WithoutABank_KeepsTheState()
        {
            Assert.IsFalse(GameAudioUseCase.SetPaused(null, false, true));
            Assert.IsTrue(GameAudioUseCase.SetPaused(null, true, false));
        }

        [Test]
        public void NeedsLoad_OnlyClipsNotInMemory()
        {
            Assert.IsTrue(GameAudioUseCase.NeedsLoad(AudioDataLoadState.Unloaded));
            Assert.IsTrue(GameAudioUseCase.NeedsLoad(AudioDataLoadState.Failed));
            Assert.IsFalse(GameAudioUseCase.NeedsLoad(AudioDataLoadState.Loading));
            Assert.IsFalse(GameAudioUseCase.NeedsLoad(AudioDataLoadState.Loaded));
        }

        [Test]
        public void Preload_LoadsUnloadedClips_AndSkipsEmptySlots()
        {
            AudioClip clip = AudioClip.Create("Preload", 441, 1, 44100, false);
            try
            {
                Assert.DoesNotThrow(() => GameAudioUseCase.Preload(new[] { null, clip }));
                Assert.IsFalse(GameAudioUseCase.NeedsLoad(clip.loadState));
            }
            finally
            {
                Object.DestroyImmediate(clip);
            }
        }
    }
}
