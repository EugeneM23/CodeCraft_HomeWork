using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Black diesel smoke out of the exhaust pipes at the back of the hull.
    ///
    /// Starting (TankEngine): the jets grow from a cough to thick plumes over the two seconds the
    /// engine cranks, flickering as it catches. Running, it is the load that counts, not the speed:
    /// picking up speed the engine labours and the pipes pour smoke, the lowest gears most; rolling
    /// at a steady speed only a thin stream comes out, idling less still. The speed range is split
    /// into <see cref="TankExhaustUseCase.GEARS"/> gears: in each the smoke eases off as it revs up, and on every shift
    /// up it surges again for a moment.
    ///
    /// The plume is many small, faint puffs that overlap and swell into one another; a few big dark
    /// ones read as separate balls, the texture having a dense round core. On top of the rate the
    /// pipes emit by distance, so the trail has no gaps at speed. It simulates in world space and
    /// is left behind; with the engine off the pipes stop emitting and what is out thins away.
    /// How much smoke is <see cref="TankExhaustUseCase"/>; this class feeds the particle systems.
    /// </summary>
    public sealed class TankExhaustBehaviour : IEntityInit, IEntityTick, IEntityDispose
    {
        private readonly ParticleSystem[] _pipes;
        private readonly TankEngine _engine;
        private readonly float _acceleration;
        private readonly float _boostMultiplier;

        private Rigidbody _body;
        private IValue<float> _topSpeed;
        private IValue<Vector2> _input;
        private IValue<bool> _boost;

        private float _boostSmoke = 1f;
        private float _lastSpeed;
        private float _accel;
        private int _gear;
        private float _surge;

        private float _rate;
        private float _speed = TankExhaustUseCase.IDLE_SPEED;
        private float _size = TankExhaustUseCase.IDLE_SIZE;
        private float _alpha = TankExhaustUseCase.IDLE_ALPHA;

        // Experiment: the same smoke as voxel cubes (VoxelExhaustSettings.Voxel).
        private readonly VoxelExhaustSettings _voxel;
        private readonly VoxelExhaustCloud _cloud;
        private Vector3[] _lastPipe;
        private float[] _carry;
        private bool _pipesKnown;

        // The particle cubes' mesh and material (ExhaustCubesUseCase), taken at init when the pipes draw cubes: the
        // level's one mesh (ExhaustContextAPI.ExhaustCubeMesh), or one of its own without a level.
        private Mesh _cubeMesh;
        private Material _cubeMaterial;
        private bool _ownsCubeMesh;
        private bool _ownsCubeMaterial;

        public TankExhaustBehaviour(ParticleSystem[] pipes, TankEngine engine, float acceleration, float boostMultiplier,
            VoxelExhaustSettings voxel = null)
        {
            _voxel = voxel;
            _cloud = voxel != null ? new VoxelExhaustCloud(voxel) : null;
            _pipes = pipes ?? System.Array.Empty<ParticleSystem>();
            _engine = engine;
            _acceleration = Mathf.Max(0.1f, acceleration);
            _boostMultiplier = Mathf.Max(1f, boostMultiplier);
        }

        public void Init(IEntity entity)
        {
            _body = entity.GetRiggedBody();
            _topSpeed = entity.GetMoveSpeed();
            _input = entity.GetDriveInput();
            _boost = entity.TryGetDriveBoost(out IReactiveVariable<bool> boost) ? boost : null;

            bool cubes = Cubes;
            if (cubes)
            {
                _ownsCubeMesh = !GameContext.TryGetInstance(out GameContext game) ||
                                !game.TryGetExhaustCubeMesh(out _cubeMesh) || _cubeMesh == null;
                if (_ownsCubeMesh)
                    _cubeMesh = ExhaustCubesUseCase.BuildMesh();
                _cubeMaterial = ExhaustCubesUseCase.LoadMaterial(out _ownsCubeMaterial);
            }

            foreach (ParticleSystem pipe in _pipes)
            {
                if (pipe == null)
                    continue;

                if (cubes)
                    ExhaustCubesUseCase.Setup(pipe, _voxel, _cubeMesh, _cubeMaterial);
                var emission = pipe.emission;
                emission.rateOverTime = 0f;
                emission.rateOverDistance = 0f;
                pipe.Play(true);
            }
        }

        // The pipes' particles drawn as the voxel cubes (VoxelExhaustSettings.ParticleCubes).
        private bool Cubes => _voxel != null && !_voxel.Voxel && _voxel.ParticleCubes;

        // The cloud's native copies (VoxelExhaustCloud.Burst).
        public void Dispose(IEntity entity)
        {
            _cloud?.Dispose();
            if (_ownsCubeMesh && _cubeMesh != null)
                Object.Destroy(_cubeMesh);
            if (_ownsCubeMaterial && _cubeMaterial != null)
                Object.Destroy(_cubeMaterial);
            _cubeMesh = null;
            _cubeMaterial = null;
        }

        public void Tick(IEntity entity, float deltaTime)
        {
            if (deltaTime <= 0f)
                return;

            Vector3 velocity = _body.linearVelocity;
            velocity.y = 0f;
            float speed = velocity.magnitude;
            float measured = (speed - _lastSpeed) / deltaTime;
            _lastSpeed = speed;
            _accel = TankExhaustUseCase.SmoothAccel(_accel, measured, deltaTime);
            _surge = TankExhaustUseCase.FadeSurge(_surge, deltaTime);

            TankExhaustUseCase.Plume plume;
            switch (_engine.State)
            {
                case TankEngine.EngineState.Starting:
                    plume = TankExhaustUseCase.Crank(_engine.StartProgress, GameTicks.Time);
                    _gear = 0;
                    break;
                case TankEngine.EngineState.Running:
                    plume = TankExhaustUseCase.Running(TankExhaustUseCase.Load(speed, _topSpeed.Value, _boostMultiplier,
                        _input.Value.magnitude, _accel, _acceleration, ref _gear, ref _surge));
                    break;
                default:
                    plume = new TankExhaustUseCase.Plume { Rate = 0f, Jet = _speed, Size = _size, Alpha = _alpha };
                    _gear = 0;
                    break;
            }

            // Shift on the gas: the engine at full chat, BOOST_SMOKE times the smoke.
            bool boosting = TankExhaustUseCase.Boosting(_engine.Running, _boost != null && _boost.Value, _input.Value);
            _boostSmoke = TankExhaustUseCase.BoostSmoke(_boostSmoke, boosting, deltaTime);
            _rate = TankExhaustUseCase.SmoothRate(_rate, plume.Rate * _boostSmoke, deltaTime);
            _speed = TankExhaustUseCase.Smooth(_speed, plume.Jet, deltaTime);
            _size = TankExhaustUseCase.Smooth(_size, plume.Size, deltaTime);
            _alpha = TankExhaustUseCase.Smooth(_alpha, plume.Alpha, deltaTime);

            bool running = _engine.State != TankEngine.EngineState.Off;
            bool voxel = _voxel != null && _voxel.Voxel;
            Apply(running, voxel);
            if (_cloud != null)
            {
                if (voxel)
                    EmitCubes(running, deltaTime);
                else
                    _pipesKnown = false;
                _cloud.Tick(deltaTime);
            }
        }

        /// <summary>
        /// Cubes out of each pipe where the particles would come: the rate and the per-metre rate,
        /// scaled down (a cube is bigger than a particle), aimed along the pipe.
        /// </summary>
        private void EmitCubes(bool running, float deltaTime)
        {
            if (_lastPipe == null || _lastPipe.Length != _pipes.Length)
            {
                _lastPipe = new Vector3[_pipes.Length];
                _carry = new float[_pipes.Length];
                _pipesKnown = false;
            }

            float perMetre = TankExhaustUseCase.PerMetre(running, _boostSmoke);
            for (int p = 0; p < _pipes.Length; p++)
            {
                ParticleSystem pipe = _pipes[p];
                if (pipe == null)
                    continue;

                Transform t = pipe.transform;
                Vector3 position = t.position;
                float metres = _pipesKnown ? Vector3.Distance(position, _lastPipe[p]) : 0f;
                Vector3 from = _pipesKnown ? _lastPipe[p] : position;
                _lastPipe[p] = position;

                int n = TankExhaustUseCase.CubesToEmit(ref _carry[p], _rate, deltaTime, perMetre, metres, _voxel.RateScale);
                for (int i = 0; i < n; i++)
                {
                    // Spread along the way the pipe moved this frame: no clumps at speed.
                    Vector3 at = Vector3.Lerp(from, position, (i + Random.value) / n);
                    _cloud.Emit(at, t.forward, _speed, _size, _alpha);
                }
            }
            _pipesKnown = true;
        }

        private void Apply(bool running, bool voxel)
        {
            if (voxel)
            {
                // The cubes take over: the particle smoke stops, what is out thins away.
                foreach (ParticleSystem pipe in _pipes)
                {
                    if (pipe == null)
                        continue;
                    var off = pipe.emission;
                    off.rateOverTime = 0f;
                    off.rateOverDistance = 0f;
                }
                return;
            }

            if (Cubes)
            {
                ApplyCubes(running);
                return;
            }

            TankExhaustUseCase.SmokeColours(_alpha, out Color dark, out Color light);
            ApplyToPipes(_rate, TankExhaustUseCase.PerMetre(running, _boostSmoke), _size, dark, light);
        }

        /// <summary>
        /// The cube particles: what EmitCubes and VoxelExhaustCloud.Emit gave each C# cube — the rate and the per-metre
        /// rate times RateScale, the jet speed 0.7–1.2, the size 0.7–1.3 times SizeScale, a shade between the dark and
        /// the light colour, the alpha times OpacityScale.
        /// </summary>
        private void ApplyCubes(bool running)
        {
            VoxelExhaustSettings s = _voxel;
            TankExhaustUseCase.CubeColours(s.DarkColor, s.LightColor, _alpha, s.OpacityScale, out Color dark, out Color light);
            ApplyToPipes(_rate * s.RateScale, TankExhaustUseCase.PerMetre(running, _boostSmoke) * s.RateScale,
                _size * s.SizeScale, dark, light);
        }

        private void ApplyToPipes(float rate, float perMetre, float size, Color dark, Color light)
        {
            foreach (ParticleSystem pipe in _pipes)
            {
                if (pipe == null)
                    continue;

                var emission = pipe.emission;
                emission.rateOverTime = rate;
                emission.rateOverDistance = perMetre;

                var main = pipe.main;
                main.startSpeed = new ParticleSystem.MinMaxCurve(_speed * 0.7f, _speed * 1.2f);
                main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size * 1.3f);
                main.startColor = new ParticleSystem.MinMaxGradient(dark, light);
            }
        }
    }
}
