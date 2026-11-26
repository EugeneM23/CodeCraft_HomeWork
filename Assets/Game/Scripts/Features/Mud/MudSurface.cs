using System.Collections.Generic;
using UnityEngine;
using Ticking;
using UnityEngine.Rendering;

namespace Game
{
    /// <summary>
    /// A floor of mud that remembers what drove, walked and shot into it. Sits on the floor's
    /// collider, so whatever stands on the floor or hits it finds it there, and owns the track map
    /// the ground shader (Game/MudGround) reads: R is how deep the mud is pressed (1 = down to the
    /// collider), G the berm pushed up beside it, B the tread the last track pass left (0.5 ridge,
    /// 1 groove). The map covers the collider's top in world XZ.
    ///
    /// Three kinds of stamp, all only ever deepening, never filling anything back in:
    ///   <see cref="Dig"/> adds a strip's depth: each pass over the same ground goes deeper.
    ///   <see cref="Press"/> makes a strip at least so deep: standing on it is enough.
    ///   <see cref="Dent"/> adds an oval bowl with a rim: craters and footprints.
    /// Values may go past 1; the ground shader clamps. The frame's stamps go out in LateUpdate.
    ///
    /// Also throws clumps of mud (<see cref="Throw"/>) for whatever churns it up: tracks, hits.
    /// They land on the mud's surface, not on the collider beneath it.
    /// The geometry of the stamps and clumps is MudSurfaceUseCase's; this owns the map and meshes.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class MudSurface : MonoBehaviour, ILateUpdateListener
    {
        private const int PASS_DIG = 0;
        private const int PASS_PRESS = 1;
        private const int PASS_DENT = 2;
        private const int PASS_TREAD = 3;

        private static readonly int TracksId = Shader.PropertyToID("_MudTracks");
        private static readonly int RectId = Shader.PropertyToID("_MudTracksRect");
        private static readonly int TexelId = Shader.PropertyToID("_MudTexel");
        private static readonly int ThicknessId = Shader.PropertyToID("_MudThickness");
        private static readonly int MudDryId = Shader.PropertyToID("_MudDry");
        private static readonly int MudWetId = Shader.PropertyToID("_MudWet");
        private static readonly int WetnessId = Shader.PropertyToID("_Wetness");

        [Tooltip("The mud's visible mesh (MudGround), drawn with Game/MudGround.")]
        [SerializeField] private Renderer _renderer;
        [Tooltip("Hidden/Game/MudStamp. Referenced so a build keeps it; found by name if left empty.")]
        [SerializeField] private Shader _stampShader;
        [Tooltip("World size (m) of one texel of the track map.")]
        [SerializeField, Min(0.005f)] private float _texelSize = 0.02f;

        [Header("Clumps")]
        [Tooltip("Clumps of mud thrown up by Throw. Emitted by hand, simulated in world space.")]
        [SerializeField] private ParticleSystem _clumps;
        [Tooltip("The clumps' collision plane, moved just under the mud's surface on start.")]
        [SerializeField] private Transform _clumpFloor;
        [Tooltip("Share of the mud's thickness a landed clump sinks below the surface: just bedded in, about as deep as its own splat. Deeper and the mud swallows it whole.")]
        [SerializeField, Range(0f, 1f)] private float _clumpSink = 0.12f;
        [Tooltip("Clump colours if the mud's material gives none; otherwise they are taken from its own wet and dry mud, so a clump is the ground's colour.")]
        [SerializeField] private Color _clumpDark = new(0.15f, 0.095f, 0.05f, 1f);
        [SerializeField] private Color _clumpLight = new(0.29f, 0.2f, 0.115f, 1f);

        private RenderTexture _map;
        private Material _stampMaterial;
        private CommandBuffer _commands;
        private MaterialPropertyBlock _block;
        private Vector2 _min;
        private Vector2 _size;

        private Batch _digs;
        private Batch _presses;
        private Batch _dents;

        // Where thrown clumps will come down, and when: each leaves a splat in the mud on landing.
        private readonly List<Landing> _landings = new();
        private float _floorHeight;

        // Top of the visible mud (m, world): clumps start above it, or they fly hidden inside it.
        private float _surfaceHeight;

        // The ground shader's relief, read off its material, for SinkAt.
        private MudRelief _relief;

        public RenderTexture Texture => _map;

        private struct Landing
        {
            public float Time;
            public Vector3 Point;
            public Vector3 Heading;
            public float Size;
        }

        private bool _looped;

        /// <summary>One frame's stamps of one kind, drawn as one mesh.</summary>
        private sealed class Batch
        {
            public readonly Mesh Mesh = new() { name = "MudStamps", indexFormat = IndexFormat.UInt32 };
            public readonly List<Vector3> Vertices = new();
            public readonly List<Vector2> Local = new();
            public readonly List<Vector4> Params = new();
            public readonly List<Vector4> Shape = new();
            public readonly List<int> Indices = new();

            public Batch() => Mesh.MarkDynamic();

            public bool Empty => Vertices.Count == 0;

            public MudStampBuffers Buffers => new(Vertices, Local, Params, Shape, Indices);

            public void Upload()
            {
                Mesh.Clear();
                Mesh.SetVertices(Vertices);
                Mesh.SetUVs(0, Local);
                Mesh.SetUVs(1, Params);
                if (Shape.Count == Vertices.Count)
                    Mesh.SetUVs(2, Shape);
                Mesh.SetTriangles(Indices, 0, false);
                Mesh.bounds = new Bounds(new Vector3(0.5f, 0.5f, 0f), Vector3.one * 2f);

                Vertices.Clear();
                Local.Clear();
                Params.Clear();
                Shape.Clear();
                Indices.Clear();
            }
        }

        private void Awake()
        {
            Bounds bounds = GetComponent<BoxCollider>().bounds;
            _min = new Vector2(bounds.min.x, bounds.min.z);
            _size = new Vector2(bounds.size.x, bounds.size.z);

            Shader stamp = _stampShader != null ? _stampShader : Shader.Find("Hidden/Game/MudStamp");
            _stampMaterial = new Material(stamp) { hideFlags = HideFlags.HideAndDontSave };
            _commands = new CommandBuffer { name = "Mud stamps" };
            _block = new MaterialPropertyBlock();
            _digs = new Batch();
            _presses = new Batch();
            _dents = new Batch();

            Material material = _renderer != null ? _renderer.sharedMaterial : null;
            if (_clumpFloor != null && material != null)
            {
                Vector3 floor = _clumpFloor.position;
                floor.y = MudSurfaceUseCase.ComputeClumpFloor(bounds.max.y, material.GetFloat(ThicknessId), _clumpSink);
                _clumpFloor.position = floor;
            }

            _floorHeight = _clumpFloor != null ? _clumpFloor.position.y : bounds.max.y;
            _surfaceHeight = bounds.max.y + (material != null ? material.GetFloat(ThicknessId) : 0f);
            TakeGroundColours(material);
            TakeRelief(material);
            CreateMap();
        }

        private void TakeRelief(Material material)
        {
            if (material == null)
                return;

            _relief = new MudRelief
            {
                Thickness = material.GetFloat(ThicknessId),
                Depth = material.GetFloat("_ReliefDepth"),
                Scale = material.GetFloat("_ReliefScale"),
                Contrast = material.GetFloat("_ReliefContrast"),
                PuddleLevel = material.GetFloat("_PuddleLevel"),
                Seed = material.GetFloat("_Seed")
            };
        }

        /// <summary>
        /// How far (m) below the collider's top the mud's bottom lies at <paramref name="point"/>
        /// (world XZ): 0 on firm ground, up to a whole mud thickness under a puddle, where the mud
        /// is twice as deep. What a track stands on sinks this far. The same sum as MudPuddleSink in
        /// Shaders/Mud/MudCommon.hlsl, which draws it; keep the two alike.
        /// </summary>
        public float SinkAt(Vector3 point) => MudSurfaceUseCase.ComputeSink(point, _relief);

        /// <summary>
        /// Clumps are the ground's own mud: their colours come from the mud material's wet and dry
        /// colours at its wetness, a little either side, so a landed clump reads as part of the floor.
        /// </summary>
        private void TakeGroundColours(Material material)
        {
            if (material == null || !material.HasProperty(MudDryId) || !material.HasProperty(MudWetId))
                return;

            float wetness = material.HasProperty(WetnessId) ? material.GetFloat(WetnessId) : 0.5f;
            MudSurfaceUseCase.PickClumpColours(material.GetColor(MudDryId), material.GetColor(MudWetId), wetness,
                out _clumpDark, out _clumpLight);
        }

        private void CreateMap()
        {
            Vector2Int texels = MudSurfaceUseCase.ComputeMapSize(_size, _texelSize);

            if (_map != null)
                _map.Release();

            _map = new RenderTexture(texels.x, texels.y, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                name = "MudTracks",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false
            };
            _map.Create();

            _commands.Clear();
            _commands.SetRenderTarget(_map);
            _commands.ClearRenderTarget(false, true, Color.clear);
            Graphics.ExecuteCommandBuffer(_commands);

            if (_renderer != null)
            {
                _renderer.GetPropertyBlock(_block);
                _block.SetTexture(TracksId, _map);
                _block.SetVector(RectId, new Vector4(_min.x, _min.y, 1f / _size.x, 1f / _size.y));
                _block.SetVector(TexelId, new Vector4(_size.x / texels.x, _size.y / texels.y, 0f, 0f));
                _renderer.SetPropertyBlock(_block);
            }
        }

        /// <summary>
        /// Digs a strip <paramref name="width"/> wide from <paramref name="from"/> to
        /// <paramref name="to"/> (world XZ; height is ignored) <paramref name="amount"/> deeper,
        /// with berms either side.
        /// </summary>
        public void Dig(Vector3 from, Vector3 to, float width, float amount) =>
            MudSurfaceUseCase.AddStrip(_digs.Buffers, _min, _size, from, to, width, amount, MudSurfaceUseCase.BERM_SHARE);

        /// <summary>
        /// Makes a strip at least <paramref name="depth"/> deep. Ground already deeper is left as
        /// it is; berms are not touched.
        /// </summary>
        public void Press(Vector3 from, Vector3 to, float width, float depth) =>
            MudSurfaceUseCase.AddStrip(_presses.Buffers, _min, _size, from, to, width, depth, 0f);

        /// <summary>
        /// Presses an oval bowl <paramref name="amount"/> deeper at its middle: half
        /// <paramref name="halfLength"/> along <paramref name="forward"/>, <paramref name="halfWidth"/>
        /// across it. <paramref name="exponent"/> shapes the bowl (2 round like a crater, 4
        /// flat-bottomed like a footprint); <paramref name="rim"/> is the share of the radius the
        /// pushed-out rim reaches past the edge (0 for none). <paramref name="roughness"/> (0..1)
        /// breaks it up — a wandering edge, a lumpy bottom, a patchy rim — never twice the same.
        /// </summary>
        public void Dent(Vector3 centre, Vector3 forward, float halfLength, float halfWidth, float amount,
            float exponent, float rim, float roughness = 0f) =>
            MudSurfaceUseCase.AddDent(_dents.Buffers, _min, _size, centre, forward, halfLength, halfWidth, amount, exponent,
                rim, roughness);

        /// <summary>
        /// Throws <paramref name="count"/> clumps from <paramref name="position"/>, each at
        /// <paramref name="velocity"/> plus up to <paramref name="spread"/> m/s in a random direction.
        /// They land, lie where they fell for a while and slump away into the mud.
        /// </summary>
        public void Throw(Vector3 position, Vector3 velocity, float spread, int count, float size = 1f)
        {
            if (_clumps == null || count <= 0)
                return;

            // Points on the collider lie under the mud: a clump starts above its surface.
            position = MudSurfaceUseCase.LiftAboveSurface(position, _surfaceHeight);

            ParticleSystem.EmitParams emit = new();
            for (int i = 0; i < count; i++)
            {
                float s = MudSurfaceUseCase.RollClump(position, velocity, spread, size, _clumpDark, _clumpLight, ref emit);
                _clumps.Emit(emit, 1);
                QueueLanding(emit.position, emit.velocity, s);
            }
        }

        /// <summary>Queues the splat of a clump for the moment it comes down on the clumps' floor.</summary>
        private void QueueLanding(Vector3 from, Vector3 velocity, float size)
        {
            float gravity = -Physics.gravity.y * _clumps.main.gravityModifier.constant;
            if (!MudSurfaceUseCase.TryPredictLanding(from, velocity, gravity, _floorHeight, _min, _size, GameTicks.Time,
                    out float stampTime, out Vector3 point))
                return;

            _landings.Add(new Landing
            {
                Time = stampTime,
                Point = point,
                Heading = new Vector3(velocity.x, 0f, velocity.z),
                Size = size
            });
        }

        /// <summary>Presses the splats of every clump that has landed by now.</summary>
        private void StampLandings()
        {
            float now = GameTicks.Time;
            for (int i = _landings.Count - 1; i >= 0; i--)
            {
                Landing landing = _landings[i];
                if (landing.Time > now)
                    continue;

                _landings.RemoveAt(i);
                MudSurfaceUseCase.RollSplat(landing.Size, landing.Heading, out float halfLength, out float halfWidth,
                    out float amount, out float rim);
                Dent(landing.Point, landing.Heading, halfLength, halfWidth, amount, 2f, rim, 0.8f);
            }
        }

        // With the app the game loop ticks the surface (it stands on pause); without it (tests) it ticks itself
        private void OnEnable() => _looped = GameTicks.TryAdd(this);

        private void OnDisable()
        {
            if (_looped)
                GameTicks.Remove(this);
            _looped = false;
        }

        private void LateUpdate() // perf-ok: ticks itself without the game loop (tests); one flag check with it
        {
            if (!_looped)
                OnLateUpdate(Time.deltaTime);
        }

        public void OnLateUpdate(float deltaTime)
        {
            if (_landings.Count > 0)
                StampLandings();

            if (_digs.Empty && _presses.Empty && _dents.Empty)
                return;

            if (!_map.IsCreated())
                CreateMap();

            // Map UV straight onto the target. SetViewProjectionMatrices adapts the projection to
            // the platform and the render target itself; converting it here as well flips the map
            // upside down on D3D, and every rut lands mirrored across the floor.
            Matrix4x4 projection = Matrix4x4.Ortho(0f, 1f, 0f, 1f, -1f, 1f);

            _commands.Clear();
            _commands.SetRenderTarget(_map);
            _commands.SetViewProjectionMatrices(Matrix4x4.identity, projection);
            Draw(_digs, PASS_DIG);
            Draw(_dents, PASS_DENT);
            if (!_presses.Empty)
            {
                Draw(_presses, PASS_PRESS);
                // The same strips again: the tread of whatever the tracks stand on now.
                _commands.DrawMesh(_presses.Mesh, Matrix4x4.identity, _stampMaterial, 0, PASS_TREAD);
            }
            Graphics.ExecuteCommandBuffer(_commands);
        }

        private void Draw(Batch batch, int pass)
        {
            if (batch.Empty)
                return;

            batch.Upload();
            _commands.DrawMesh(batch.Mesh, Matrix4x4.identity, _stampMaterial, 0, pass);
        }

        private void OnDestroy()
        {
            if (_map != null)
                _map.Release();
            if (_stampMaterial != null)
                Destroy(_stampMaterial);
            if (_digs != null)
                Destroy(_digs.Mesh);
            if (_presses != null)
                Destroy(_presses.Mesh);
            if (_dents != null)
                Destroy(_dents.Mesh);
            _commands?.Release();
        }
    }
}
