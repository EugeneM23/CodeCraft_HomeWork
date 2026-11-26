using System.Collections.Generic;
using Game.Voxels;
using Ticking;
using UnityEngine;
using UnityEngine.Audio;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Something in the houses (the user): now and then, as the tank drives by a house, a sound from inside it — one of
    /// Resources/Sounds/House — quiet, from a spot within its walls, through the Ambient mixer group. Not often: a while
    /// between any two, longer between two from the same house. Which, when and where: <see cref="HouseSoundUseCase"/>.
    /// </summary>
    public sealed class SandboxHouseSounds : MonoBehaviour, IUpdateListener
    {
        private const string FOLDER = "Sounds/House";

        private AudioClip[] _clips;
        private GameContext _game;   // the level whose alarm hushes it (SandboxHorde.Create gives it)
        private AudioSource _source;
        private float _nextAt;
        private float _cutAt = float.MaxValue;
        private readonly List<AudioClip> _bag = new();
        private AudioClip _lastClip;

        /// <summary>A house is sounding now: the music (SandboxMusic) ducks under it.</summary>
        public static bool Sounding { get; private set; }
        private float _housesAt;
        private readonly List<VoxelBody> _houses = new();
        private readonly Dictionary<VoxelBody, float> _quietUntil = new();
        private readonly PlayerTank _player = new();
        private readonly List<Transform> _ours = new();
        private bool _looped;

        /// <summary>The level whose alarm (<see cref="SandboxAlarm"/>) it listens to; null: never a fight.</summary>
        public void Init(GameContext game) => _game = game;

        private void Start()
        {
            _clips = Resources.LoadAll<AudioClip>(FOLDER);
            if (_clips == null || _clips.Length == 0)
            {
                Debug.LogWarning("SandboxHouseSounds: no clips in Resources/" + FOLDER);
                enabled = false;
                return;
            }
            GameObject go = new("HouseSound");
            go.transform.SetParent(transform, false);
            _source = go.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0.3f;         // from the house, but heard well from the road
            _source.rolloffMode = AudioRolloffMode.Linear;
            _source.minDistance = 10f;
            _source.maxDistance = 45f;
            _source.dopplerLevel = 0f;
            _source.outputAudioMixerGroup = Group("Ambient") ?? Group("Effects");
            _nextAt = Time.time + Random.Range(HouseSoundUseCase.GAP_MIN, HouseSoundUseCase.GAP_MAX);
        }

        private void OnEnable() => _looped = GameTicks.TryAdd(this);

        private void OnDisable()
        {
            if (_looped)
                GameTicks.Remove(this);
            _looped = false;
        }

        private void Update() // perf-ok: ticks itself only without the game loop
        {
            if (!_looped)
                OnUpdate(Time.deltaTime);
        }

        // On the game loop with the app: a whisper is a game event, nothing to do while paused
        public void OnUpdate(float deltaTime)
        {
            if (_source == null)
                return; // Start has not run yet
            // Monsters on the player (the user): the houses hush - what plays fades out, nothing new starts.
            bool fight = SandboxAlarm.Attacked(_game);
            if (_source.isPlaying)
            {
                _source.volume = HouseSoundUseCase.FadedVolume(_source.volume, fight, Time.time >= _cutAt, deltaTime);
                if (_source.volume <= 0f)
                    _source.Stop();
            }
            Sounding = _source != null && _source.isPlaying;
            float t = Time.time;
            if (TimerUseCase.TryFire(ref _housesAt, t, HouseSoundUseCase.HOUSES_EVERY))
                HouseSoundUseCase.CollectHouses(VoxelWorld.Bodies, _houses);
            if (t < _nextAt || _source.isPlaying || fight)
                return;

            _player.Refresh();
            HouseSoundUseCase.CollectOurs(_player.Transform, AllyTankBrain.All, _ours);
            if (_ours.Count == 0)
                return;
            VoxelBody pick = HouseSoundUseCase.PickHouse(_houses, _ours, _quietUntil, t);
            if (pick == null)
                return;

            _nextAt = t + Random.Range(HouseSoundUseCase.GAP_MIN, HouseSoundUseCase.GAP_MAX);
            if (Random.value > HouseSoundUseCase.CHANCE)
                return;
            Play(pick, t);
        }

        /// <summary>A voice from the house <paramref name="pick"/> now: from its red window (SandboxAtmosphere's rule), else a spot inside it.</summary>
        private void Play(VoxelBody pick, float t)
        {
            AudioClip clip = _lastClip = HouseSoundUseCase.NextClip(_bag, _clips, _lastClip);
            _cutAt = t + Random.Range(HouseSoundUseCase.MAX_MIN, HouseSoundUseCase.MAX_MAX); // a long one (41 s) does not hold the stage
            _source.pitch = Random.Range(0.9f, 1.05f);
            // The rule (the user): a whispering house has a red window - it lights up for as long, the sound comes from it.
            if (SandboxAtmosphere.Whisper(pick, Mathf.Min(clip.length / _source.pitch, _cutAt - t), out Vector3 window))
                _source.transform.position = window;
            else
                _source.transform.position = HouseSoundUseCase.SpotIn(pick.WorldBounds);
            _source.volume = 1f;
            _source.PlayOneShot(clip, HouseSoundUseCase.VOLUME);
            _quietUntil[pick] = t + Random.Range(HouseSoundUseCase.HOUSE_GAP_MIN, HouseSoundUseCase.HOUSE_GAP_MAX);
        }

        private static AudioMixerGroup Group(string name)
        {
            foreach (AudioMixerGroup g in Resources.FindObjectsOfTypeAll<AudioMixerGroup>())
                if (g != null && g.name == name)
                    return g;
            return null;
        }
    }
}
