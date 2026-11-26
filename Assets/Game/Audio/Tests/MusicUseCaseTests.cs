using System.Collections.Generic;
using System.Reflection;
using AudioEngine;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Audio;

namespace Game.AudioEngine.Adapters.Tests
{
    public sealed class MusicUseCaseTests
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
            Assert.IsFalse(MusicUseCase.HasClips(null));
            Assert.IsFalse(MusicUseCase.HasClips(Catalog()));
            Assert.IsTrue(MusicUseCase.HasClips(Catalog(_clip)));
        }

        [Test]
        public void Playable_AnEmptyCatalogIsSilence()
        {
            MusicCatalog full = Catalog(_clip);
            Assert.AreSame(full, MusicUseCase.Playable(full));
            Assert.IsNull(MusicUseCase.Playable(Catalog()));
            Assert.IsNull(MusicUseCase.Playable(null));
        }

        [Test]
        public void HangarCatalog_FallsBackToTheMenuMusic()
        {
            MusicCatalog hangar = Catalog(_clip);
            MusicCatalog menu = Catalog(_clip);
            Assert.AreSame(hangar, MusicUseCase.HangarCatalog(hangar, menu));
            Assert.AreSame(menu, MusicUseCase.HangarCatalog(Catalog(), menu));
        }

        [Test]
        public void IsSameRequest_ComparesWithTheNextWhileOneIsComing()
        {
            MusicCatalog a = Catalog(_clip);
            MusicCatalog b = Catalog(_clip);
            Assert.IsTrue(MusicUseCase.IsSameRequest(a, false, null, a));
            Assert.IsFalse(MusicUseCase.IsSameRequest(b, false, null, a));
            Assert.IsTrue(MusicUseCase.IsSameRequest(b, true, b, a));
            Assert.IsFalse(MusicUseCase.IsSameRequest(a, true, b, a));
        }

        [Test]
        public void PickBattleMusic_EliteThenLayersThenCatalog()
        {
            Assert.AreEqual(BattleMusic.Elite, MusicUseCase.PickBattleMusic(true, true, true));
            Assert.AreEqual(BattleMusic.Layers, MusicUseCase.PickBattleMusic(true, false, true));
            Assert.AreEqual(BattleMusic.Layers, MusicUseCase.PickBattleMusic(false, true, true));
            Assert.AreEqual(BattleMusic.Catalog, MusicUseCase.PickBattleMusic(false, false, false));
        }

        [Test]
        public void ForcesPeak_OnlyForAnEliteWithoutMusic()
        {
            Assert.IsTrue(MusicUseCase.ForcesPeak(true, false));
            Assert.IsFalse(MusicUseCase.ForcesPeak(true, true));
            Assert.IsFalse(MusicUseCase.ForcesPeak(false, false));
        }

        [Test]
        public void FadeStep_IsAShareOfTheFadeTime_OrAllAtOnce()
        {
            Assert.AreEqual(0.25f, MusicUseCase.FadeStep(0.5f, 2f), 1e-5f);
            Assert.AreEqual(1f, MusicUseCase.FadeStep(0.5f, 0f));
        }

        [Test]
        public void StepFade_OutSwitchesAtSilence_InStopsAtFull()
        {
            MusicFade fade = MusicFade.Out;
            float level = 0.5f;
            Assert.IsFalse(MusicUseCase.StepFade(ref fade, ref level, 0.25f, true));
            Assert.AreEqual(0.25f, level, 1e-5f);
            Assert.IsTrue(MusicUseCase.StepFade(ref fade, ref level, 0.25f, true));
            Assert.AreEqual(0f, level);

            level = 0.9f;
            Assert.IsTrue(MusicUseCase.StepFade(ref fade, ref level, 0.1f, false), "nothing playing: switch at once");

            fade = MusicFade.In;
            level = 0.8f;
            Assert.IsFalse(MusicUseCase.StepFade(ref fade, ref level, 0.5f, true));
            Assert.AreEqual(1f, level);
            Assert.AreEqual(MusicFade.None, fade);

            Assert.IsFalse(MusicUseCase.StepFade(ref fade, ref level, 0.5f, true));
            Assert.AreEqual(1f, level);
        }

        [Test]
        public void IsTrackFinished_ByThePlayer_OrBySilenceAfterTheGrace()
        {
            Assert.IsTrue(MusicUseCase.IsTrackFinished(MusicPlayer.State.FINISHED, 0f, true, true));
            Assert.IsTrue(MusicUseCase.IsTrackFinished(MusicPlayer.State.PLAYING, 1f, true, false));
            Assert.IsFalse(MusicUseCase.IsTrackFinished(MusicPlayer.State.PLAYING, 0.1f, true, false), "still starting");
            Assert.IsFalse(MusicUseCase.IsTrackFinished(MusicPlayer.State.PLAYING, 1f, true, true));
            Assert.IsFalse(MusicUseCase.IsTrackFinished(MusicPlayer.State.PLAYING, 1f, false, false));
            Assert.IsFalse(MusicUseCase.IsTrackFinished(MusicPlayer.State.IDLE, 1f, true, false));
        }

        [Test]
        public void Tracks_InOrderOrShuffled()
        {
            MusicCatalog catalog = Catalog(_clip);
            Assert.IsInstanceOf<SequenceTrackEnumerator>(MusicUseCase.Tracks(catalog, false));
            Assert.IsInstanceOf<RandomTrackEnumerator>(MusicUseCase.Tracks(catalog, true));
        }

        [Test]
        public void Route_SendsToTheGroup_AndPlaysThroughThePause()
        {
            var go = new GameObject("Source");
            _made.Add(go);
            AudioSource source = go.AddComponent<AudioSource>();
            MusicUseCase.Route(source, null);
            Assert.IsTrue(source.ignoreListenerPause);
            Assert.DoesNotThrow(() => MusicUseCase.Route(null, (AudioMixerGroup)null));
        }
    }
}
