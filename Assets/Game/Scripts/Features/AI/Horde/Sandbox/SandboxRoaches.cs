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
    /// targets, crush and deaths as the zombies. Y lets a swarm out round the zombies' spawn point.
    /// </summary>
    public sealed class SandboxRoaches : MonoBehaviour, IUpdateListener
    {
        private const int SWARM = 80;
        private const float RADIUS = 8f;
        private const int TRIES = 6;

        private SandboxHordeConfig _config;
        private HordeBehaviour _horde;
        private Unity.Mathematics.Random _random = new(977);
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

            var options = JsonUtility.FromJson<HordeOptions>(JsonUtility.ToJson(config.horde ?? new HordeOptions()));
            // A roach: about a metre long at render scale 1, shown at 0.7, fast, a little weaker than a zombie, a smaller bite.
            options.crawler.renderScale = 0.7f; // the user: 30 % smaller
            options.crawler.speed = 6f;
            options.crawler.radius = 0.28f;
            options.crawler.health = 12f;
            options.crawler.biteDps = 3f;
            options.crawler.jerk = 1f; // dash, freeze, dash (the user: more repulsive)
            // They climb (the user): those with no place at the tank run straight over the houses in the way - up the wall,
            // over the roof, down the other side - instead of round them; the swarm pours over the town.
            options.crawler.climbSpeed = 4.5f;
            options.crawler.overrun = 0.85f;
            options.crawler.weave = 0.4f; // the user: some snake along in wide swings, breaking up the swarm's outline
            options.crawlShare = 0f;
            // What spills from a crushed or shot one: a pale yellowish goo, not blood (the user: more repulsive).
            // A yellowish slime as dark as the zombies' blood, so it does not stand out (the user; was a pale cream).
            options.bloodPalette = Varied(new[] { new Color(0.42f, 0.37f, 0.09f), new Color(0.31f, 0.27f, 0.06f), new Color(0.52f, 0.46f, 0.14f) });
            options.capacity = 4096;
            // They climb onto the tank (the user), the zombies do not: this horde leaps whatever the game's switch says.
            options.riders.enabled = true;
            options.riders.alwaysLeap = true;
            HordeRidingSettings ride = options.riders.Settings;
            ride.MaxRiders = 48;          // the user: they cover the whole tank
            ride.LeapGap = 0.06f;         // one after another, quickly
            ride.LeapRange = 3f;
            ride.LeapChance = 1f;
            ride.MaxLeapTankSpeed = 12f;
            // Onto a tank pivoting on the spot too, and they hold on while it turns (the user: they could not get on).
            ride.MaxLeapYawRate = 6f;     // rad/s: about any turn
            ride.TurnThreshold = 3f;      // rad/s before a turn starts to shake them off (the zombies': 0.8)
            ride.Scurriers = 14;          // the user: those with no place run about over the others, a few, not the swarm
            options.riders.settings = ride;
            HordeInstaller installer = HordeSpawn.CreateInScene(config.roachArt, options);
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

        // ---- Their sounds (the user: more repulsive), made from noise here, the project has none: a dry rustle of
        // shells and legs that swells with how many are about the tank, a hiss now and then (the hissing cockroach), and
        // a crunch for each one that dies by the tank. ----
        private const float NEAR = 9f;          // m round the tank that counts for the rustle
        private const int RUSTLE_FULL = 40;     // this many about it: the rustle at full
        private const float RUSTLE_VOLUME = 0.55f;
        private const float HISS_VOLUME = 0.7f;
        private const float CRUNCH_VOLUME = 0.9f;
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
            if (t >= _countAt)
            {
                _countAt = t + 0.25f;
                _near = 0;
                HordeSimulation sim = _horde.Simulation;
                if (sim != null && tank != null)
                    for (int i = 0; i < sim.HighWater && _near < RUSTLE_FULL; i++)
                        if (sim.IsSlotLive(i) && math.distancesq(sim.GetTargetPosition(i), (float3)tank.position) < NEAR * NEAR)
                            _near++;
            }
            if (tank != null)
            {
                _rustle.transform.position = tank.position;
                _voice.transform.position = tank.position;
            }
            float want = RUSTLE_VOLUME * Mathf.Clamp01(_near / (float)RUSTLE_FULL);
            _rustle.volume = Mathf.MoveTowards(_rustle.volume, want, deltaTime * 0.8f);

            // A hiss now and then from the crowd at the tank.
            if (_near > 3 && t >= _hissAt)
            {
                _hissAt = t + UnityEngine.Random.Range(1.5f, 4.5f) * (RUSTLE_FULL / (float)Mathf.Max(_near, 8)) * 0.5f;
                _voice.pitch = UnityEngine.Random.Range(0.8f, 1.25f);
                _voice.PlayOneShot(_hiss, HISS_VOLUME * UnityEngine.Random.Range(0.6f, 1f));
            }

            // One fewer about the tank: a crunch (a few at most a second).
            int alive = _horde.AliveCount;
            if (alive < _lastAlive && _near > 0 && t >= _crunchAt)
            {
                _crunchAt = t + 0.07f;
                _voice.pitch = UnityEngine.Random.Range(0.85f, 1.2f);
                _voice.PlayOneShot(_crunches[UnityEngine.Random.Range(0, _crunches.Length)], CRUNCH_VOLUME);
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
            _rustle.clip = Rustle();
            _rustle.loop = true;
            _rustle.volume = 0f;
            _rustle.Play();
            _voice = Source("RoachVoice");
            _hiss = Hiss();
            _crunches = new[] { Crunch(1), Crunch(2), Crunch(3) };
        }

        private const int RATE = 44100;

        // Dry clicks of shells and claws, scattered: sparse sharp ticks over a faint scratchy hiss, two seconds, looped.
        private static AudioClip Rustle()
        {
            var rng = new Unity.Mathematics.Random(31);
            int length = RATE * 2;
            var data = new float[length];
            float last = 0f;
            for (int i = 0; i < length; i++)
            {
                float white = rng.NextFloat(-1f, 1f);
                float high = white - last; // a crude high-pass: scratchy
                last = white;
                data[i] = high * 0.05f;
            }
            for (int k = 0; k < 900; k++)
            {
                int at = rng.NextInt(0, length - 400);
                float amp = rng.NextFloat(0.1f, 0.45f);
                int len = rng.NextInt(60, 300);
                for (int j = 0; j < len; j++)
                    data[at + j] += rng.NextFloat(-1f, 1f) * amp * math.exp(-j / (len * 0.25f));
            }
            AudioClip clip = AudioClip.Create("RoachRustle", length, 1, RATE, false);
            clip.SetData(data, 0);
            return clip;
        }

        // The hissing cockroach's hiss: breathy noise, a quick swell and a long fade, a little rough.
        private static AudioClip Hiss()
        {
            var rng = new Unity.Mathematics.Random(77);
            int length = (int)(RATE * 0.9f);
            var data = new float[length];
            float a = 0f, b = 0f;
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)length;
                float env = math.saturate(t / 0.08f) * math.pow(1f - t, 1.6f);
                float white = rng.NextFloat(-1f, 1f);
                a = math.lerp(a, white, 0.6f);          // a soft low-pass...
                float band = white - a;                // ...taken off: the breathy middle and top
                b = math.lerp(b, band, 0.5f);
                float rough = 0.75f + 0.25f * math.sin(i * 0.0021f) * math.sin(i * 0.013f);
                data[i] = b * env * rough * 0.9f;
            }
            AudioClip clip = AudioClip.Create("RoachHiss", length, 1, RATE, false);
            clip.SetData(data, 0);
            return clip;
        }

        // A crunch: a cracking shell - a burst of hard clicks over a short wet squelch.
        private static AudioClip Crunch(uint seed)
        {
            var rng = new Unity.Mathematics.Random(seed * 101u + 7u);
            int length = (int)(RATE * 0.22f);
            var data = new float[length];
            float low = 0f;
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)length;
                float white = rng.NextFloat(-1f, 1f);
                low = math.lerp(low, white, 0.08f);
                data[i] = low * 1.6f * math.exp(-t * 9f); // the squelch
            }
            for (int k = 0; k < 14; k++)
            {
                int at = rng.NextInt(0, length / 2);
                float amp = rng.NextFloat(0.4f, 1f) * (1f - at / (float)length);
                for (int j = 0; j < 90 && at + j < length; j++)
                    data[at + j] += rng.NextFloat(-1f, 1f) * amp * math.exp(-j / 18f);
            }
            AudioClip clip = AudioClip.Create("RoachCrunch" + seed, length, 1, RATE, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// The slime in several colours (the user: ±10 % hue and saturation): each base colour plus two variants with
        /// the hue and the saturation each moved by up to ±10 % of their value. Fixed seed: the same shades every load.
        /// </summary>
        private static Color[] Varied(Color[] bases)
        {
            const int PER_BASE = 3;
            var random = new Unity.Mathematics.Random(0x51A3E1u);
            var colours = new Color[bases.Length * PER_BASE];
            for (int b = 0; b < bases.Length; b++)
            {
                Color.RGBToHSV(bases[b], out float h, out float s, out float v);
                colours[b * PER_BASE] = bases[b];
                for (int k = 1; k < PER_BASE; k++)
                {
                    float hue = h * (1f + random.NextFloat(-0.1f, 0.1f));
                    float sat = Mathf.Clamp01(s * (1f + random.NextFloat(-0.1f, 0.1f)));
                    colours[b * PER_BASE + k] = Color.HSVToRGB(hue, sat, v);
                }
            }

            return colours;
        }

        /// <summary>A swarm out now, round the zombies' spawn point.</summary>
        public int Release()
        {
            HordeNavGrid grid = _horde?.Grid;
            if (grid == null)
                return 0;
            float3 centre = SandboxHordeBehaviour.SpawnCentre(_config);
            float baseHeight = SandboxHordeBehaviour.GroundHeight(grid, centre, _config.spawnRadius);
            int spawned = 0;
            for (int n = 0; n < SWARM; n++)
                for (int attempt = 0; attempt < TRIES; attempt++)
                {
                    float2 offset = _random.NextFloat2Direction() * (RADIUS * math.sqrt(_random.NextFloat()));
                    var at = new float3(centre.x + offset.x, baseHeight, centre.z + offset.y);
                    float h = grid.HeightAt(at);
                    if (float.IsNaN(h) || h > baseHeight + 1.5f || h < baseHeight - 2f)
                        continue;
                    at.y = h;
                    if (_horde.Spawn(EnemyKind.Crawler, at, 1f, 1f))
                        spawned++;
                    break;
                }
            return spawned;
        }
    }
}
