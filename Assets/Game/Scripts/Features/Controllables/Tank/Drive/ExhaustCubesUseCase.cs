using UnityEngine;
using UnityEngine.Rendering;

namespace Game
{
    /// <summary>
    /// The exhaust pipes' particles as the voxel cubes (<see cref="VoxelExhaustSettings.ParticleCubes"/>): each pipe's
    /// ParticleSystem draws a cube mesh, GPU-instanced, with Game/VoxelPuffParticle (the look of Game/VoxelPuff), and its
    /// modules take the cubes' lifetime, cone, swelling, drag, rise, turbulence and fade. The per-frame rate, speed, size
    /// and colour come from TankExhaustBehaviour as for the particles. The particle system simulates them: nothing on the
    /// main thread per cube (the C# cubes cost ~0.3 ms a frame for four tanks). They do not meet walls or hulls.
    /// </summary>
    public static class ExhaustCubesUseCase
    {
        private const string MATERIAL = "Voxels/VoxelPuffParticle";
        private const int MAX_PER_PIPE = 3000;

        /// <summary>Turns around a cube: a slow tumble, as smoke lumps roll (deg/s, either way).</summary>
        private const float TUMBLE = 45f;

        /// <summary>The cube the pipes draw. The caller owns it (TankExhaustBehaviour) and destroys it when done.</summary>
        public static Mesh BuildMesh() => TankVoxelMuzzleSmokeBehaviour.BuildCubeMesh();

        /// <summary>
        /// The cubes' material: the asset at Resources/Voxels/VoxelPuffParticle, else one made from its shader
        /// (<paramref name="made"/>: the caller owns that one and destroys it).
        /// </summary>
        public static Material LoadMaterial(out bool made)
        {
            Material material = Resources.Load<Material>(MATERIAL);
            made = material == null;
            if (made)
                material = new Material(Shader.Find("Game/VoxelPuffParticle")) { enableInstancing = true };
            return material;
        }

        /// <summary>The pipe set to draw <paramref name="mesh"/> cubes in <paramref name="material"/> with these settings.</summary>
        public static void Setup(ParticleSystem pipe, VoxelExhaustSettings s, Mesh mesh, Material material)
        {
            if (pipe == null || s == null)
                return;

            var main = pipe.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(s.Lifetime.x, s.Lifetime.y);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0f;
            main.maxParticles = MAX_PER_PIPE;

            var shape = pipe.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = s.Cone;
            shape.radius = 0.02f;

            // A cube swells fast at first: 1 + (Grow - 1)(1 - (1 - t)^2), as the C# cubes.
            var size = pipe.sizeOverLifetime;
            size.enabled = true;
            float grow = Mathf.Max(1f, s.Grow);
            var swell = new AnimationCurve();
            for (int k = 0; k <= 4; k++)
            {
                float t = k / 4f;
                swell.AddKey(new Keyframe(t, (1f + (grow - 1f) * (1f - (1f - t) * (1f - t))) / grow));
            }
            size.size = new ParticleSystem.MinMaxCurve(grow, swell);
            size.separateAxes = false;

            // Drag: v *= exp(-Drag dt), as the C# cubes.
            var limit = pipe.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 1000f;
            limit.drag = s.Drag;
            limit.multiplyDragByParticleSize = false;
            limit.multiplyDragByParticleVelocity = false;

            var force = pipe.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            force.x = 0f;
            force.y = s.Rise;
            force.z = 0f;

            // The turbulence that tears the plume up: the cubes took a random kick a frame; a soft noise field here.
            var noise = pipe.noise;
            noise.enabled = s.Noise > 0f;
            noise.strength = s.Noise * 0.3f;
            noise.frequency = 0.6f;
            noise.octaveCount = 1;
            noise.quality = ParticleSystemNoiseQuality.Medium;
            noise.scrollSpeed = 0.4f;
            noise.damping = true;

            // Full opacity, then thinning away from FadeStart (smoothstep), as the C# cubes.
            var colour = pipe.colorOverLifetime;
            colour.enabled = true;
            float fade = Mathf.Clamp01(s.FadeStart);
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, fade),
                    new GradientAlphaKey(0.5f, fade + (1f - fade) * 0.5f), new GradientAlphaKey(0f, 1f)
                });
            colour.color = new ParticleSystem.MinMaxGradient(gradient);

            var rotation = pipe.rotationOverLifetime;
            rotation.enabled = true;
            rotation.separateAxes = true;
            rotation.x = new ParticleSystem.MinMaxCurve(-TUMBLE * Mathf.Deg2Rad, TUMBLE * Mathf.Deg2Rad);
            rotation.y = new ParticleSystem.MinMaxCurve(-TUMBLE * Mathf.Deg2Rad, TUMBLE * Mathf.Deg2Rad);
            rotation.z = new ParticleSystem.MinMaxCurve(-TUMBLE * Mathf.Deg2Rad, TUMBLE * Mathf.Deg2Rad);

            var collision = pipe.collision;
            collision.enabled = false;
            var sheet = pipe.textureSheetAnimation;
            sheet.enabled = false;
            var trails = pipe.trails;
            trails.enabled = false;
            var lights = pipe.lights;
            lights.enabled = false;

            var renderer = pipe.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                renderer.renderMode = ParticleSystemRenderMode.Mesh;
                renderer.mesh = mesh;
                renderer.sharedMaterial = material;
                renderer.enableGPUInstancing = true;
                renderer.alignment = ParticleSystemRenderSpace.World;
                renderer.sortMode = ParticleSystemSortMode.None;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }
    }
}
