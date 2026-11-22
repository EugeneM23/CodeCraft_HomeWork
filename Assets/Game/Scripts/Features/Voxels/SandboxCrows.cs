using System.Collections.Generic;
using Game.Voxels;
using Ticking;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Crows over the sandbox (the user): two or three flocks of black cube birds, each with a house of its own. A flock
    /// sits on its roof for long stretches; now and then it rises together, wheels over the house and settles back.
    /// A tank driving past the house, a hit on it, or a boss walking by puts the whole flock up: it flies off together,
    /// wheeling as it goes, to another roof.
    /// </summary>
    public sealed class SandboxCrows : MonoBehaviour, IUpdateListener
    {
        private const float SCALE = 1.4f;           // a little big, to read from the tank's camera
        private const float SPEED = 7f;             // m/s cruising
        private const float SCARED_SPEED = 11f;
        private const float TURN = 3f;              // how fast a crow swings its heading (1/s)
        private const float SIT_MIN = 20f;          // s a flock sits before it stretches its wings
        private const float SIT_MAX = 60f;
        private const float WHEEL_MIN = 6f;         // s it wheels over its house before it settles back
        private const float WHEEL_MAX = 12f;
        private const float WHEEL_HEIGHT = 7f;      // m over the roof it wheels
        private const float WHEEL_RADIUS = 5f;
        private const float MOVE_SPEED = 6f;        // m/s the flock's middle travels to a new house
        private const float TANK_NEAR = 9f;         // m from the house a tank puts them up
        private const float BOSS_NEAR = 10f;
        private const float HIT_NEAR = 3f;          // m round the house a bite counts as a hit on it

        private enum FlockState { Sitting, Wheeling, Moving, Landing }
        private enum CrowState { Perched, Flying, Landing, Solo }

        private sealed class Crow
        {
            public Transform Body;
            public Transform Head;
            public Transform WingL;
            public Transform WingR;
            public CrowState State;
            public Vector3 Velocity;
            public Vector3 Perch;
            public float Flap;
            public float Phase;     // its place round the wheel
            public float Radius;
            public float Lift;
            public float Look;
            public float NextAct;      // when a sitting crow does something of its own
            public bool Away;          // sitting off its flock's roof (another roof, the ground)
            public Vector3 SoloMiddle; // the point it wheels round alone
            public float SoloUntil;
            public float LiftAt = float.MaxValue; // when it goes up after its flock
        }

        private sealed class Flock
        {
            public readonly List<Crow> Crows = new();
            public VoxelBody Home;
            public FlockState State;
            public float Until;
            public Vector3 Middle;      // the wheel's middle
            public Vector3 MoveFrom;
            public float MoveStart;
            public float MoveTime;
            public float Spin = 1f;     // which way it wheels
            public float SettledUntil;  // no leader takes it off elsewhere before this
            public float CawAt;         // the next caw from one of them
            public AudioSource Voice;
            public float VoiceStop;     // the racket fades out from here
        }

        // ---- Their voices (the user's clips, Resources/Sounds/Crows): caw_* now and then, flock when they all go up ----
        private const string SOUNDS = "Sounds/Crows";
        private const float CAW_MIN = 25f;   // s before a flock caws again
        private const float CAW_MAX = 40f;
        private const float CAW_NEAR = 14f;  // m from the player's tank a flock flying by caws
        private const float CAW_VOLUME = 0.9f;
        private const float FLOCK_VOLUME = 0.8f;
        private const float SCARED_VOLUME = 1.4f;
        private const float SCARED_TIME = 2f;   // s of racket, then they are gone (the user)
        private const float VOICE_GAP = 15f;    // s: at most one racket from any flock in this long (the user)
        private float _voiceQuietUntil;
        private readonly List<AudioClip> _caws = new();
        private AudioClip _flockClip;
        private UnityEngine.Audio.AudioMixerGroup _ambient;

        private readonly List<Flock> _flocks = new();
        private readonly List<VoxelBody> _houses = new();
        private readonly List<Transform> _tanks = new();
        private float _housesAt;
        private float _tanksAt;
        private bool _built;
        private bool _looped;
        private float _buildAt;
        private Material _black;
        private Material _beak;
        private System.Action<Vector3, float, int> _onCarved;

        private Vector2 _mapMin = new(-36f, -36f);
        private Vector2 _mapMax = new(36f, 36f);

        public void Init(Vector2 mapMin, Vector2 mapMax)
        {
            _mapMin = mapMin;
            _mapMax = mapMax;
        }

        private void OnEnable()
        {
            _buildAt = Time.time + 2f; // the houses' colliders are not up on the first frames
            _onCarved = OnCarved;
            VoxelSignals.Carved += _onCarved;
            _looped = GameTicks.TryAdd(this);
        }

        private void OnDisable()
        {
            VoxelSignals.Carved -= _onCarved;
            if (_looped)
                GameTicks.Remove(this);
            _looped = false;
        }

        private void OnDestroy()
        {
            if (_black != null)
                Destroy(_black);
            if (_beak != null)
                Destroy(_beak);
        }

        private void Update() // perf-ok: ticks itself only without the game loop
        {
            if (!_looped)
                OnUpdate(Time.deltaTime);
        }

        public void OnUpdate(float deltaTime)
        {
            float t = Time.time;
            if (!_built)
            {
                if (t < _buildAt)
                    return;
                RefreshHouses();
                if (_houses.Count == 0)
                {
                    _buildAt = t + 1f;
                    return;
                }
                Build();
                _built = true;
            }

            if (t >= _housesAt)
                RefreshHouses();
            if (t >= _tanksAt)
            {
                _tanksAt = t + 0.5f;
                _tanks.Clear();
                IReadOnlyList<TankInstaller> live = TankInstaller.Live;
                for (int i = 0; i < live.Count; i++)
                    if (live[i] != null)
                        _tanks.Add(live[i].transform);
            }

            float dt = deltaTime;
            foreach (Flock flock in _flocks)
                Step(flock, t, dt);
        }

        // ---- The flocks ----

        private void Build()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            _black = new Material(lit) { color = new Color(0.03f, 0.03f, 0.035f) };
            _black.SetFloat("_Smoothness", 0.35f);
            _beak = new Material(lit) { color = new Color(0.12f, 0.11f, 0.1f) };
            LoadSounds();

            int flocks = Random.Range(2, 4);
            for (int f = 0; f < flocks; f++)
            {
                Flock flock = new() { Spin = Random.value < 0.5f ? -1f : 1f };
                flock.Home = OtherHouse(null);
                if (flock.Home == null)
                    break;
                int birds = Random.Range(6, 9);
                for (int i = 0; i < birds; i++)
                {
                    Crow crow = MakeCrow();
                    crow.Phase = i * Mathf.PI * 2f / birds + Random.Range(-0.3f, 0.3f);
                    crow.Radius = WHEEL_RADIUS * Random.Range(0.6f, 1.3f);
                    crow.Lift = Random.Range(-1.5f, 1.5f);
                    crow.Look = Random.value * 50f;
                    if (TryPerchOn(flock.Home, out Vector3 perch))
                    {
                        crow.Perch = perch;
                        crow.Body.position = perch;
                        crow.Body.rotation = Quaternion.Euler(0f, Random.value * 360f, 0f);
                        crow.State = CrowState.Perched;
                        FoldWings(crow);
                        crow.NextAct = Time.time + Random.Range(2f, 15f);
                    }
                    else
                    {
                        crow.Body.position = flock.Home.WorldBounds.center + Vector3.up * WHEEL_HEIGHT;
                        crow.State = CrowState.Flying;
                    }
                    flock.Crows.Add(crow);
                }
                flock.State = FlockState.Sitting;
                flock.Until = Time.time + Random.Range(SIT_MIN * 0.3f, SIT_MAX);
                flock.Voice = MakeVoice(f);
                flock.CawAt = Time.time + Random.Range(1f, CAW_MAX);
                _flocks.Add(flock);
            }
        }

        private void Step(Flock flock, float t, float dt)
        {
            if (flock.Home == null)
                flock.Home = OtherHouse(null);
            if (flock.Home == null)
                return;

            // Something at their house: the whole flock goes elsewhere.
            if ((flock.State == FlockState.Sitting || flock.State == FlockState.Wheeling || flock.State == FlockState.Landing)
                && Disturbed(flock.Home))
                MoveFlock(flock, true);

            Bounds home = flock.Home.WorldBounds;
            Vector3 over = new(home.center.x, home.max.y + WHEEL_HEIGHT, home.center.z);
            switch (flock.State)
            {
                case FlockState.Sitting:
                    if (t >= flock.Until)
                    {
                        // Stretching their wings: up together, a while over the house, then back down on it.
                        flock.State = FlockState.Wheeling;
                        flock.Middle = over;
                        flock.Until = t + Random.Range(WHEEL_MIN, WHEEL_MAX);
                        Heard(flock);
                        foreach (Crow crow in flock.Crows)
                            Lift(crow, 3.5f + Random.Range(0f, 2f));
                    }
                    break;
                case FlockState.Wheeling:
                    flock.Middle = Vector3.Lerp(flock.Middle, over, 1f - Mathf.Exp(-1f * dt));
                    if (t >= flock.Until)
                        Land(flock, t);
                    break;
                case FlockState.Moving:
                    float k = Mathf.Clamp01((t - flock.MoveStart) / flock.MoveTime);
                    flock.Middle = Vector3.Lerp(flock.MoveFrom, over, Mathf.SmoothStep(0f, 1f, k)) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 4f);
                    if (k >= 1f)
                    {
                        flock.State = FlockState.Wheeling; // a few turns over the new house before they come down
                        flock.Until = t + Random.Range(2f, 4f);
                    }
                    break;
                case FlockState.Landing:
                    bool down = true;
                    foreach (Crow crow in flock.Crows)
                        down &= crow.State == CrowState.Perched;
                    if (down)
                    {
                        flock.State = FlockState.Sitting;
                        flock.Until = t + Random.Range(SIT_MIN, SIT_MAX);
                    }
                    break;
            }

            // The user: no caws but a short racket when scared (FlockSound), cut off after SCARED_TIME.
            if (flock.Voice != null && flock.Voice.isPlaying && (t >= flock.VoiceStop || SandboxAlarm.Attacked))
            {
                flock.Voice.volume = Mathf.MoveTowards(flock.Voice.volume, 0f, dt / 0.3f);
                if (flock.Voice.volume <= 0f)
                    flock.Voice.Stop();
            }

            float spin = flock.Spin * (flock.State == FlockState.Moving ? 1.4f : 0.9f);
            foreach (Crow crow in flock.Crows)
            {
                if (crow.State != CrowState.Flying && t >= crow.LiftAt)
                {
                    crow.LiftAt = float.MaxValue;
                    if (flock.State != FlockState.Sitting)
                        Lift(crow, Random.Range(4f, 8f));
                }
                switch (crow.State)
                {
                    case CrowState.Perched:
                        Perched(crow, t);
                        if (flock.State == FlockState.Sitting && t >= crow.NextAct)
                            Act(flock, crow, t);
                        break;
                    case CrowState.Solo:
                        // Alone, a few turns round its point over the house, then back down on the roof.
                        float sa = crow.Phase + t * 1.3f * flock.Spin;
                        Vector3 spot = crow.SoloMiddle + new Vector3(Mathf.Cos(sa) * 3f, Mathf.Sin(sa * 2f) * 0.5f, Mathf.Sin(sa) * 3f);
                        Fly(crow, spot, SPEED * 0.8f, dt, false);
                        if (t >= crow.SoloUntil && TryPerchOn(flock.Home, out Vector3 back))
                        {
                            crow.Perch = back;
                            crow.State = CrowState.Landing;
                        }
                        break;
                    case CrowState.Flying:
                        // Its place on the flock's wheel, which turns: they keep together and swirl.
                        float a = crow.Phase + t * spin * (SPEED / Mathf.Max(crow.Radius, 1f));
                        Vector3 slot = flock.Middle + new Vector3(Mathf.Cos(a) * crow.Radius, crow.Lift + Mathf.Sin(a * 2f) * 0.6f,
                            Mathf.Sin(a) * crow.Radius);
                        Fly(crow, slot, flock.State == FlockState.Moving ? SCARED_SPEED : SPEED, dt, false);
                        break;
                    case CrowState.Landing:
                        Vector3 to = crow.Perch - crow.Body.position;
                        float d = to.magnitude;
                        if (d < 0.15f)
                        {
                            crow.Body.position = crow.Perch;
                            crow.Velocity = Vector3.zero;
                            crow.State = CrowState.Perched;
                            crow.NextAct = t + Random.Range(4f, 15f);
                            Vector3 flat = crow.Body.forward;
                            flat.y = 0f;
                            crow.Body.rotation = Quaternion.LookRotation(flat.sqrMagnitude > 1e-4f ? flat : Vector3.forward);
                            FoldWings(crow);
                        }
                        else
                            Fly(crow, crow.Perch, Mathf.Lerp(1.2f, SPEED, Mathf.Clamp01(d / 6f)), dt, true);
                        break;
                }
            }
        }

        // A sitting crow's own doings (the user: not sitting still): a hop to another spot on the roof, a few turns
        // alone over the house, a flight to a neighbour's roof or down onto the ground by the house — and back to the
        // flock's roof after a while.
        private void Act(Flock flock, Crow crow, float t)
        {
            crow.NextAct = t + Random.Range(4f, 15f);
            if (crow.Away)
            {
                if (TryPerchOn(flock.Home, out Vector3 home))
                {
                    crow.Perch = home;
                    crow.State = CrowState.Landing;
                    crow.Away = false;
                }
                return;
            }

            float roll = Random.value;
            Vector3 spot;
            if (roll < 0.35f)
            {
                if (TryPerchOn(flock.Home, out spot))
                {
                    crow.Perch = spot;
                    crow.State = CrowState.Landing;
                }
            }
            else if (roll < 0.65f)
            {
                Bounds b = flock.Home.WorldBounds;
                crow.SoloMiddle = new Vector3(b.center.x, b.max.y + Random.Range(3f, 6f), b.center.z) + Random.insideUnitSphere * 2f;
                crow.SoloUntil = t + Random.Range(3f, 7f);
                Lift(crow, 3f);
                crow.State = CrowState.Solo;
                SearchlightCues.Notice(crow.Body.position, CUE_TIME, crow.Body);
            }
            else if (roll < 0.72f && t >= flock.SettledUntil)
            {
                // It takes off for another house, and the flock goes after it (the user: a flock, not birds on their own).
                MoveFlock(flock, false, crow);
            }
            else if (TryGroundBy(flock.Home, out spot))
            {
                crow.Perch = spot;
                crow.State = CrowState.Landing;
                crow.Away = true;
                crow.NextAct = t + Random.Range(8f, 20f);
            }
        }

        // A spot on the ground a couple of metres out from the house's walls.
        private static bool TryGroundBy(VoxelBody house, out Vector3 spot)
        {
            spot = default;
            if (house == null)
                return false;
            Bounds b = house.WorldBounds;
            for (int tries = 0; tries < 6; tries++)
            {
                Vector2 dir = Random.insideUnitCircle.normalized;
                Vector3 edge = b.ClosestPoint(b.center + new Vector3(dir.x, 0f, dir.y) * 100f);
                Vector3 from = edge + new Vector3(dir.x, 0f, dir.y) * Random.Range(1.5f, 4f);
                from.y = b.max.y + 2f;
                if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, b.size.y + 20f, ~0, QueryTriggerInteraction.Ignore))
                    continue;
                VoxelBody ground = hit.collider.GetComponentInParent<VoxelBody>();
                if (ground == null || !ground.IsTerrain)
                    continue;
                spot = hit.point;
                return true;
            }
            return false;
        }

        // ---- The searchlights (the user): crows going up are a cue like a red window - every light swings to them ----
        private const float CUE_TIME = 3f;

        private static void Heard(Flock flock, Crow leader = null)
        {
            if (flock.Crows.Count == 0)
                return;
            Crow crow = leader ?? flock.Crows[Random.Range(0, flock.Crows.Count)];
            SearchlightCues.Notice(crow.Body.position, CUE_TIME, crow.Body);
        }

        // ---- Voices ----

        private void LoadSounds()
        {
            foreach (AudioClip clip in Resources.LoadAll<AudioClip>(SOUNDS))
            {
                if (clip.name.StartsWith("caw"))
                    _caws.Add(clip);
                else if (clip.name.StartsWith("flock"))
                    _flockClip = clip;
            }
            foreach (UnityEngine.Audio.AudioMixerGroup g in Resources.FindObjectsOfTypeAll<UnityEngine.Audio.AudioMixerGroup>())
                if (g != null && g.name == "Ambient")
                {
                    _ambient = g;
                    break;
                }
            if (_caws.Count == 0 && _flockClip == null)
                Debug.LogWarning("SandboxCrows: no clips in Resources/" + SOUNDS);
        }

        private AudioSource MakeVoice(int index)
        {
            AudioSource source = new GameObject("CrowVoice" + index).AddComponent<AudioSource>();
            source.transform.SetParent(transform, false);
            source.playOnAwake = false;
            source.spatialBlend = 0.5f;          // from the flock, but heard across the map
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 12f;
            source.maxDistance = 60f;
            source.dopplerLevel = 0f;
            source.outputAudioMixerGroup = _ambient;
            return source;
        }

        // One of them caws, from where it is.
        private void Caw(Flock flock, float t)
        {
            flock.CawAt = t + Random.Range(CAW_MIN, CAW_MAX);
            if (_caws.Count == 0 || flock.Voice == null || flock.Crows.Count == 0)
                return;
            flock.Voice.transform.position = flock.Crows[Random.Range(0, flock.Crows.Count)].Body.position;
            flock.Voice.pitch = Random.Range(0.9f, 1.1f);
            flock.Voice.PlayOneShot(_caws[Random.Range(0, _caws.Count)], CAW_VOLUME);
        }

        // The whole flock going up: wings and a racket, louder when scared.
        private void FlockSound(Flock flock, bool scared)
        {
            if (_flockClip == null || flock.Voice == null || Time.time < _voiceQuietUntil || SandboxAlarm.Attacked)
                return;
            flock.Voice.transform.position = flock.State == FlockState.Moving ? flock.MoveFrom : flock.Middle;
            flock.Voice.pitch = Random.Range(0.95f, 1.08f);
            flock.Voice.clip = _flockClip;
            flock.Voice.volume = Mathf.Min(1f, scared ? SCARED_VOLUME : FLOCK_VOLUME);
            flock.Voice.Play();
            flock.VoiceStop = Time.time + SCARED_TIME;
            _voiceQuietUntil = Time.time + VOICE_GAP;
        }

        // One of the flock in the air close to the player's tank.
        private bool NearPlayer(Flock flock)
        {
            Transform tank = SandboxAtmosphere.PlayerBody();
            if (tank == null)
                return false;
            foreach (Crow crow in flock.Crows)
                if (crow.State == CrowState.Flying && (crow.Body.position - tank.position).sqrMagnitude < CAW_NEAR * CAW_NEAR)
                    return true;
            return false;
        }

        // Off to another house, all together; scared ones burst up first.
        private void MoveFlock(Flock flock, bool scared, Crow leader = null)
        {
            VoxelBody next = OtherHouse(flock.Home);
            if (next == null)
                return;
            flock.MoveFrom = flock.State == FlockState.Sitting
                ? new Vector3(flock.Home.WorldBounds.center.x, flock.Home.WorldBounds.max.y + WHEEL_HEIGHT, flock.Home.WorldBounds.center.z)
                : flock.Middle;
            flock.Middle = flock.MoveFrom;
            flock.Home = next;
            flock.State = FlockState.Moving;
            flock.MoveStart = Time.time;
            Bounds b = next.WorldBounds;
            flock.MoveTime = Mathf.Max(2f, Vector3.Distance(flock.MoveFrom, new Vector3(b.center.x, b.max.y + WHEEL_HEIGHT, b.center.z)) / MOVE_SPEED);
            flock.SettledUntil = Time.time + 40f;
            Heard(flock, leader);
            if (scared)
            {
                FlockSound(flock, true);
            }
            // Scared, they go almost at once; led, the leader first and the rest after it one by one.
            foreach (Crow crow in flock.Crows)
            {
                if (crow.State == CrowState.Flying)
                    continue;
                if (crow == leader)
                    Lift(crow, 5f);
                else
                    crow.LiftAt = Time.time + (scared ? Random.Range(0f, 0.25f) : Random.Range(0.3f, 1.5f));
            }
        }

        // Down onto the house, each to a spot of its own on the roof.
        private void Land(Flock flock, float t)
        {
            flock.State = FlockState.Landing;
            foreach (Crow crow in flock.Crows)
            {
                crow.Away = false;
                if (TryPerchOn(flock.Home, out Vector3 perch))
                {
                    crow.Perch = perch;
                    crow.State = CrowState.Landing;
                }
            }
            flock.Until = t + 15f;
        }

        private static void Lift(Crow crow, float speed)
        {
            crow.Away = false;
            crow.State = CrowState.Flying;
            crow.Velocity = Vector3.up * speed + Random.insideUnitSphere * 1.5f;
        }

        // A tank going by the house, a boss walking past it.
        private bool Disturbed(VoxelBody house)
        {
            Bounds b = house.WorldBounds;
            foreach (Transform tank in _tanks)
            {
                if (tank == null)
                    continue;
                Vector3 d = b.ClosestPoint(tank.position) - tank.position;
                d.y = 0f;
                if (d.sqrMagnitude < TANK_NEAR * TANK_NEAR)
                    return true;
            }
            // By index: foreach over an IReadOnlyList boxes its enumerator
            IReadOnlyList<Transform> bosses = SearchlightTargets.Bosses;
            for (int i = 0; i < bosses.Count; i++)
            {
                Transform boss = bosses[i];
                if (boss == null || !boss.gameObject.activeInHierarchy)
                    continue;
                Vector3 d = b.ClosestPoint(boss.position) - boss.position;
                d.y = 0f;
                if (d.sqrMagnitude < BOSS_NEAR * BOSS_NEAR)
                    return true;
            }
            return false;
        }

        // A hit on a house (a shell, a blast, anything biting it): the flock on it goes.
        private void OnCarved(Vector3 point, float radius, int voxels)
        {
            if (!_built || voxels <= 0)
                return;
            foreach (Flock flock in _flocks)
            {
                if (flock.Home == null || flock.State == FlockState.Moving)
                    continue;
                Bounds b = flock.Home.WorldBounds;
                b.Expand(HIT_NEAR * 2f + radius * 2f);
                if (b.Contains(point))
                    MoveFlock(flock, true);
            }
        }

        // ---- A crow ----

        private Crow MakeCrow()
        {
            Transform body = new GameObject("Crow").transform;
            body.SetParent(transform, false);
            body.localScale = Vector3.one * SCALE;
            Cube(body, new Vector3(0f, 0.09f, 0f), new Vector3(0.17f, 0.15f, 0.36f), _black);         // body
            Cube(body, new Vector3(0f, 0.11f, -0.25f), new Vector3(0.12f, 0.04f, 0.2f), _black);      // tail
            Transform head = new GameObject("Head").transform;
            head.SetParent(body, false);
            head.localPosition = new Vector3(0f, 0.19f, 0.19f);
            Cube(head, Vector3.zero, new Vector3(0.12f, 0.12f, 0.13f), _black);
            Cube(head, new Vector3(0f, -0.01f, 0.11f), new Vector3(0.04f, 0.04f, 0.1f), _beak);
            return new Crow { Body = body, Head = head, WingL = Wing(body, -1f), WingR = Wing(body, 1f) };
        }

        private Transform Wing(Transform body, float side)
        {
            Transform pivot = new GameObject(side < 0f ? "WingL" : "WingR").transform;
            pivot.SetParent(body, false);
            pivot.localPosition = new Vector3(0.08f * side, 0.13f, 0.02f);
            Cube(pivot, new Vector3(0.22f * side, 0f, 0f), new Vector3(0.44f, 0.025f, 0.2f), _black);
            return pivot;
        }

        private static void Cube(Transform parent, Vector3 local, Vector3 size, Material material)
        {
            Transform cube = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            Destroy(cube.GetComponent<Collider>());
            cube.SetParent(parent, false);
            cube.localPosition = local;
            cube.localScale = size;
            Renderer r = cube.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static void Perched(Crow crow, float t)
        {
            // Head turns, each its own way; a small shuffle now and then.
            float look = (Mathf.PerlinNoise(crow.Look, t * 0.7f) - 0.5f) * 140f;
            crow.Head.localRotation = Quaternion.Euler(0f, Mathf.Round(look / 25f) * 25f, 0f);
            if (Random.value < 0.002f)
                crow.Body.rotation *= Quaternion.Euler(0f, Random.Range(-60f, 60f), 0f);
        }

        private static void Fly(Crow crow, Vector3 target, float speed, float dt, bool landing)
        {
            Vector3 to = target - crow.Body.position;
            Vector3 want = to.sqrMagnitude > 1e-4f ? to.normalized * Mathf.Min(speed, to.magnitude * 3f) : Vector3.zero;
            crow.Velocity = Vector3.Lerp(crow.Velocity, want, 1f - Mathf.Exp(-TURN * dt));
            crow.Body.position += crow.Velocity * dt;

            Vector3 heading = crow.Velocity;
            if (heading.sqrMagnitude > 0.04f)
            {
                // Banks into its turns a little.
                Vector3 flat = new(heading.x, heading.y * 0.4f, heading.z);
                Quaternion face = Quaternion.LookRotation(flat.normalized);
                float bank = Vector3.SignedAngle(crow.Body.forward, flat, Vector3.up) * -1.5f;
                crow.Body.rotation = Quaternion.Slerp(crow.Body.rotation,
                    face * Quaternion.Euler(0f, 0f, Mathf.Clamp(bank, -35f, 35f)), 1f - Mathf.Exp(-6f * dt));
            }

            // Flaps climbing, landing and fast; glides going down.
            bool flapping = landing || crow.Velocity.y > -0.5f || crow.Velocity.magnitude > SPEED * 1.1f;
            crow.Flap += dt * (flapping ? 14f : 2f);
            float angle = flapping ? Mathf.Sin(crow.Flap) * 45f : 8f;
            crow.WingL.localRotation = Quaternion.Euler(0f, 0f, angle);
            crow.WingR.localRotation = Quaternion.Euler(0f, 0f, -angle);
        }

        private static void FoldWings(Crow crow)
        {
            crow.WingL.localRotation = Quaternion.Euler(0f, 30f, -70f);
            crow.WingR.localRotation = Quaternion.Euler(0f, -30f, 70f);
        }

        // ---- Houses ----

        private VoxelBody OtherHouse(VoxelBody not)
        {
            if (_houses.Count == 0)
                return null;
            for (int tries = 0; tries < 6; tries++)
            {
                VoxelBody house = _houses[Random.Range(0, _houses.Count)];
                if (house != null && (house != not || _houses.Count == 1))
                    return house;
            }
            return null;
        }

        // A spot on the house's roof: straight down onto it inside its footprint.
        private static bool TryPerchOn(VoxelBody house, out Vector3 perch)
        {
            perch = default;
            if (house == null)
                return false;
            Bounds b = house.WorldBounds;
            for (int tries = 0; tries < 8; tries++)
            {
                Vector3 from = new(Random.Range(b.min.x + 0.6f, b.max.x - 0.6f), b.max.y + 3f, Random.Range(b.min.z + 0.6f, b.max.z - 0.6f));
                if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, b.size.y + 4f, ~0, QueryTriggerInteraction.Ignore))
                    continue;
                if (hit.collider.GetComponentInParent<VoxelBody>() != house || hit.point.y < b.min.y + 2f)
                    continue;
                perch = hit.point;
                return true;
            }
            return false;
        }

        private void RefreshHouses()
        {
            _housesAt = Time.time + 3f;
            _houses.Clear();
            var bodies = VoxelWorld.Bodies;
            for (int i = 0; i < bodies.Count; i++)
            {
                VoxelBody b = bodies[i];
                if (b != null && b.IsCreated && !b.IsTerrain && b.IsStatic && b.SolidCount >= 2000)
                    _houses.Add(b);
            }
        }
    }
}
