using UnityEngine;
using UnityEngine.Rendering;

namespace Game
{
    /// <summary>
    /// Fire and sparks at a gun's muzzle on a shot, as voxels: a tongue of glowing cubes thrown forward in a cone
    /// (white-yellow, orange, red, dark, shrinking as they cool) and thin spark streaks flying on and falling. The
    /// cannon also puffs flame out sideways from its muzzle brake and lights a brief flash; the machine gun's round
    /// is a much smaller copy whose flicker borrows <see cref="BulletHotSpots"/>' light ring. One per level (GameContext key MuzzleFire, made
    /// with the level by CombatVfxBehaviour); its arrays are a fixed pool (the oldest cube is reused), drawn in one instanced call.
    /// What a shot throws and how it flies and cools is <see cref="VoxelMuzzleFireUseCase"/>.
    /// </summary>
    public sealed class VoxelMuzzleFire : MonoBehaviour
    {
        /// <summary>Most cubes and sparks alive at once (one instanced draw).</summary>
        public const int MAX = 1023;

        /// <summary>Cannon flash lights; the oldest is reused.</summary>
        public const int LIGHTS = 4;

        // The cannon's flash (the user: a real flash of light) and the machine gun's, a short one per round.
        private const float FLASH_TIME = 0.18f;
        private const float FLASH_INTENSITY = 90f;
        private const float FLASH_RANGE = 20f;
        private const float MG_FLASH_TIME = 0.07f;
        private const float MG_FLASH_INTENSITY = 30f;
        private const float MG_FLASH_RANGE = 9f;

        private static readonly int InstanceColorId = Shader.PropertyToID("_InstColor");

        private readonly Vector3[] _position = new Vector3[MAX];
        private readonly Vector3[] _velocity = new Vector3[MAX];
        private readonly float[] _age = new float[MAX];
        private readonly float[] _life = new float[MAX];
        private readonly float[] _size = new float[MAX];
        // 0 flame (brakes hard, rises a little, cools to dark), 1 spark (keeps its speed, falls, a streak).
        private readonly byte[] _kind = new byte[MAX];
        private readonly Matrix4x4[] _matrices = new Matrix4x4[MAX];
        private readonly Vector4[] _colors = new Vector4[MAX];
        private VfxUseCase.FlashRing _flashes = VfxUseCase.NewFlashRing(LIGHTS, FLASH_TIME);
        private int _count;
        private Mesh _mesh;
        private Material _material;
        private bool _ownsMaterial;
        private MaterialPropertyBlock _block;

        /// <summary>Off: shots leave no voxel fire (A/B perf runs, the debug panel).</summary>
        public bool Enabled = true;

        /// <summary>Cubes and sparks alive now (tests, the debug panel).</summary>
        public int Alive => _count;

        /// <summary>Cannon flash lights burning now (tests).</summary>
        public int ActiveLights => CountLights();

        /// <summary>
        /// The cannon fired from <paramref name="muzzle"/> (its forward along the barrel): a burst of flame, side
        /// jets from the muzzle brake, a spray of sparks and a flash. <paramref name="carry"/> is the gun's own
        /// velocity, which the fire keeps.
        /// </summary>
        public void Cannon(Transform muzzle, Vector3 carry)
        {
            if (!Enabled || muzzle == null)
                return;
            Burst(muzzle.position, muzzle.forward, muzzle.right, carry, true);
        }

        /// <summary>The machine gun fired a round from <paramref name="muzzle"/>: a small tongue, a few sparks.</summary>
        public void MachineGun(Transform muzzle, Vector3 carry)
        {
            if (!Enabled || muzzle == null)
                return;
            Burst(muzzle.position, muzzle.forward, muzzle.right, carry, false);
            BulletHotSpots.Flicker(muzzle.position + muzzle.forward * 0.15f);
        }

        /// <summary>
        /// Colour of a flame cube at <paramref name="t"/> (0 just out, 1 gone): white-yellow, orange, red, dark.
        /// The alpha is how bright it glows (0..1).
        /// </summary>
        public static Color FlameColor(float t) => VoxelMuzzleFireUseCase.FlameColor(t);

