using Game.Voxels;
using Ticking;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Crows over the sandbox (the user): two or three flocks of black cube birds, each with a house of its own. A flock
    /// sits on its roof for long stretches; now and then it rises together, wheels over the house and settles back.
    /// A tank driving past the house, a hit on it, or a boss walking by puts the whole flock up: it flies off together,
    /// wheeling as it goes, to another roof. The rules are in CrowsUseCase (flocks, voices) and CrowFlightUseCase (a
    /// crow's flight); this builds the birds and ticks them.
    /// </summary>
    public sealed class SandboxCrows : MonoBehaviour, IUpdateListener
    {
        private const float SCALE = 1.4f;             // a little big, to read from the tank's camera
        private const string SOUNDS = "Sounds/Crows"; // the user's clips: caw_* now and then, flock when they all go up

        private readonly CrowsContext _context = new();
        private UnityEngine.Audio.AudioMixerGroup _ambient;
        private bool _built;
        private bool _looped;
        private float _buildAt;
        private GameContext _game;   // the level whose alarm keeps the crows quiet
        private Material _black;
        private Material _beak;
        private System.Action<Vector3, float, int> _onCarved;

        private Vector2 _mapMin = new(-36f, -36f);
        private Vector2 _mapMax = new(36f, 36f);

        public void Init(Vector2 mapMin, Vector2 mapMax, GameContext game)
        {
            _game = game;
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
                CrowsUseCase.RefreshHouses(_context, t);
                if (_context.Houses.Count == 0)
                {
                    _buildAt = t + 1f;
                    return;
                }
                Build(t);
                _built = true;
            }
            // What the crows watch, read here and handed in: the scene's tanks and the sandbox's alarm.
            _context.LiveTanks = TankRegistryUseCase.Tanks(_game);
            _context.Alarm = SandboxAlarm.Attacked(_game);
            CrowsUseCase.StepCrows(_context, t, deltaTime);
        }

        // A hit on a house (a shell, a blast, anything biting it): the flock on it goes.
        private void OnCarved(Vector3 point, float radius, int voxels)
        {
            if (_built)
                CrowsUseCase.ScareFlocksHitNear(_context, point, radius, voxels, Time.time);
        }

        // ---- The flocks ----

        private void Build(float t)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            _black = new Material(lit) { color = new Color(0.03f, 0.03f, 0.035f) };
            _black.SetFloat("_Smoothness", 0.35f);
            _beak = new Material(lit) { color = new Color(0.12f, 0.11f, 0.1f) };
            LoadSounds();

            int flocks = CrowsUseCase.PickFlockCount();
            for (int f = 0; f < flocks; f++)
            {
                if (!CrowsUseCase.TryStartFlock(_context.Houses, out CrowFlock flock, out int birds))
                    break;
                for (int i = 0; i < birds; i++)
                    CrowsUseCase.PlaceCrow(flock, MakeCrow(), i, birds, t);
                flock.Voice = MakeVoice(f);
                CrowsUseCase.SettleFlock(_context, flock, t);
            }
        }

        // ---- Voices ----

        private void LoadSounds()
        {
            foreach (AudioClip clip in Resources.LoadAll<AudioClip>(SOUNDS))
            {
                if (clip.name.StartsWith("caw"))
                    _context.Caws.Add(clip);
                else if (clip.name.StartsWith("flock"))
                    _context.FlockClip = clip;
            }
            foreach (UnityEngine.Audio.AudioMixerGroup g in Resources.FindObjectsOfTypeAll<UnityEngine.Audio.AudioMixerGroup>())
                if (g != null && g.name == "Ambient")
                {
                    _ambient = g;
                    break;
                }
            if (_context.Caws.Count == 0 && _context.FlockClip == null)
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
    }
}
