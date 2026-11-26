using UnityEngine;
using UnityEngine.Rendering;

namespace Game
{
    /// <summary>
    /// Machine-gun hits: a spray of glowing voxel sparks (bright HDR cubes, so Bloom catches them) thrown off the
    /// surface round the ricochet direction, falling, stretching along their flight and cooling from white-yellow to
    /// orange-red; and a short flash of light at the hit. One per level (GameContext key HitSparks, made with the level by
    /// CombatVfxBehaviour); its arrays are a
    /// fixed pool (the oldest spark is reused), its lights a small ring.
    /// Where the sparks fly and how they are drawn is <see cref="VoxelSparksUseCase"/>.
    /// </summary>
    public sealed class VoxelSparks : MonoBehaviour
    {
        private const int MAX = 1500;
        private const int BATCH = 1023;
        private const int LIGHTS = 6;

        private static readonly int InstanceColorId = Shader.PropertyToID("_InstColor");

        private readonly Vector3[] _position = new Vector3[MAX];
        private readonly Vector3[] _velocity = new Vector3[MAX];
        private readonly float[] _age = new float[MAX];
        private readonly float[] _life = new float[MAX];
        private readonly float[] _size = new float[MAX];
        private readonly Matrix4x4[] _matrices = new Matrix4x4[BATCH];
        private readonly Vector4[] _colors = new Vector4[BATCH];
        private VfxUseCase.FlashRing _flashes = VfxUseCase.NewFlashRing(LIGHTS, VoxelSparksUseCase.FLASH_TIME);
        private int _count;
        private Mesh _mesh;
        private Material _material;
        private bool _ownsMaterial;
        private MaterialPropertyBlock _block;

        /// <summary>Sparks in the air now (tests, the debug panel).</summary>
        public int Alive => _count;

        /// <summary>
        /// Sparks off a hit at <paramref name="point"/> on a surface facing <paramref name="normal"/>, struck along
        /// <paramref name="direction"/>. <paramref name="power"/> above 1 throws them faster and lets them burn longer and
        /// thicker (an HE shell's hit).
        /// </summary>
        public void Emit(Vector3 point, Vector3 normal, Vector3 direction, int count = 26, float power = 1f)
        {
            Spray(point, normal, direction, count, Mathf.Max(0.1f, power));
        }

        /// <summary>
        /// A new one with its pool and flash lights made now (at the level's start, not in the frame of the first hit).
        /// The level's context owns it (CombatVfxBehaviour) and destroys its object with the level.
        /// </summary>
        public static VoxelSparks Create()
        {
            var go = new GameObject("<VoxelSparks>");
            var sparks = go.AddComponent<VoxelSparks>();
            sparks.Init();
            return sparks;
        }

        /// <summary>The cube mesh and, when it was made here, the material go with the level.</summary>
        private void OnDestroy()
        {
            if (_mesh != null)
                Destroy(_mesh);
            if (_ownsMaterial && _material != null)
                Destroy(_material);
            _mesh = null;
            _material = null;
        }

        /// <summary>Called right after AddComponent, not Awake: Awake does not run in edit mode (tests).</summary>
        private void Init()
        {
            for (int i = 0; i < LIGHTS; i++)
            {
                var go = new GameObject("SparkLight");
                go.transform.SetParent(transform, false);
                Light l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.72f, 0.35f);
                l.range = 3.5f;
                l.shadows = LightShadows.None;
                l.enabled = false;
                _flashes.Lights[i] = l;
            }
        }

        private void Spray(Vector3 point, Vector3 normal, Vector3 direction, int count, float power)
        {
            VfxUseCase.Ricochet(normal, direction, out Vector3 n, out Vector3 bounce);
            Vector3 at = VoxelSparksUseCase.SprayPoint(point, n);
            for (int k = 0; k < count; k++)
            {
                int i = VfxUseCase.TakeSlot(ref _count, MAX);
                VoxelSparksUseCase.Spark(bounce, n, power, out _velocity[i], out _life[i], out _size[i]);
                _position[i] = at;
                _age[i] = 0f;
            }

            int flash = VfxUseCase.TakeFlash(ref _flashes, VoxelSparksUseCase.FLASH_TIME, VoxelSparksUseCase.FLASH_PEAK);
            Light light = _flashes.Lights[flash];
            light.transform.position = VoxelSparksUseCase.FlashPoint(point, n);
            light.enabled = true;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
                return;

            VfxUseCase.StepFadingFlashes(_flashes, dt);

            float damp = SpringUseCase.Decay(dt, VoxelSparksUseCase.DRAG);
            for (int i = 0; i < _count; i++)
            {
                _age[i] += dt;
                if (_age[i] >= _life[i])
                {
                    _count--;
                    _position[i] = _position[_count];
                    _velocity[i] = _velocity[_count];
                    _age[i] = _age[_count];
                    _life[i] = _life[_count];
                    _size[i] = _size[_count];
                    i--;
                    continue;
                }
                VfxUseCase.Fall(ref _position[i], ref _velocity[i], damp, VfxUseCase.SPARK_GRAVITY, dt);
            }

            if (_count > 0)
                Draw();
        }

        private void Draw()
        {
            _mesh ??= TankVoxelMuzzleSmokeBehaviour.BuildCubeMesh();
            if (_material == null)
                _material = TankVoxelMuzzleSmokeBehaviour.LoadMaterial(out _ownsMaterial);
            _block ??= new MaterialPropertyBlock();

            for (int start = 0; start < _count; start += BATCH)
            {
                int n = Mathf.Min(BATCH, _count - start);
                for (int k = 0; k < n; k++)
                {
                    int i = start + k;
                    VfxUseCase.Streak(_position[i], _velocity[i], _size[i], _age[i] / _life[i], VoxelSparksUseCase.STRETCH,
                        VoxelSparksUseCase.BRIGHTNESS, out _matrices[k], out _colors[k]);
                }
                _block.SetVectorArray(InstanceColorId, _colors);
                Graphics.DrawMeshInstanced(_mesh, 0, _material, _matrices, n, _block, ShadowCastingMode.Off, false);
            }
        }
    }
}
