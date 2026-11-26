using System.Collections.Generic;
using Atomic.Entities;
using Game.Horde;
using Unity.Mathematics;
using Ticking;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Cockroaches (the user: the same zombies, another look): a second horde in the sandbox with the roach art
    /// (SandboxHordeConfig.roachArt, Tools/Horde/Bake Roach VAT) - low, quick, many, a weaker bite, the same simulation,
    /// targets, crush and deaths as the zombies (<see cref="RoachSwarmUseCase"/>). Y lets a swarm out round the zombies'
    /// spawn point. Their sounds: <see cref="RoachSoundUseCase"/>.
    /// </summary>
    public sealed class SandboxRoaches : MonoBehaviour, IUpdateListener
    {
        private SandboxHordeConfig _config;
        private HordeBehaviour _horde;
        private Unity.Mathematics.Random _random = new(977);
        private readonly List<float> _heights = new(25);
        private bool _looped;

        /// <summary>The sandbox's roach horde (the debug panel's button).</summary>
        public static SandboxRoaches Active { get; private set; }

        /// <summary>The roach horde (HouseZombies lets the house roaches out into it).</summary>
        public HordeBehaviour Horde => _horde;

        public void Init(SandboxHordeConfig config)
        {
            _config = config;
            if (config.roachArt == null)
            {
                Debug.LogWarning("SandboxRoaches: no roachArt in SandboxHordeConfig (Tools/Horde/Bake Roach VAT).");
                enabled = false;
                return;
            }

            HordeInstaller installer = HordeSpawn.CreateInScene(config.roachArt, RoachSwarmUseCase.OptionsOf(config.horde));
            installer.gameObject.name = "[SandboxRoaches]";
            _horde = installer.Behaviour;
            Active = this;
        }

        private void OnDestroy()
        {
            if (Active == this)
                Active = null;
        }

        private void OnEnable() => _looped = GameTicks.TryAdd(this);

        private void OnDisable()
        {
            if (_looped)
                GameTicks.Remove(this);
            _looped = false;
        }

        private void Update() // perf-ok: the Y key reads input every frame; the sounds tick from the game loop with the app
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.yKey.wasPressedThisFrame)
                Release();
            if (!_looped)
                OnUpdate(Time.deltaTime);
        }

        public void OnUpdate(float deltaTime) => Sounds(deltaTime);

        // ---- Their sounds: what plays and how loud is RoachSoundUseCase's; here the sources follow the tank and play it. ----
        private AudioSource _rustle;
        private AudioSource _voice;
        private AudioClip _hiss;
        private AudioClip[] _crunches;
        private readonly PlayerTank _player = new();
        private float _countAt;
        private int _near;
        private int _lastAlive;
        private float _hissAt;
        private float _crunchAt;

        private void Sounds(float deltaTime)
        {
            if (_horde == null)
                return;
            if (_rustle == null)
                MakeSounds();
            float t = Time.time;
            _player.Refresh();
            Transform tank = _player.Transform;
            if (TimerUseCase.TryFire(ref _countAt, t, RoachSoundUseCase.COUNT_EVERY))
            {
                HordeSimulation sim = _horde.Simulation;
                _near = sim != null && tank != null ? RoachSoundUseCase.CountNear(sim, tank.position) : 0;
            }
            if (tank != null)
            {
                _rustle.transform.position = tank.position;
                _voice.transform.position = tank.position;
            }
            _rustle.volume = RoachSoundUseCase.RustleVolume(_rustle.volume, _near, deltaTime);

            // A hiss now and then from the crowd at the tank.
            if (RoachSoundUseCase.HissDue(_near, t, _hissAt))
            {
                _hissAt = t + RoachSoundUseCase.HissGap(_near, UnityEngine.Random.Range(1.5f, 4.5f));
                _voice.pitch = UnityEngine.Random.Range(0.8f, 1.25f);
                _voice.PlayOneShot(_hiss, RoachSoundUseCase.HISS_VOLUME * UnityEngine.Random.Range(0.6f, 1f));
            }

            // One fewer about the tank: a crunch (a few at most a second).
            int alive = _horde.AliveCount;
            if (RoachSoundUseCase.CrunchDue(alive, _lastAlive, _near, t, ref _crunchAt))
            {
                _voice.pitch = UnityEngine.Random.Range(0.85f, 1.2f);
                _voice.PlayOneShot(_crunches[UnityEngine.Random.Range(0, _crunches.Length)], RoachSoundUseCase.CRUNCH_VOLUME);
            }
            _lastAlive = alive;
        }

        private void MakeSounds()
        {
            UnityEngine.Audio.AudioMixerGroup effects = null;
            foreach (UnityEngine.Audio.AudioMixerGroup g in Resources.FindObjectsOfTypeAll<UnityEngine.Audio.AudioMixerGroup>())
                if (g != null && g.name == "Effects")
                    effects = g;
            AudioSource Source(string name)
            {
                var go = new GameObject(name);
                go.transform.SetParent(transform, false);
                AudioSource s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0.4f;
                s.dopplerLevel = 0f;
                s.outputAudioMixerGroup = effects;
                return s;
            }
            _rustle = Source("RoachRustle");
            _rustle.clip = Clip("RoachRustle", RoachSoundUseCase.RustleSamples());
            _rustle.loop = true;
            _rustle.volume = 0f;
            _rustle.Play();
            _voice = Source("RoachVoice");
            _hiss = Clip("RoachHiss", RoachSoundUseCase.HissSamples());
            _crunches = new[] { Crunch(1), Crunch(2), Crunch(3) };
        }

        private static AudioClip Crunch(uint seed) => Clip("RoachCrunch" + seed, RoachSoundUseCase.CrunchSamples(seed));

        private static AudioClip Clip(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, RoachSoundUseCase.RATE, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>A swarm out now, round the zombies' spawn point.</summary>
        public int Release()
        {
            HordeNavGrid grid = _horde?.Grid;
            if (grid == null)
                return 0;
            return RoachSwarmUseCase.Release(_horde, grid, HordeGroupUseCase.SpawnCentre(_config.spawnCenter), _config.spawnRadius, _heights, ref _random);
        }
    }
}
