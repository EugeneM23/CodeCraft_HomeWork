using System;
using AIKit.Crowd;
using Game.Horde;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The pile-up test scene (Assets/Game/Scenes/Test/ZombiePileWall.unity, the user: a horde that climbs itself over a
    /// high wall, «World War Z»; a second one that rings a cylinder and climbs onto it): the real VAT horde alone — its grid
    /// read from the scene's colliders — as <see cref="waves"/>, each its own simulation with its pile-up on
    /// (HordeSimulation.EnablePile, the rules of <see cref="HordePileRules"/>), its flow field to its target, and its count of
    /// zombies poured in from its spawn rect.
    /// <para>Keys: R — the waves again; 1..7 — the views; H — the counters.</para>
    /// No managed allocations per frame (the counters' text, when shown, is rebuilt twice a second).
    /// </summary>
    public sealed class ZombiePileWall : MonoBehaviour
    {
        /// <summary>One horde: where it comes from, how many, and where it runs.</summary>
        [Serializable]
        public sealed class Wave
        {
            public string name = "Wave";
            [Tooltip("Zombies in the wave.")]
            public int count = 1200;
            [Tooltip("They pour in at this many a second.")]
            public float spawnRate = 350f;
            [Tooltip("Centre and size (XZ) of the rect they come out of.")]
            public Vector3 spawnCenter = new(0f, 0f, -30f);
            public Vector2 spawnSize = new(18f, 22f);
            [Tooltip("Where they run: behind a wall, or up on top of a tower.")]
            public Transform target;
            [Tooltip("Their look (null: the scene's horde art, the zombie).")]
            public HordeArtConfig art;
            [Tooltip("Body: model scale, speed m/s, radius m, health (0: the zombie's).")]
            public float renderScale, speed, radius, health;
            [Tooltip("A body's share of the heap: a layer's thickness, m, and bodies in a layer over a square metre (0: the default, the zombie's).")]
            public float layerHeight, bodiesPerSquareMetre;
            [Tooltip("A swarm (the cockroaches): its bodies lie every which way in the heap, tilted, legs going; its climbers run nose up the slope.")]
            public bool swarm;
            [Tooltip("The share of them that snake along on the ground (the sandbox's cockroaches: 0.4).")]
            public float weave;
            [Tooltip("Up the wall and across its top, m/s (0: the heap's default; the sandbox's cockroaches climb at 4.5).")]
            public float scaleSpeed;
            [Tooltip("Neighbours closer than this push each other apart, m (0: from the body's radius; the sandbox: 0.9).")]
            public float separation;
            [Tooltip("The heap's shape: metres out per metre up (0: the default 0.9; higher - a softer, wider mound), the reach up the wall from its top, m (0: 3), and the heap's smoothing cell, m (0: 0.5).")]
            public float rampRun, scaleReach, heapCell;
            [Tooltip("A try at the bare wall (the top out of reach) lasts this long before it falls off, s (0: 0.35; the cockroaches 0.2).")]
            public float tryTime;
            [Tooltip("On open ground they heap up round their target and run over the heap (the cockroaches), not stand round it in ranks.")]
            public bool heapAtTarget;
            [Tooltip("The target's hull, half its size (x, height, z), m (0: a tank's, 1.5 × 1 × 1.5; the cockroaches' beacon is thin: their heap closes round it).")]
            public Vector3 targetSize;

            [NonSerialized] public HordeFlowField Flow;
            [NonSerialized] public HordeSimulation Sim;
            [Tooltip("Their look further off: the same clips baked from a lower Mesh LOD (null: the full mesh everywhere). 30 000 zombies drew 56 M triangles twice a frame.")]
            public HordeArtConfig farArt;
            [Tooltip("Further than this from the game camera and the Scene view's, m, they are drawn with the far look (and cast no shadows).")]
            public float farDistance = 35f;

            [NonSerialized] public HordeLodRenderer Lod;
            [NonSerialized] public int Spawned;
            [NonSerialized] public float SpawnDebt;
        }

        [Header("Horde")]
        [SerializeField] private HordeArtConfig art;
        [SerializeField] private Wave[] waves = { new() };
        [Tooltip("The crowd runs a little faster than the clip's own pace (the surge), ×.")]
        [SerializeField] private float speedScale = 1.15f;

        [Header("Map")]
        [SerializeField] private Vector2 mapMin = new(-30f, -42f);
        [SerializeField] private Vector2 mapMax = new(30f, 42f);

        [Header("View")]
        [SerializeField] private Camera viewCamera;
        [SerializeField] private Transform[] cameraViews;
        [SerializeField] private bool showCounters;

        [Header("Shadows")]
        [Tooltip("The monsters cast shadows (the user: there were none in the game camera). Only the near ones: see Shadow Reach.")]
        [SerializeField] private bool hordeShadows = true;
        [Tooltip("Within this of the game camera (or the Scene view's), m, a monster casts a shadow; further, none (the shadow pass draws every caster again per cascade). A wave with a far look casts within its Far Distance. The shadows themselves end at the URP asset's shadow distance (45 m).")]
        [SerializeField] private float shadowReach = 25f;

        private HordeNavGrid _grid;
        private CrowdRuleTable _pileRules;
        private readonly Plane[] _planes = new Plane[6];
        private Bounds _bounds;
        private Unity.Mathematics.Random _random = new(7);
        private const float COUNTERS_EVERY = 0.5f; // s: the counters are rebuilt twice a second
        private float _counterElapsed = COUNTERS_EVERY; // the first right away
        private string _counterText = "";
        private float _fps;
        private bool _built;

        public int WaveCount => waves != null ? waves.Length : 0;

        /// <summary>Frustum culling of the crowd (off: every monster is drawn, for captures from several views).</summary>
        public bool Cull { get; set; } = true;

        /// <summary>The crowd is drawn each <see cref="Tick"/> (off: a tool stepping it many times in one editor frame).</summary>
        public bool Drawing { get; set; } = true;

        private void Start() => Begin();

        /// <summary>Builds the grid, the fields and the hordes and starts the waves (Start does it; tools driving it in edit mode call it).</summary>
        public void Begin()
        {
            if (_built)
                return;
            if (art == null || art.mesh == null || art.material == null || waves == null || waves.Length == 0)
            {
                Debug.LogError("ZombiePileWall: no horde art or no waves.", this);
                enabled = false;
                return;
            }

            Build();
            Restart();
        }

        private void Build()
        {
            HordeNavGridSettings gs = HordeNavGridSettings.Cover(mapMin, mapMax, 0.5f, 40f, 80f);
            _grid = new HordeNavGrid(gs);
            _grid.BuildAll();
            _pileRules = HordePileRules.Compile();

            for (int w = 0; w < waves.Length; w++)
            {
                Wave wave = waves[w];
                HordeArtConfig look = PileWaveUseCase.LookOf(wave, art);
                PileWaveUseCase.Build(wave, w, look, speedScale, _grid, _pileRules);
                // Near and far: the near ones cast shadows. Without a far look the far ones are the same mesh, only shadowless.
                HordeArtConfig far = PileWaveUseCase.FarLookOf(wave, look);
                wave.Lod = new HordeLodRenderer(look.mesh, look.material, far.mesh, far.material, wave.Sim.Capacity)
                {
                    CastShadows = hordeShadows,
                    ReceiveShadows = true,
                    FarDistance = PileWaveUseCase.NearDistance(wave, shadowReach)
                };
                wave.Lod.SetLook(PileWaveUseCase.KindOf(wave, look, speedScale).RenderScale, look.TintOf(0), look.EmissionOf(0));
            }

            _bounds = PileWaveUseCase.BoundsOf(mapMin, mapMax);
            _built = true;
        }

        /// <summary>Waits for the running steps (tools measuring them).</summary>
        public void CompleteStep()
        {
            if (!_built)
                return;
            for (int w = 0; w < waves.Length; w++)
                waves[w].Sim.Complete();
        }

        /// <summary>Clears the fields and the heaps and pours the waves in again.</summary>
        public void Restart()
        {
            if (!_built)
                return;
            for (int w = 0; w < waves.Length; w++)
                PileWaveUseCase.Restart(waves[w]);
        }

        private void Update()
        {
            if (!_built)
                return;
            ReadKeys();
            Tick(Time.deltaTime);
            _fps = PileWaveUseCase.SmoothFps(_fps, Time.unscaledDeltaTime);
        }

        /// <summary>One frame: takes the last steps, draws them, pours in, and starts the next.</summary>
        public void Tick(float deltaTime)
        {
            Camera cam = viewCamera != null ? viewCamera : Camera.main;
            bool cull = cam != null && Cull;
#if UNITY_EDITOR
            // In the editor the Scene view looks from elsewhere: culled to the game camera's frustum, the crowd vanished there
            // (the user watched the cockroaches go over in the Scene view and they disappeared at the top).
            cull = false;
#endif
            if (cull)
                GeometryUtility.CalculateFrustumPlanes(cam, _planes);
            // The eyes the near look is for: the game camera, and in the editor the Scene view's (the user watches there too).
            float3 eye = cam != null ? (float3)cam.transform.position : float3.zero;
            float3 otherEye = eye;
#if UNITY_EDITOR
            UnityEditor.SceneView sceneView = UnityEditor.SceneView.lastActiveSceneView;
            if (sceneView != null && sceneView.camera != null)
                otherEye = sceneView.camera.transform.position;
#endif

            for (int w = 0; w < waves.Length; w++)
            {
                Wave wave = waves[w];
                wave.Sim.Complete();
                wave.Sim.ClearDeaths();
                if (Drawing)
                    Draw(wave, eye, otherEye);
                PileWaveUseCase.Step(wave, _grid, ref _random, deltaTime, cull ? _planes : null);
            }

            UpdateCounters(deltaTime);
        }

        /// <summary>Draws the wave's last step: near (shadows) and far as seen from the two eyes.</summary>
        private void Draw(Wave wave, float3 eye, float3 otherEye)
        {
            NativeArray<HordeInstance> visible = wave.Sim.Visible;
            wave.Sim.GetVisibleRange(0, out int start, out int drawn);
            wave.Lod.FarDistance = PileWaveUseCase.NearDistance(wave, shadowReach);
            wave.Lod.CastShadows = hordeShadows;
            wave.Lod.Draw(visible, start, drawn, _bounds, eye, otherEye);
        }

        private void ReadKeys()
        {
            Keyboard k = Keyboard.current;
            if (k == null)
                return;
            if (k.rKey.wasPressedThisFrame)
                Restart();
            if (k.hKey.wasPressedThisFrame)
                showCounters = !showCounters;
            if (k.digit1Key.wasPressedThisFrame) View(0);
            if (k.digit2Key.wasPressedThisFrame) View(1);
            if (k.digit3Key.wasPressedThisFrame) View(2);
            if (k.digit4Key.wasPressedThisFrame) View(3);
            if (k.digit5Key.wasPressedThisFrame) View(4);
            if (k.digit6Key.wasPressedThisFrame) View(5);
            if (k.digit7Key.wasPressedThisFrame) View(6);
        }

        /// <summary>Puts the camera at view <paramref name="index"/> of <see cref="cameraViews"/>.</summary>
        public void View(int index)
        {
            Camera cam = viewCamera != null ? viewCamera : Camera.main;
            if (cam == null || cameraViews == null || index < 0 || index >= cameraViews.Length || cameraViews[index] == null)
                return;
            cam.transform.SetPositionAndRotation(cameraViews[index].position, cameraViews[index].rotation);
        }

        public int ViewCount => cameraViews != null ? cameraViews.Length : 0;

        /// <summary>
        /// Monsters of wave <paramref name="w"/> by pile phase after the last step (<see cref="PileWaveUseCase.CountPhases"/>; the
        /// wall stands where this object does).
        /// </summary>
        public void CountPhases(int w, out int ground, out int climb, out int pinned, out int scale, out int over, out int done) =>
            PileWaveUseCase.CountPhases(waves[w].Sim, PileWaveUseCase.TargetOf(waves[w]), transform.position.z, out ground, out climb,
                out pinned, out scale, out over, out done);

        private void UpdateCounters(float deltaTime)
        {
            if (!showCounters)
                return;
            if (!TimerUseCase.Repeat(ref _counterElapsed, deltaTime, COUNTERS_EVERY))
                return;
            _counterText = PileWaveUseCase.DescribeCounters(waves, _fps, transform.position.z);
        }

        private void OnGUI()
        {
            if (!showCounters)
                return;
            GUI.Label(new Rect(12f, 12f, 1000f, 90f), _counterText);
        }

        private void OnDestroy() => End();

        /// <summary>Frees the hordes (OnDestroy; tools driving it in edit mode call it).</summary>
        public void End()
        {
            if (waves != null)
            {
                foreach (Wave wave in waves)
                {
                    wave.Sim?.Dispose();
                    wave.Flow?.Dispose();
                    wave.Lod?.Dispose();
                    wave.Sim = null;
                    wave.Flow = null;
                    wave.Lod = null;
                }
            }

            _grid?.Dispose();
            _pileRules?.Dispose();
            _grid = null;
            _pileRules = null;
            _built = false;
        }
    }
}
