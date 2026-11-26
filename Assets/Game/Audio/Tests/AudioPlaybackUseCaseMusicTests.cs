using System.Collections.Generic;
using System.Reflection;
using AudioEngine;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Audio;

namespace Game.AudioEngine.Adapters.Tests
{
    public sealed class AudioPlaybackUseCaseMusicTests
    {
        private readonly List<Object> _made = new();
        private AudioClip _clip;

        [SetUp]
        public void SetUp()
        {
            _clip = AudioClip.Create("Track", 441, 1, 44100, false);
            _made.Add(_clip);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object made in _made)
                Object.DestroyImmediate(made);
            _made.Clear();
        }

        private MusicCatalog Catalog(params AudioClip[] clips)
        {
            var catalog = ScriptableObject.CreateInstance<MusicCatalog>();
            typeof(MusicCatalog).GetField("clips", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(catalog, new List<AudioClip>(clips));
            _made.Add(catalog);
            return catalog;
        }

        [Test]
        public void HasClips_NeedsACatalogWithAClip()
        {
            Assert.IsFalse(AudioPlaybackUseCase.HasClips(null));
            Assert.IsFalse(AudioPlaybackUseCase.HasClips(Catalog()));
            Assert.IsTrue(AudioPlaybackUseCase.HasClips(Catalog(_clip)));
        }

        [Test]
        public void Playable_AnEmptyCatalogIsSilence()
        {
            MusicCatalog full = Catalog(_clip);
            Assert.AreSame(full, AudioPlaybackUseCase.Playable(full));
            Assert.IsNull(AudioPlaybackUseCase.Playable(Catalog()));
            Assert.IsNull(AudioPlaybackUseCase.Playable(null));
        }

        [Test]
        public void Fallback_TheCatalogWithClips_ElseTheFallback()
        {
            MusicCatalog hangar = Catalog(_clip);
            MusicCatalog menu = Catalog(_clip);
            Assert.AreSame(hangar, AudioPlaybackUseCase.Fallback(hangar, menu));
            Assert.AreSame(menu, AudioPlaybackUseCase.Fallback(Catalog(), menu));
        }

        [Test]
        public void IsSameRequest_ComparesWithTheNextWhileOneIsComing()
        {
            MusicCatalog a = Catalog(_clip);
            MusicCatalog b = Catalog(_clip);
            Assert.IsTrue(AudioPlaybackUseCase.IsSameRequest(a, false, null, a));
            Assert.IsFalse(AudioPlaybackUseCase.IsSameRequest(b, false, null, a));
            Assert.IsTrue(AudioPlaybackUseCase.IsSameRequest(b, true, b, a));
            Assert.IsFalse(AudioPlaybackUseCase.IsSameRequest(a, true, b, a));
        }

        [Test]
        public void PickBattleMusic_EliteThenLayersThenCatalog()
        {
            Assert.AreEqual(BattleMusic.Elite, AudioPlaybackUseCase.PickBattleMusic(true, true, true));
            Assert.AreEqual(BattleMusic.Layers, AudioPlaybackUseCase.PickBattleMusic(true, false, true));
            Assert.AreEqual(BattleMusic.Layers, AudioPlaybackUseCase.PickBattleMusic(false, true, true));
            Assert.AreEqual(BattleMusic.Catalog, AudioPlaybackUseCase.PickBattleMusic(false, false, false));
        }

        [Test]
        public void ForcesPeak_OnlyForAnEliteWithoutMusic()
        {
            Assert.IsTrue(AudioPlaybackUseCase.ForcesPeak(true, false));
            Assert.IsFalse(AudioPlaybackUseCase.ForcesPeak(true, true));
            Assert.IsFalse(AudioPlaybackUseCase.ForcesPeak(false, false));
        }

        [Test]
        public void FadeStep_IsAShareOfTheFadeTime_OrAllAtOnce()
        {
            Assert.AreEqual(0.25f, AudioPlaybackUseCase.FadeStep(0.5f, 2f), 1e-5f);
            Assert.AreEqual(1f, AudioPlaybackUseCase.FadeStep(0.5f, 0f));
        }

        [Test]
        public void StepFade_OutSwitchesAtSilence_InStopsAtFull()
        {
            MusicFade fade = MusicFade.Out;
            float level = 0.5f;
            Assert.IsFalse(AudioPlaybackUseCase.StepFade(ref fade, ref level, 0.25f, true));
            Assert.AreEqual(0.25f, level, 1e-5f);
            Assert.IsTrue(AudioPlaybackUseCase.StepFade(ref fade, ref level, 0.25f, true));
            Assert.AreEqual(0f, level);

            level = 0.9f;
            Assert.IsTrue(AudioPlaybackUseCase.StepFade(ref fade, ref level, 0.1f, false), "nothing playing: switch at once");

            fade = MusicFade.In;
            level = 0.8f;
            Assert.IsFalse(AudioPlaybackUseCase.StepFade(ref fade, ref level, 0.5f, true));
            Assert.AreEqual(1f, level);
            Assert.AreEqual(MusicFade.None, fade);

            Assert.IsFalse(AudioPlaybackUseCase.StepFade(ref fade, ref level, 0.5f, true));
            Assert.AreEqual(1f, level);
        }

        [Test]
        public void IsTrackFinished_ByThePlayer_OrBySilenceAfterTheGrace()
        {
            Assert.IsTrue(AudioPlaybackUseCase.IsTrackFinished(MusicPlayer.State.FINISHED, 0f, true, true));
            Assert.IsTrue(AudioPlaybackUseCase.IsTrackFinished(MusicPlayer.State.PLAYING, 1f, true, false));
            Assert.IsFalse(AudioPlaybackUseCase.IsTrackFinished(MusicPlayer.State.PLAYING, 0.1f, true, false), "still starting");
            Assert.IsFalse(AudioPlaybackUseCase.IsTrackFinished(MusicPlayer.State.PLAYING, 1f, true, true));
            Assert.IsFalse(AudioPlaybackUseCase.IsTrackFinished(MusicPlayer.State.PLAYING, 1f, false, false));
            Assert.IsFalse(AudioPlaybackUseCase.IsTrackFinished(MusicPlayer.State.IDLE, 1f, true, false));
        }

        [Test]
        public void Tracks_InOrderOrShuffled()
        {
            MusicCatalog catalog = Catalog(_clip);
            Assert.IsInstanceOf<SequenceTrackEnumerator>(AudioPlaybackUseCase.Tracks(catalog, false));
            Assert.IsInstanceOf<RandomTrackEnumerator>(AudioPlaybackUseCase.Tracks(catalog, true));
        }

        [Test]
        public void Route_SendsToTheGroup_AndPlaysThroughThePause()
        {
            var go = new GameObject("Source");
            _made.Add(go);
            AudioSource source = go.AddComponent<AudioSource>();
            AudioPlaybackUseCase.Route(source, null);
            Assert.IsTrue(source.ignoreListenerPause);
            Assert.DoesNotThrow(() => AudioPlaybackUseCase.Route(null, (AudioMixerGroup)null));
        }
    }
}
