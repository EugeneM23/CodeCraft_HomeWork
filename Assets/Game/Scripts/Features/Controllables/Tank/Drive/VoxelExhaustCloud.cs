using Game.Voxels;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace Game
{
    /// <summary>
    /// Experiment: the exhaust's cubes in world space — emitted at the pipes, slowed by drag,
    /// rising a little, torn by turbulence, swelling and thinning away; drawn instanced with
    /// Game/VoxelPuff (see-through).
    /// </summary>
    public sealed class VoxelExhaustCloud : System.IDisposable
    {
        /// <summary>A/B switch for the perf bench: the cubes' step in Burst (VoxelExhaustStepJob) or in C# as before.</summary>
        public static bool Burst { get; set; } = true;

        // The same cubes for the Burst step, and what it draws.
        private NativeArray<float3> _nPosition;
        private NativeArray<float3> _nVelocity;
        private NativeArray<float> _nAge;
        private NativeArray<float> _nLife;
        private NativeArray<float> _nSize;
        private NativeArray<float> _nAlpha;
        private NativeArray<float> _nShade;
        private NativeArray<int> _nCount;
        private NativeArray<Matrix4x4> _nMatrices;
        private NativeArray<Vector4> _nColors;
        private uint _seed = 0x9E3779B9u;

        private const int MAX = 6138;
        private const int BATCH = 1023;

        private static readonly int InstanceColorId = Shader.PropertyToID("_InstColor");
        private static Mesh s_mesh;
        private static Material s_material;

        private readonly VoxelExhaustSettings _settings;
        private readonly Vector3[] _position = new Vector3[MAX];
        private readonly Vector3[] _velocity = new Vector3[MAX];
        private readonly float[] _age = new float[MAX];
        private readonly float[] _life = new float[MAX];
        private readonly float[] _size = new float[MAX];
        private readonly float[] _alpha = new float[MAX];
        private readonly float[] _shade = new float[MAX];
        private readonly Matrix4x4[] _matrices = new Matrix4x4[MAX];
        private readonly Vector4[] _colors = new Vector4[MAX];
        private readonly Matrix4x4[] _batchMatrices = new Matrix4x4[BATCH];
        private readonly Vector4[] _batchColors = new Vector4[BATCH];
        private MaterialPropertyBlock _block;
        private int _count;

        public VoxelExhaustCloud(VoxelExhaustSettings settings)
        {
            _settings = settings;
        }

        /// <summary>One cube out of a pipe: <paramref name="speed"/>, <paramref name="size"/> and
        /// <paramref name="alpha"/> as the particle smoke would have them.</summary>
        public void Emit(Vector3 position, Vector3 direction, float speed, float size, float alpha)
        {
            VoxelExhaustSettings s = _settings;
            int i = _count < MAX ? _count++ : Random.Range(0, MAX);

            float cone = Mathf.Tan(s.Cone * Mathf.Deg2Rad);
            Vector3 dir = (direction + Random.insideUnitSphere * cone).normalized;
            _position[i] = position;
            _velocity[i] = dir * (speed * Random.Range(0.7f, 1.2f));
            _age[i] = 0f;
            _life[i] = Mathf.Max(0.05f, Random.Range(s.Lifetime.x, s.Lifetime.y));
            _size[i] = size * Random.Range(0.7f, 1.3f) * s.SizeScale;
            _alpha[i] = alpha;
            _shade[i] = Random.value;
        }

        public void Tick(float deltaTime)
        {
            if (_count == 0 || deltaTime <= 0f)
                return;

            VoxelExhaustSettings s = _settings;
            if (s.ReactToWorld || s.ReactToTanks)
                VoxelPuffField.Apply(_position, _velocity, _size, _count, deltaTime, s.ReactToWorld, s.ReactToTanks);

            float damp = Mathf.Exp(-s.Drag * deltaTime);
            float rise = s.Rise * deltaTime;
            float noise = s.Noise * deltaTime;
            float grid = s.Grid;

            if (Burst)
                StepBurst(s, deltaTime, damp, rise, noise, grid);
            else
                StepManaged(s, deltaTime, damp, rise, noise, grid);

            if (_count == 0)
                return;

            s_mesh ??= TankVoxelMuzzleSmokeBehaviour.BuildCubeMesh();
            s_material ??= TankVoxelMuzzleSmokeBehaviour.LoadMaterial();
            _block ??= new MaterialPropertyBlock();
            for (int start = 0; start < _count; start += BATCH)
            {
                int n = Mathf.Min(BATCH, _count - start);
                if (Burst)
                {
                    NativeArray<Matrix4x4>.Copy(_nMatrices, start, _batchMatrices, 0, n);
                    NativeArray<Vector4>.Copy(_nColors, start, _batchColors, 0, n);
                }
                else
                {
                    System.Array.Copy(_matrices, start, _batchMatrices, 0, n);
                    System.Array.Copy(_colors, start, _batchColors, 0, n);
                }
                _block.SetVectorArray(InstanceColorId, _batchColors);
                Graphics.DrawMeshInstanced(s_mesh, 0, s_material, _batchMatrices, n, _block, ShadowCastingMode.Off, false);
            }
        }

        // The cubes' frame in Burst: copied over, stepped, copied back (the hulls and walls push the managed copy).
        private void StepBurst(VoxelExhaustSettings s, float deltaTime, float damp, float rise, float noise, float grid)
        {
            if (!_nPosition.IsCreated)
                Allocate();

            int count = _count;
            NativeArray<Vector3>.Copy(_position, _nPosition.Reinterpret<Vector3>(), count);
            NativeArray<Vector3>.Copy(_velocity, _nVelocity.Reinterpret<Vector3>(), count);
            NativeArray<float>.Copy(_age, _nAge, count);
            NativeArray<float>.Copy(_life, _nLife, count);
            NativeArray<float>.Copy(_size, _nSize, count);
            NativeArray<float>.Copy(_alpha, _nAlpha, count);
            NativeArray<float>.Copy(_shade, _nShade, count);
            _nCount[0] = count;
            _seed = _seed * 1664525u + 1013904223u;

            Color dark = s.DarkColor, light = s.LightColor;
            new VoxelExhaustStepJob
            {
                DeltaTime = deltaTime,
                Damp = damp,
                Rise = rise,
                Noise = noise,
                Grid = grid,
                Grow = s.Grow,
                FadeStart = s.FadeStart,
                Opacity = s.OpacityScale,
                DarkColor = new float4(dark.r, dark.g, dark.b, dark.a),
                LightColor = new float4(light.r, light.g, light.b, light.a),
                Seed = _seed,
                Count = _nCount,
                Position = _nPosition,
                Velocity = _nVelocity,
                Age = _nAge,
                Life = _nLife,
                Size = _nSize,
                Alpha = _nAlpha,
                Shade = _nShade,
                Matrices = _nMatrices,
                Colors = _nColors
            }.RunNow();

            _count = _nCount[0];
            NativeArray<Vector3>.Copy(_nPosition.Reinterpret<Vector3>(), _position, _count);
            NativeArray<Vector3>.Copy(_nVelocity.Reinterpret<Vector3>(), _velocity, _count);
            NativeArray<float>.Copy(_nAge, _age, _count);
            NativeArray<float>.Copy(_nLife, _life, _count);
            NativeArray<float>.Copy(_nSize, _size, _count);
            NativeArray<float>.Copy(_nAlpha, _alpha, _count);
            NativeArray<float>.Copy(_nShade, _shade, _count);
        }

        private void Allocate()
        {
            _nPosition = new NativeArray<float3>(MAX, Allocator.Persistent);
            _nVelocity = new NativeArray<float3>(MAX, Allocator.Persistent);
            _nAge = new NativeArray<float>(MAX, Allocator.Persistent);
            _nLife = new NativeArray<float>(MAX, Allocator.Persistent);
            _nSize = new NativeArray<float>(MAX, Allocator.Persistent);
            _nAlpha = new NativeArray<float>(MAX, Allocator.Persistent);
            _nShade = new NativeArray<float>(MAX, Allocator.Persistent);
            _nCount = new NativeArray<int>(1, Allocator.Persistent);
            _nMatrices = new NativeArray<Matrix4x4>(MAX, Allocator.Persistent);
            _nColors = new NativeArray<Vector4>(MAX, Allocator.Persistent);
        }

        public void Dispose()
        {
            if (!_nPosition.IsCreated)
                return;
            _nPosition.Dispose();
            _nVelocity.Dispose();
            _nAge.Dispose();
            _nLife.Dispose();
            _nSize.Dispose();
            _nAlpha.Dispose();
            _nShade.Dispose();
            _nCount.Dispose();
            _nMatrices.Dispose();
            _nColors.Dispose();
        }

        private void StepManaged(VoxelExhaustSettings s, float deltaTime, float damp, float rise, float noise, float grid)
        {
            for (int i = 0; i < _count; i++)
            {
                _age[i] += deltaTime;
                if (_age[i] >= _life[i])
                {
                    _count--;
                    _position[i] = _position[_count];
                    _velocity[i] = _velocity[_count];
                    _age[i] = _age[_count];
                    _life[i] = _life[_count];
                    _size[i] = _size[_count];
                    _alpha[i] = _alpha[_count];
                    _shade[i] = _shade[_count];
                    i--;
                    continue;
                }

                Vector3 v = _velocity[i] * damp + Random.insideUnitSphere * noise;
                v.y += rise;
                _velocity[i] = v;
                _position[i] += v * deltaTime;

                float t = _age[i] / _life[i];
                // Swells fast at first, like the particles' size curve.
                float swell = 1f + (s.Grow - 1f) * (1f - (1f - t) * (1f - t));
                float edge = _size[i] * swell;
                float alpha = _alpha[i] * s.OpacityScale * (1f - Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01((t - s.FadeStart) / Mathf.Max(0.01f, 1f - s.FadeStart))));

                Vector3 p = _position[i];
                if (grid > 0.001f)
                    p = new Vector3(Mathf.Round(p.x / grid) * grid, Mathf.Round(p.y / grid) * grid,
                        Mathf.Round(p.z / grid) * grid);
                // TRS with no turn and an even scale, filled in directly: TRS costs more per cube.
                _matrices[i] = new Matrix4x4 { m00 = edge, m11 = edge, m22 = edge, m03 = p.x, m13 = p.y, m23 = p.z, m33 = 1f };

                Color c = Color.Lerp(s.DarkColor, s.LightColor, _shade[i]);
                _colors[i] = new Vector4(c.r, c.g, c.b, Mathf.Clamp01(alpha));
            }
        }
    }
}
