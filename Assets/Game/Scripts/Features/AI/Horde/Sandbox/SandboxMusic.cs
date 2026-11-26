using Game.AudioEngine.Adapters;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The sandbox's background music (the user's track, Resources/Music/SandboxHorror): looped, through the Music mixer
    /// group so the settings' music volume applies, while the Silent Hill mood (SandboxAtmosphere, O) is on. The game's
    /// own music is stopped meanwhile; switched off, the track fades out and the battle music comes back.
    /// </summary>
    public sealed class SandboxMusic : MonoBehaviour
    {
        private const string CLIP = "Music/SandboxHorror";
        private const float VOLUME = 0.7f;
        private const float FADE = 2f;          // s in and out
        private const string FIGHT_CLIP = "Music/SandboxFight";
        private const float FIGHT_VOLUME = 0.35f;  // the user: in a fight, not loud
        private const float FIGHT_IN = 1.5f;       // s
        private const float FIGHT_OUT = 4f;
        private const float FIGHT_DUCK = 0f;       // the user: the fight's track instead of the background, which plays out of a fight

        private GameContext _game;   // the level whose alarm hushes it (SandboxHorde.Create gives it)
        private AudioSource _source;
        private bool _playing;
        private AudioSource _fight;

        /// <summary>The level whose alarm (<see cref="SandboxAlarm"/>) it listens to; null: never a fight.</summary>
        public void Init(GameContext game) => _game = game;

        private void Start()
        {
            AudioClip clip = Resources.Load<AudioClip>(CLIP);
            if (clip == null)
            {
                Debug.LogWarning("SandboxMusic: no Resources/" + CLIP);
                enabled = false;
                return;
            }
            _source = gameObject.AddComponent<AudioSource>();
            _source.clip = clip;
            _source.loop = true;
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _source.volume = 0f;
            _source.outputAudioMixerGroup = MusicGroup();

            AudioClip fight = Resources.Load<AudioClip>(FIGHT_CLIP);
            if (fight != null)
            {
                _fight = gameObject.AddComponent<AudioSource>();
                _fight.clip = fight;
                _fight.loop = true;
                _fight.playOnAwake = false;
                _fight.spatialBlend = 0f;
                _fight.volume = 0f;
                _fight.outputAudioMixerGroup = _source.outputAudioMixerGroup;
            }
        }

        private void Update() // perf-ok: ticks during pause (music fade on unscaled time)
        {
            bool want = SandboxAtmosphere.On;
            if (want && !_playing)
            {
                _playing = true;
                if (AppAudio.Instance != null)
                    AppAudio.Instance.StopMusicNow();
                if (!_source.isPlaying)
                    _source.Play();
            }
            else if (!want && _playing)
            {
                _playing = false;
                if (AppAudio.Instance != null)
                    AppAudio.Instance.PlayBattleMusic();
            }

            // A fight (the user's track, quiet): it comes in over the background, which sinks under it; after the fight it
            // fades out slowly and the background comes back.
            bool fight = _playing && _fight != null && SandboxAlarm.Attacked(_game);
            if (_fight != null)
            {
                if (fight && !_fight.isPlaying)
                    _fight.Play();
                float to = fight ? FIGHT_VOLUME : 0f;
                float speed = FIGHT_VOLUME / (fight ? FIGHT_IN : FIGHT_OUT);
                _fight.volume = Mathf.MoveTowards(_fight.volume, to, speed * Time.unscaledDeltaTime);
                if (!fight && _fight.volume <= 0f && _fight.isPlaying)
                    _fight.Stop();
            }

            // Down under a sound from a house (SandboxHouseSounds), so it is heard; and under the fight's music.
            float duck = SandboxHouseSounds.Sounding ? 0.5f : 1f;
            if (_fight != null && _fight.isPlaying)
                duck = Mathf.Min(duck, Mathf.Lerp(1f, FIGHT_DUCK, _fight.volume / FIGHT_VOLUME));
            float target = _playing ? VOLUME * duck : 0f;
            _source.volume = Mathf.MoveTowards(_source.volume, target, VOLUME / FADE * Time.unscaledDeltaTime);
            if (!_playing && _source.volume <= 0f && _source.isPlaying)
                _source.Stop();

            // The game may start its battle music again (a new wave, an elite): cut it at once, every frame, while ours plays
            // (the user: the old music was heard at the start).
            if (_playing)
            {
                if (AppAudio.Instance != null)
                    AppAudio.Instance.StopMusicNow();
            }
        }

        private void OnDestroy()
        {
            if (_playing && AppAudio.Instance != null)
                AppAudio.Instance.PlayBattleMusic();
        }

        // The Music group of the game's mixer: whatever source of the app's audio already goes to it.
        private static UnityEngine.Audio.AudioMixerGroup MusicGroup()
        {
            if (AppAudio.Instance == null)
                return null;
            foreach (AudioSource s in AppAudio.Instance.GetComponentsInChildren<AudioSource>(true))
                if (s.outputAudioMixerGroup != null && s.outputAudioMixerGroup.name.Contains("Music"))
                    return s.outputAudioMixerGroup;
            return null;
        }
    }
}