        /// <summary>
        /// A new one with its pool and flash lights made now (at the level's start: on the first shot it was 120 KB in that
        /// frame). The level's context owns it (CombatVfxBehaviour) and destroys its object with the level.
        /// </summary>
        public static VoxelMuzzleFire Create()
        {
            var go = new GameObject("<VoxelMuzzleFire>");
            var fire = go.AddComponent<VoxelMuzzleFire>();
            fire.Init();
            return fire;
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
                var go = new GameObject("MuzzleFlash");
                go.transform.SetParent(transform, false);
                Light l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.7f, 0.35f);
                l.range = FLASH_RANGE;
                l.shadows = LightShadows.None;
                l.enabled = false;
                _flashes.Lights[i] = l;
            }
        }

        private void Burst(Vector3 origin, Vector3 forward, Vector3 right, Vector3 carry, bool cannon)
        {
            if (cannon)
            {
                for (int k = 0; k < VoxelMuzzleFireUseCase.CANNON_FLAMES; k++)
                    Add(origin, VoxelMuzzleFireUseCase.CannonFlame(forward, carry), VoxelMuzzleFireUseCase.FLAME);
                for (int k = 0; k < VoxelMuzzleFireUseCase.BRAKE_FLAMES; k++)
                    Add(origin, VoxelMuzzleFireUseCase.BrakeFlame(k, forward, right, carry), VoxelMuzzleFireUseCase.FLAME);
                for (int k = 0; k < VoxelMuzzleFireUseCase.CANNON_SPARKS; k++)
                    Add(origin, VoxelMuzzleFireUseCase.CannonSpark(forward, carry), VoxelMuzzleFireUseCase.SPARK);

                Flash(origin + forward * 1.2f, FLASH_INTENSITY, FLASH_RANGE, FLASH_TIME);
            }
            else
            {
                int flames = VoxelMuzzleFireUseCase.MachineGunFlames();
                for (int k = 0; k < flames; k++)
                    Add(origin, VoxelMuzzleFireUseCase.MachineGunFlame(forward, carry), VoxelMuzzleFireUseCase.FLAME);
                int sparks = VoxelMuzzleFireUseCase.MachineGunSparks();
                for (int k = 0; k < sparks; k++)
                    Add(origin, VoxelMuzzleFireUseCase.MachineGunSpark(forward, carry), VoxelMuzzleFireUseCase.SPARK);
                Flash(origin + forward * 0.5f, MG_FLASH_INTENSITY, MG_FLASH_RANGE, MG_FLASH_TIME);
            }
        }

        private void Add(Vector3 at, in VoxelMuzzleFireUseCase.Puff puff, byte kind)
        {
            int i = VfxUseCase.TakeSlot(ref _count, MAX);
            _position[i] = at;
            _velocity[i] = puff.Velocity;
            _age[i] = 0f;
            _life[i] = puff.Life;
            _size[i] = puff.Size;
            _kind[i] = kind;
        }

        // A flash of light at a muzzle: the next light of the pool, at full and fading out over its time.
        private void Flash(Vector3 at, float intensity, float range, float time)
        {
            int flash = VfxUseCase.TakeFlash(ref _flashes, time, intensity);
            Light light = _flashes.Lights[flash];
            light.transform.position = at;
            light.range = range;
            light.intensity = intensity;
            light.enabled = true;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
                return;

            VfxUseCase.StepFadingFlashes(_flashes, dt);

            float flameDamp = VoxelMuzzleFireUseCase.FlameDamp(dt);
            float sparkDamp = VoxelMuzzleFireUseCase.SparkDamp(dt);
            int n = 0;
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
                    _kind[i] = _kind[_count];
                    i--;
                    continue;
                }

                float t = _age[i] / _life[i];
                if (_kind[i] == VoxelMuzzleFireUseCase.FLAME)
                    VoxelMuzzleFireUseCase.StepFlame(ref _position[i], ref _velocity[i], _size[i], t, flameDamp, dt,
                        out _matrices[n], out _colors[n]);
                else
                    VoxelMuzzleFireUseCase.StepSpark(ref _position[i], ref _velocity[i], _size[i], t, sparkDamp, dt,
                        out _matrices[n], out _colors[n]);
                n++;
            }

            if (n > 0)
                Draw(n);
        }

        private void Draw(int count)
        {
            _mesh ??= TankVoxelMuzzleSmokeBehaviour.BuildCubeMesh();
            if (_material == null)
                _material = TankVoxelMuzzleSmokeBehaviour.LoadMaterial(out _ownsMaterial);
            _block ??= new MaterialPropertyBlock();
            _block.SetVectorArray(InstanceColorId, _colors);
            Graphics.DrawMeshInstanced(_mesh, 0, _material, _matrices, count, _block, ShadowCastingMode.Off, false);
        }

        private int CountLights() => VfxUseCase.CountLit(_flashes);
    }
}
