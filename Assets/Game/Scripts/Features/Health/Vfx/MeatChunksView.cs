using System.Collections.Generic;
using Game.Voxels;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game
{
    /// <summary>
    /// The bits of meat (the user, 2026-11-26): holds their pool and ring (<see cref="MeatChunks"/>), steps them and
    /// draws them all with the debris' cube and material (colour per instance); throwing, settling and laying are
    /// <see cref="MeatChunkUseCase"/>'s, the numbers <see cref="DeathFxConfig.meat"/>. The hits call it through
    /// VoxelSpray.MeatChunks (Game.Voxels cannot see this assembly). One hidden object, made on the first throw.
    /// </summary>
    public sealed class MeatChunksView : MonoBehaviour
    {
        private const int BATCH = 1023;

        /// <summary>The bits' physics layer (Debris) and the layers they pass through: the walkers, the tank, each other.</summary>
        private const int LAYER = 15;
        private const int PASS_THROUGH = (1 << 8) | (1 << 9) | (1 << LAYER);

        private static readonly int InstanceColorId = Shader.PropertyToID("_InstColor");

        // The one view: made once, a view's own visual state.
        private static MeatChunksView s_view;

        private readonly MeatChunks _meat = new();
        private readonly Matrix4x4[] _matrices = new Matrix4x4[BATCH];
        private readonly Vector4[] _colors = new Vector4[BATCH];
        private MaterialPropertyBlock _block;
        private Material _material;
        private Mesh _mesh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Hook()
        {
            s_view = null;
            VoxelSpray.MeatChunks = Throw;
        }

        /// <summary>Bits of meat at <paramref name="at"/> along <paramref name="direction"/>; false while they are off.</summary>
        public static bool Throw(Vector3 at, Vector3 direction, float share, IReadOnlyList<Color32> colors)
        {
            if (!Application.isPlaying)
                return false;
            MeatLook look = DeathFxConfig.Load().meat;
            if (look == null || !look.on)
                return false;
            if (s_view == null)
            {
                var go = new GameObject("[MeatChunks]") { hideFlags = HideFlags.HideInHierarchy };
                DontDestroyOnLoad(go);
                s_view = go.AddComponent<MeatChunksView>();
                s_view.MakeBodies();
            }

            MeatChunkUseCase.Throw(s_view._meat, at, direction, share, colors, look);
            return true;
        }

        /// <summary>Every bit goes, in flight and lying (the debug panel).</summary>
        public static void ClearAll()
        {
            if (s_view != null)
                MeatChunkUseCase.Clear(s_view._meat);
        }

        /// <summary>Bits lying now (the debug panel).</summary>
        public static int Lying => s_view != null ? s_view._meat.LyingCount : 0;

        private void MakeBodies()
        {
            for (int i = 0; i < MeatChunks.MAX_FLYING; i++)
            {
                var go = new GameObject("Meat") { layer = LAYER };
                go.transform.SetParent(transform, false);
                go.AddComponent<BoxCollider>();
                var body = go.AddComponent<Rigidbody>();
                body.mass = 0.3f;
                body.linearDamping = 0.05f;
                body.angularDamping = 0.6f;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                // Their own gravity, by the flight's phase (MeatChunkUseCase.Pull).
                body.useGravity = false;
                body.excludeLayers = PASS_THROUGH;
                go.SetActive(false);
                _meat.Bodies[i] = body;
            }
        }

        private void FixedUpdate() => MeatChunkUseCase.Pull(_meat, DeathFxConfig.Load().meat); // perf-ok: one hidden object for all the meat

        private void LateUpdate() // perf-ok: Graphics.DrawMeshInstanced lasts one frame; one hidden object for all the meat
        {
            MeatChunkUseCase.Step(_meat, Time.deltaTime, DeathFxConfig.Load().meat);
            if (_meat.Flying == 0 && _meat.LyingCount == 0)
                return;
            VoxelWorld world = VoxelWorld.Instance;
            if (_material == null && world != null && world.Debris != null)
            {
                _material = world.Debris.Material;
                _mesh = world.Debris.CubeMesh;
            }

            if (_material == null || _mesh == null)
                return;
            _block ??= new MaterialPropertyBlock();
            Draw();
        }

        private void Draw()
        {
            int n = 0;
            for (int i = 0; i < MeatChunks.MAX_FLYING; i++)
            {
                if (!_meat.Busy[i])
                    continue;
                _matrices[n] = _meat.Bodies[i].transform.localToWorldMatrix;
                _colors[n] = _meat.FlyingColors[i];
                if (++n < BATCH)
                    continue;
                Flush(n);
                n = 0;
            }

            for (int i = 0; i < _meat.LyingCount; i++)
            {
                int slot = MeatChunkUseCase.LyingSlot(_meat, i);
                _matrices[n] = _meat.Lying[slot];
                _colors[n] = _meat.LyingColors[slot];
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
            Graphics.DrawMeshInstanced(_mesh, 0, _material, _matrices, n, _block, ShadowCastingMode.On, true);
        }
    }
}
