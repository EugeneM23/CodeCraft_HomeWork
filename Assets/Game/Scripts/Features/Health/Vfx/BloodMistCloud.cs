using Game.Voxels;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game
{
    /// <summary>
    /// Blood mist as a cloud like the cannon's smoke (the user, 2026-11-25): see-through voxel cubes (Game/VoxelPuff, the
    /// muzzle smoke's material and cube) in dark red, puffed out round a hit or a death, braking hard, settling slowly,
    /// swelling and thinning away. Called through VoxelSpray.MistCloud (Game.Voxels cannot see this assembly). One shared
    /// pool of cubes, stepped and drawn in LateUpdate by a hidden runner object. Prototype: plain C#, no Burst.
    /// Tuned on the debug panel's «Враги» tab.
    /// </summary>
    public sealed class BloodMistCloud : MonoBehaviour
    {
        private const int MAX = 3072;
        private const int BATCH = 1023;

        public static bool On = true;
        /// <summary>Cubes in a puff of amount 1.</summary>
        public static int Cubes = 19; // the user's own tuning, 2026-11-25 (was 40)
        /// <summary>Edge (m) of a cube at its fullest.</summary>
        public static float Size = 1f; // the user (was 0.3)
        /// <summary>How long (s) a cube lives, about.</summary>
        public static float Life = 1.09f; // the user (was 4)
        /// <summary>How see-through: 0 — not seen, 1 — solid.</summary>
        public static float Opacity = 0.078f; // the user (was 0.22)
        /// <summary>Puff speed (m/s) out of the hit, and how far round (m) it starts.</summary>
        public static float Speed = 3.5f; // the user (was 2.2)
        public static float Radius = 0.25f;
        /// <summary>Air brake (1/s) and the steady drift down (m/s², below 0 it settles).</summary>
        public static float Drag = 3f;
        public static float Settle = -0.2f;
        /// <summary>Cubes snap to this grid (m), as the muzzle smoke: a voxel look.</summary>
        public static float Grid = 0.08f;
        public static Color Colour = new(0.32f, 0.015f, 0.015f, 1f);
        public static Color FadeColour = new(0.18f, 0.01f, 0.01f, 1f);

        private static readonly int InstanceColorId = Shader.PropertyToID("_InstColor");
        private static BloodMistCloud s_runner;
        private static Mesh s_mesh;
        private static Material s_material;

        private readonly Vector3[] _position = new Vector3[MAX];
        private readonly Vector3[] _velocity = new Vector3[MAX];
        private readonly float[] _age = new float[MAX];
        private readonly float[] _life = new float[MAX];
        private readonly float[] _size = new float[MAX];
        private readonly Matrix4x4[] _matrices = new Matrix4x4[BATCH];
        private readonly Vector4[] _colors = new Vector4[BATCH];
        private MaterialPropertyBlock _block;
        private int _count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Hook()
        {
            s_runner = null;
            VoxelSpray.MistCloud = Emit;
        }

        /// <summary>A puff of blood mist at <paramref name="at"/>, mostly along <paramref name="direction"/>.</summary>
        public static void Emit(Vector3 at, Vector3 direction, float amount)
        {
            if (!On || !Application.isPlaying)
                return;
            int count = Mathf.RoundToInt(Cubes * amount);
            if (count <= 0)
                return;
            if (s_runner == null)
            {
                var go = new GameObject("[BloodMist]") { hideFlags = HideFlags.HideInHierarchy };
                DontDestroyOnLoad(go);
                s_runner = go.AddComponent<BloodMistCloud>();
            }

            Vector3 aim = direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector3.up;
            for (int k = 0; k < count; k++)
            {
                int i = s_runner._count < MAX ? s_runner._count++ : Random.Range(0, MAX);
                Vector3 heading = (aim * 0.6f + Random.insideUnitSphere).normalized;
                s_runner._position[i] = at + Random.insideUnitSphere * Radius;
                s_runner._velocity[i] = heading * (Speed * Random.Range(0.3f, 1f)) + Vector3.up * Random.Range(0f, 0.6f);
                s_runner._age[i] = 0f;
                s_runner._life[i] = Life * Random.Range(0.6f, 1.15f);
                s_runner._size[i] = Size * Random.Range(0.6f, 1.3f);
            }
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (_count == 0 || dt <= 0f)
                return;

            float damp = Mathf.Exp(-Drag * dt);
            var fall = new Vector3(0f, Settle * dt, 0f);
            s_mesh ??= TankVoxelMuzzleSmokeBehaviour.BuildCubeMesh();
            s_material ??= TankVoxelMuzzleSmokeBehaviour.LoadMaterial();
            _block ??= new MaterialPropertyBlock();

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
                    i--;
                    continue;
                }

                _velocity[i] = _velocity[i] * damp + fall;
                _position[i] += _velocity[i] * dt;

                float t = _age[i] / _life[i];
                // Swells fast from 40 %, holds, shrinks by half and thins away over the second half.
                float grow = Mathf.SmoothStep(0f, 1f, t / 0.2f);
                float shrink = 1f - 0.5f * Mathf.SmoothStep(0f, 1f, (t - 0.6f) / 0.4f);
                float edge = Mathf.Lerp(0.4f, 1f, grow) * shrink * _size[i];
                float alpha = Opacity * (1f - Mathf.SmoothStep(0f, 1f, (t - 0.35f) / 0.65f));
                Vector3 p = _position[i];
                if (Grid > 0.001f)
                    p = new Vector3(Mathf.Round(p.x / Grid) * Grid, Mathf.Round(p.y / Grid) * Grid, Mathf.Round(p.z / Grid) * Grid);
                Color c = Color.Lerp(Colour, FadeColour, t);

                _matrices[n] = new Matrix4x4 { m00 = edge, m11 = edge, m22 = edge, m03 = p.x, m13 = p.y, m23 = p.z, m33 = 1f };
                _colors[n] = new Vector4(c.r, c.g, c.b, alpha);
                if (++n == BATCH)
                {
                    Draw(n);
                    n = 0;
                }
            }

            if (n > 0)
                Draw(n);
        }

        private void Draw(int n)
        {
            _block.SetVectorArray(InstanceColorId, _colors);
            Graphics.DrawMeshInstanced(s_mesh, 0, s_material, _matrices, n, _block, ShadowCastingMode.Off, false);
        }
    }
}
