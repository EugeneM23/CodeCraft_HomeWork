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
    /// high wall, «World War Z»): the real VAT horde alone — its grid read from the scene's colliders, a flow field to
    /// <see cref="target"/> behind the wall, the simulation with its pile-up on (HordeSimulation.EnablePile, the rules of
    /// <see cref="HordePileRules"/>) — and a wave of <see cref="count"/> zombies poured in from the spawn rect.
    /// <para>Keys: R — a new wave; 1 / 2 / 3 — side, behind the horde, from over the wall; H — the counters.</para>
    /// No managed allocations per frame (the counters' text, when shown, is rebuilt twice a second).
    /// </summary>
    public sealed class ZombiePileWall : MonoBehaviour
    {
        [Header("Horde")]
        [SerializeField] private HordeArtConfig art;
        [Tooltip("Zombies in a wave.")]
        [SerializeField] private int count = 1200;
        [Tooltip("They pour in at this many a second.")]
        [SerializeField] private float spawnRate = 350f;
        [Tooltip("Centre and size (XZ) of the rect they come out of.")]
        [SerializeField] private Vector3 spawnCenter = new(0f, 0f, -30f);
        [SerializeField] private Vector2 spawnSize = new(18f, 22f);
        [Tooltip("Where they run: behind the wall.")]
        [SerializeField] private Transform target;
        [Tooltip("The crowd runs a little faster than the clip's own pace (the surge), ×.")]
        [SerializeField] private float speedScale = 1.15f;

        [Header("Map")]
        [SerializeField] private Vector2 mapMin = new(-30f, -42f);
        [SerializeField] private Vector2 mapMax = new(30f, 42f);

        [Header("View")]
        [SerializeField] private Camera viewCamera;
        [SerializeField] private Transform[] cameraViews;
        [SerializeField] private bool showCounters;

        private HordeNavGrid _grid;
        private HordeFlowField _flow;
        private HordeSimulation _sim;
        private HordeRenderer _renderer;
        private CrowdRuleTable _pileRules;
        private readonly Plane[] _planes = new Plane[6];
        private Bounds _bounds;
        private Unity.Mathematics.Random _random = new(7);
        private int _spawned;
        private float _spawnDebt;
        private float _counterClock;
        private string _counterText = "";
        private float _fps;

        /// <summary>The simulation (null before Start): for tools and checks.</summary>
        public HordeSimulation Simulation => _sim;

        public int Count
        {
            get => count;
            set => count = math.max(0, value);
        }

        /// <summary>Frustum culling of the crowd (off: every monster is drawn, for captures from several views).</summary>
        public bool Cull { get; set; } = true;

        /// <summary>The crowd is drawn each <see cref="Tick"/> (off: a tool stepping it many times in one editor frame).</summary>
        public bool Drawing { get; set; } = true;

        private void Start() => Begin();

        /// <summary>Builds the grid, the field and the horde and starts a wave (Start does it; tools driving it in edit mode call it).</summary>
        public void Begin()
        {
            if (_sim != null)
                return;
            if (art == null || art.mesh == null || art.material == null)
            {
                Debug.LogError("ZombiePileWall: no horde art.", this);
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
            _flow = new HordeFlowField(_grid);
            _flow.Schedule(TargetPoint, 2f);
            _flow.Complete();

            HordeKind kind = HordeKind.Crawler;
            float reach = art.reachScale > 0f ? art.reachScale : 1f;
            kind.Radius *= reach;
            if (art.runClipSpeed > 0f)
                kind.Speed = art.runClipSpeed * kind.RenderScale * speedScale;

            HordeSettings s = HordeSettings.Default;
            s.Speed = kind.Speed;
            s.Radius = kind.Radius;
            s.Health = kind.Health;
            s.HullSlots = false;
            s.SeparationRadius = math.min(0.9f * reach, HordeSimulation.HASH_CELL);
            s.BodyScale = art.bodyScale > 0f ? art.bodyScale : 1f;
            s.RunClipSpeed = art.runClipSpeed > 0f ? art.runClipSpeed : s.RunClipSpeed;
            s.CrawlClipSpeed = art.crawlClipSpeed > 0f ? art.crawlClipSpeed : s.RunClipSpeed;
            s.CrawlShare = 0f;
            s.AttackReach *= reach;
            s.CrushSpeed = 1e6f;
            s.MaxNeighbours = 12;

            _sim = new HordeSimulation(math.max(count, 16) + 64, _grid, _flow, s);
            _sim.SetKind(0, kind);
            _sim.SetClips(art.run, art.attack, art.idle);
            if (art.crawl.count > 0)
                _sim.SetCrawlClip(art.crawl);
            if (art.fall.count > 0)
                _sim.SetFallClip(art.fall);
            _pileRules = HordePileRules.Compile();
            _sim.EnablePile(HordePileSettings.Default, _pileRules);

            _renderer = new HordeRenderer(art.mesh, art.material, _sim.Capacity) { CastShadows = false, ReceiveShadows = true };
            _renderer.SetLook(kind.RenderScale, art.TintOf(0), art.EmissionOf(0));
            var min = new Vector3(mapMin.x, -5f, mapMin.y);
            var max = new Vector3(mapMax.x, 30f, mapMax.y);
            _bounds = new Bounds((min + max) * 0.5f, max - min);
        }

        /// <summary>Waits for the running step (tools measuring it).</summary>
        public void CompleteStep() => _sim?.Complete();

        /// <summary>Clears the field and the heap and pours a new wave in.</summary>
        public void Restart()
        {
            if (_sim == null)
                return;
            _sim.Complete();
            _sim.Clear();
            _spawned = 0;
            _spawnDebt = 0f;
        }

        private float3 TargetPoint => target != null ? (float3)target.position : new float3(0f, 0f, 30f);

        private void Update()
        {
            if (_sim == null)
                return;
            ReadKeys();
            Tick(Time.deltaTime);
            float dt = Time.unscaledDeltaTime;
            if (dt > 0f)
                _fps = math.lerp(_fps, 1f / dt, 0.05f);
        }

        /// <summary>One frame: takes the last step, draws it, pours in, and starts the next.</summary>
        public void Tick(float deltaTime)
        {
            _sim.Complete();
            _sim.ClearDeaths();

            if (Drawing)
            {
                NativeArray<HordeInstance> visible = _sim.Visible;
                _sim.GetVisibleRange(0, out int start, out int drawn);
                _renderer.Upload(visible, start, 0, drawn);
                _renderer.Draw(drawn, _bounds);
            }

            Pour(deltaTime);

            Camera cam = viewCamera != null ? viewCamera : Camera.main;
            if (cam != null && Cull)
            {
                GeometryUtility.CalculateFrustumPlanes(cam, _planes);
                _sim.SetCullingPlanes(_planes);
            }
            else
                _sim.SetCullingPlanes(null);

            float3 t = TargetPoint;
            var tank = new HordeTank
            {
                Present = true,
                Center = t + new float3(0f, 1f, 0f),
                Rotation = quaternion.identity,
                HalfExtents = new float3(1.5f, 1f, 1.5f)
            };
            _sim.Schedule(deltaTime, tank);
            UpdateCounters(deltaTime);
        }

        private void Pour(float deltaTime)
        {
            if (_spawned >= count)
                return;
            _spawnDebt += spawnRate * deltaTime;
            float3 t = TargetPoint;
            while (_spawnDebt >= 1f && _spawned < count)
            {
                _spawnDebt -= 1f;
                float2 off = (_random.NextFloat2() - 0.5f) * (float2)spawnSize;
                var at = new float3(spawnCenter.x + off.x, 0f, spawnCenter.z + off.y);
                float h = _grid.HeightAt(at);
                if (!float.IsNaN(h))
                    at.y = h;
                float2 to = t.xz - at.xz;
                if (_sim.Spawn(at, math.atan2(to.x, to.y)) < 0)
                    break;
                _spawned++;
            }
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
        }

        /// <summary>Puts the camera at view <paramref name="index"/> of <see cref="cameraViews"/>.</summary>
        public void View(int index)
        {
            Camera cam = viewCamera != null ? viewCamera : Camera.main;
            if (cam == null || cameraViews == null || index < 0 || index >= cameraViews.Length || cameraViews[index] == null)
                return;
            cam.transform.SetPositionAndRotation(cameraViews[index].position, cameraViews[index].rotation);
        }

        /// <summary>Monsters by pile phase after the last step: on the ground, on the heap, in it, up the wall, over it (crest + falling), past the wall.</summary>
        public void CountPhases(out int ground, out int climb, out int pinned, out int scale, out int over, out int past)
        {
            ground = climb = pinned = scale = over = past = 0;
            float wallZ = transform.position.z;
            for (int i = 0; i < _sim.HighWater; i++)
            {
                if (!_sim.IsSlotLive(i))
                    continue;
                HordeState state = _sim.GetState(i);
                if (_sim.GetPosition(i).z > wallZ + 1f && state != HordeState.Dropping)
                {
                    past++;
                    continue;
                }

                if (state == HordeState.Dropping)
                {
                    over++;
                    continue;
                }

                switch (_sim.GetPilePhase(i))
                {
                    case HordePilePhases.CLIMB: climb++; break;
                    case HordePilePhases.PIN: pinned++; break;
                    case HordePilePhases.SCALE: scale++; break;
                    case HordePilePhases.CREST: over++; break;
                    default: ground++; break;
                }
            }
        }

        private void UpdateCounters(float deltaTime)
        {
            if (!showCounters)
                return;
            _counterClock -= deltaTime;
            if (_counterClock > 0f)
                return;
            _counterClock = 0.5f;
            CountPhases(out int ground, out int climb, out int pinned, out int scale, out int over, out int past);
            _counterText = $"{_fps:0} fps   zombies {_sim.AliveCount}/{count}\n" +
                           $"ground {ground}   on heap {climb}   in heap {pinned}   up wall {scale}   over {over}   past {past}\n" +
                           "R new wave   1/2/3 views   H hide";
        }

        private void OnGUI()
        {
            if (!showCounters)
                return;
            GUI.Label(new Rect(12f, 12f, 900f, 60f), _counterText);
        }

        private void OnDestroy() => End();

        /// <summary>Frees the horde (OnDestroy; tools driving it in edit mode call it).</summary>
        public void End()
        {
            _sim?.Dispose();
            _flow?.Dispose();
            _grid?.Dispose();
            _renderer?.Dispose();
            _pileRules?.Dispose();
            _sim = null;
            _flow = null;
            _grid = null;
            _renderer = null;
            _pileRules = null;
        }
    }
}
