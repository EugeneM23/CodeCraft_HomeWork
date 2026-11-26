using Game.Voxels;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game
{
    /// <summary>
    /// Draws the blood mist cloud (the user, 2026-11-25: like the cannon's smoke): see-through voxel cubes with the muzzle
    /// smoke's material (Game/VoxelPuff). Holds the cubes (<see cref="PuffCubes"/>) and the draw buffers; puffing,
    /// moving and the look are the shared <see cref="PuffCloudUseCase"/>'s, the numbers <see cref="DeathFxConfig.mist"/>. The hits call
    /// it through VoxelSpray.MistCloud (Game.Voxels cannot see this assembly). One hidden object, made on the first puff.
    /// </summary>
    public sealed class BloodMistView : MonoBehaviour
    {
        private const int MAX = 3072;
        private const int BATCH = 1023;

        private static readonly int InstanceColorId = Shader.PropertyToID("_InstColor");

        // The one view and the shared mesh and material: made once, a view's own visual state.
        private static BloodMistView s_view;
        private static Mesh s_mesh;
        private static Material s_material;

        private readonly PuffCubes _cubes = new(MAX);
        private readonly Matrix4x4[] _matrices = new Matrix4x4[BATCH];
        private readonly Vector4[] _colors = new Vector4[BATCH];
        private MaterialPropertyBlock _block;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Hook()
        {
            s_view = null;
            VoxelSpray.MistCloud = Emit;
        }

        /// <summary>A puff of blood mist at <paramref name="at"/>, mostly along <paramref name="direction"/>.</summary>
        public static void Emit(Vector3 at, Vector3 direction, float amount)
        {
            if (!Application.isPlaying)
                return;
            DeathFxConfig config = DeathFxConfig.Load();
            if (!config.mistOn)
                return;
            if (s_view == null)
            {
                var go = new GameObject("[BloodMist]") { hideFlags = HideFlags.HideInHierarchy };
                DontDestroyOnLoad(go);
                s_view = go.AddComponent<BloodMistView>();
            }

            PuffCloudUseCase.Puff(s_view._cubes, at, direction, amount, config.mist);
        }

        private void LateUpdate() // perf-ok: Graphics.DrawMeshInstanced lasts one frame; one hidden object for all the mist
        {
            if (_cubes.Count == 0)
                return;
            DeathFxConfig config = DeathFxConfig.Load();
            PuffCloudUseCase.Step(_cubes, Time.deltaTime, config.mist);
            Draw(config);
        }

        private void Draw(DeathFxConfig config)
        {
            s_mesh ??= TankVoxelMuzzleSmokeBehaviour.BuildCubeMesh();
            s_material ??= TankVoxelMuzzleSmokeBehaviour.LoadMaterial();
            _block ??= new MaterialPropertyBlock();
            int n = 0;
            for (int i = 0; i < _cubes.Count; i++)
            {
                PuffCloudUseCase.Look(_cubes, i, config.mist, out _matrices[n], out _colors[n]);
                if (++n < BATCH)
                    continue;
                Flush(n);
                n = 0;
            }

            if (n > 0)
                Flush(n);
        }

        private void Flush(int n)
        {
            _block.SetVectorArray(InstanceColorId, _colors);
            Graphics.DrawMeshInstanced(s_mesh, 0, s_material, _matrices, n, _block, ShadowCastingMode.Off, false);
        }
    }
}
