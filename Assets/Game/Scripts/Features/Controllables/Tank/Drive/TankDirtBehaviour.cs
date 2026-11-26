using System.Collections.Generic;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Mud cakes onto the tank as it drives through it, and builds up: the more it manoeuvres, the
    /// dirtier it gets, up to caked all over the running gear and well up the hull.
    /// TankTrackMarksBehaviour reports the mud churned up (<see cref="Splash"/>) — far more for
    /// sliding round in a turn than for rolling straight — and so does every cannon shot over mud
    /// (TankMuzzleMudBehaviour). Fresh mud is wet and glossy and dries dull over half a minute.
    ///
    /// Standing still, the mud melts away: once the tank has stopped for a couple of seconds the
    /// dirt drains off, all of it in under a minute.
    ///
    /// Drawn by Game/TankDirt on every renderer whose material has a _Dirt property, through a
    /// property block. Each renderer gets its own frame into the tank's space, taken once at start,
    /// so the pattern sticks to the part — the wheels turn with it, the turret swings with it.
    /// The rules (splash, shed, dry, melt, when to send) are <see cref="TankDirtUseCase"/>.
    /// </summary>
    public sealed class TankDirtBehaviour : IEntityInit, IEntityTick
    {
        private static readonly int DirtId = Shader.PropertyToID("_Dirt");
        private static readonly int WetId = Shader.PropertyToID("_DirtWet");
        private static readonly int FrameId = Shader.PropertyToID("_DirtFrame");
        private static readonly int LowId = Shader.PropertyToID("_DirtLow");
        private static readonly int HighId = Shader.PropertyToID("_DirtHigh");

        private readonly List<Renderer> _renderers = new();
        private MaterialPropertyBlock _block;

        private Rigidbody _body;
        private float _dirt;
        private float _wet;
        private float _still;
        private float _sentDirt = -1f;
        private float _sentWet = -1f;

        public float Dirt => _dirt;

        public void Init(IEntity entity)
        {
            Transform root = entity.GetTransform();
            _body = entity.GetRiggedBody();
            _block = new MaterialPropertyBlock();

            // The tank's bottom and top in its own space, from the meshes themselves: a renderer's
            // world bounds are empty while it is off or not yet drawn, and one bad box there puts the
            // whole tank under mud or none of it.
            Matrix4x4 toRoot = root.worldToLocalMatrix;
            List<Matrix4x4> frames = new();
            float low = float.MaxValue;
            float high = float.MinValue;
            foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material material = renderer.sharedMaterial;
                if (material == null || !material.HasProperty(DirtId) ||
                    !renderer.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
                    continue;

                Matrix4x4 frame = toRoot * renderer.transform.localToWorldMatrix;
                _renderers.Add(renderer);
                frames.Add(frame);

                TankDirtUseCase.WidenHeights(filter.sharedMesh.bounds, frame, ref low, ref high);
            }

            if (_renderers.Count == 0)
                return;

            for (int r = 0; r < _renderers.Count; r++)
            {
                Renderer renderer = _renderers[r];
                renderer.GetPropertyBlock(_block);
                _block.SetMatrix(FrameId, frames[r]);
                _block.SetFloat(LowId, low);
                _block.SetFloat(HighId, high);
                _block.SetFloat(DirtId, 0f);
                _block.SetFloat(WetId, 0f);
                renderer.SetPropertyBlock(_block);
            }
        }

        /// <summary>Adds <paramref name="amount"/> of dirt (1 = caked to the top) and wets it.</summary>
        public void Splash(float amount) => TankDirtUseCase.Splash(ref _dirt, ref _wet, amount);

        /// <summary>Sheds a <paramref name="share"/> of the dirt at once — a shot's jolt; 1 leaves the tank clean.</summary>
        public void Shed(float share) => _dirt = TankDirtUseCase.Shed(_dirt, share);

        public void Tick(IEntity entity, float deltaTime)
        {
            if (_renderers.Count == 0)
                return;

            _wet = TankDirtUseCase.Dry(_wet, deltaTime);
            if (_body != null)
                _dirt = TankDirtUseCase.Melt(_dirt, ref _still,
                    TankDirtUseCase.IsMoving(_body.linearVelocity, _body.angularVelocity.y), deltaTime);

            if (!TankDirtUseCase.WorthSending(_dirt, _wet, _sentDirt, _sentWet))
                return;

            _sentDirt = _dirt;
            _sentWet = _wet;
            foreach (Renderer renderer in _renderers)
            {
                if (renderer == null)
                    continue;
                renderer.GetPropertyBlock(_block);
                _block.SetFloat(DirtId, _dirt);
                _block.SetFloat(WetId, _wet);
                renderer.SetPropertyBlock(_block);
            }
        }
    }
}
