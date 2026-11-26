using Atomic.Entities;
using Game.Horde;
using Unity.Collections;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Draws the living horde: one instanced renderer per kind (the crowd the step left visible) and the acid in flight,
    /// and gives the step the game camera's frustum to cull by. A view of the horde entity: <see cref="HordeBehaviour"/>
    /// calls it in its frame's order, between the step's Complete and Schedule, and while the game is paused. Allocates
    /// nothing per frame.
    /// </summary>
    public sealed class HordeRenderView : IEntityInit, IEntityDispose
    {
        private readonly HordeArtConfig _art;
        private readonly HordeOptions _options;
        private readonly Plane[] _planes = new Plane[6];
        private readonly HordeRenderer[] _renderers = new HordeRenderer[HordeKinds.COUNT];
        private readonly int[] _drawnCounts = new int[HordeKinds.COUNT];
        private HordeRenderer _acid;
        private int _acidDrawn;
        private Camera _camera;

        public HordeRenderView(HordeArtConfig art, HordeOptions options)
        {
            _art = art;
            _options = options ?? new HordeOptions();
        }

        /// <summary>Crowd shadows (measured separately: off by default).</summary>
        public bool CastShadows
        {
            get => _renderers[0] != null && _renderers[0].CastShadows;
            set
            {
                _options.castShadows = value;
                for (int k = 0; k < _renderers.Length; k++)
                    if (_renderers[k] != null)
                        _renderers[k].CastShadows = value;
            }
        }

        public void Init(IEntity entity)
        {
            for (int row = 0; row < HordeKinds.COUNT; row++)
            {
                float scale = _options.Kind(row).RenderScale;
                _renderers[row] = new HordeRenderer(_art.mesh, _art.material, _options.capacity) { CastShadows = _options.castShadows };
                _renderers[row].SetLook(scale, _art.TintOf(row), _art.EmissionOf(row));
            }

            // Acid: the corpse path of the same shader (a static mesh at a position), a sphere tinted green.
            Mesh acidMesh = _art.acidMesh != null ? _art.acidMesh : Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            Material acidMaterial = _art.acidMaterial != null ? _art.acidMaterial : _art.material;
            _acid = new HordeRenderer(acidMesh, acidMaterial, HordeSimulation.MAX_PROJECTILES, true);
            _acid.SetLook(_art.acidSize, _art.acidColor, _art.acidEmission);
        }

        public void Dispose(IEntity entity)
        {
            for (int k = 0; k < _renderers.Length; k++)
            {
                _renderers[k]?.Dispose();
                _renderers[k] = null;
            }

            _acid?.Dispose();
            _acid = null;
        }

        /// <summary>Uploads and draws the visible crowd of kind row <paramref name="kind"/> (<paramref name="visible"/>: the step's).</summary>
        public void DrawKind(HordeSimulation simulation, NativeArray<HordeInstance> visible, int kind, Bounds bounds)
        {
            simulation.GetVisibleRange(kind, out int start, out int count);
            _renderers[kind].Upload(visible, start, 0, count);
            _drawnCounts[kind] = count;
            _renderers[kind].Draw(count, bounds);
        }

        /// <summary>Uploads and draws the acid in flight.</summary>
        public void DrawShots(HordeSimulation simulation, Bounds bounds)
        {
            NativeArray<HordeInstance> shots = simulation.ShotInstances;
            _acid.Upload(shots, 0, 0, shots.Length);
            _acidDrawn = shots.Length;
            _acid.Draw(_acidDrawn, bounds);
        }

        /// <summary>The game is paused: kind row <paramref name="kind"/> drawn as it stood (the instance buffer keeps the last upload).</summary>
        public void DrawKindPaused(int kind, Bounds bounds) => _renderers[kind].Draw(_drawnCounts[kind], bounds);

        /// <summary>The game is paused: the acid drawn where it hung.</summary>
        public void DrawShotsPaused(Bounds bounds) => _acid.Draw(_acidDrawn, bounds);

        /// <summary>Nothing drawn while paused until the next frame draws (the horde was cleared for a new arena).</summary>
        public void Clear()
        {
            for (int k = 0; k < HordeKinds.COUNT; k++)
                _drawnCounts[k] = 0;
            _acidDrawn = 0;
        }

        /// <summary>The next step keeps visible only what the game camera sees (all of it with no camera).</summary>
        public void Cull(HordeSimulation simulation)
        {
            if (_camera == null)
                _camera = Camera.main;
            if (_camera != null)
            {
                GeometryUtility.CalculateFrustumPlanes(_camera, _planes);
                simulation.SetCullingPlanes(_planes);
            }
            else
            {
                simulation.SetCullingPlanes(null);
            }
        }
    }
}
