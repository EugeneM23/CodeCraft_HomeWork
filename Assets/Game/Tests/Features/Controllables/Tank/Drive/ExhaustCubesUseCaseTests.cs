using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Tests
{
    public sealed class ExhaustCubesUseCaseTests
    {
        private const float EPS = 1e-4f;

        private GameObject _pipeObject;
        private ParticleSystem _pipe;

        [SetUp]
        public void SetUp()
        {
            _pipeObject = new GameObject("ExhaustPipe");
            _pipe = _pipeObject.AddComponent<ParticleSystem>();
            _pipe.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_pipeObject);

        [Test]
        public void NullPipe_DoesNothing()
        {
            Assert.DoesNotThrow(() => ExhaustCubesUseCase.Setup(null, new VoxelExhaustSettings()));
        }

        [Test]
        public void NullSettings_LeavesThePipeAsItWas()
        {
            int before = _pipe.main.maxParticles;

            ExhaustCubesUseCase.Setup(_pipe, null);

            Assert.That(_pipe.main.maxParticles, Is.EqualTo(before));
            Assert.That(_pipe.GetComponent<ParticleSystemRenderer>().renderMode,
                Is.Not.EqualTo(ParticleSystemRenderMode.Mesh));
        }

        [Test]
        public void Main_LifetimeRangeWorldSpaceNoGravityAndTheCap()
        {
            var s = new VoxelExhaustSettings { Lifetime = new Vector2(1.5f, 2.5f) };

            ExhaustCubesUseCase.Setup(_pipe, s);

            ParticleSystem.MainModule main = _pipe.main;
            Assert.That(main.startLifetime.mode, Is.EqualTo(ParticleSystemCurveMode.TwoConstants));
            Assert.That(main.startLifetime.constantMin, Is.EqualTo(1.5f).Within(EPS));
            Assert.That(main.startLifetime.constantMax, Is.EqualTo(2.5f).Within(EPS));
            Assert.That(main.simulationSpace, Is.EqualTo(ParticleSystemSimulationSpace.World));
            Assert.That(main.gravityModifier.constant, Is.Zero);
            Assert.That(main.maxParticles, Is.EqualTo(3000));
            Assert.That(main.startRotation3D, Is.True);
        }

        [Test]
        public void Shape_IsAConeOfTheSettingsAngle()
        {
            var s = new VoxelExhaustSettings { Cone = 20f };

            ExhaustCubesUseCase.Setup(_pipe, s);

            Assert.That(_pipe.shape.enabled, Is.True);
            Assert.That(_pipe.shape.shapeType, Is.EqualTo(ParticleSystemShapeType.Cone));
            Assert.That(_pipe.shape.angle, Is.EqualTo(20f).Within(EPS));
        }

        [Test]
        public void Size_SwellsFromOneToGrow()
        {
            var s = new VoxelExhaustSettings { Grow = 4f };

            ExhaustCubesUseCase.Setup(_pipe, s);

            ParticleSystem.SizeOverLifetimeModule size = _pipe.sizeOverLifetime;
            Assert.That(size.enabled, Is.True);
            Assert.That(size.size.curveMultiplier, Is.EqualTo(4f).Within(EPS));
            // Born at size 1, full size at the end.
            Assert.That(size.size.curve.Evaluate(0f) * 4f, Is.EqualTo(1f).Within(1e-3f));
            Assert.That(size.size.curve.Evaluate(1f) * 4f, Is.EqualTo(4f).Within(1e-3f));
        }

        [TestCase(0f)]
        [TestCase(0.5f)]
        [TestCase(-3f)]
        public void Size_GrowUnderOne_StaysAtOne(float grow)
        {
            var s = new VoxelExhaustSettings { Grow = grow };

            ExhaustCubesUseCase.Setup(_pipe, s);

            ParticleSystem.MinMaxCurve curve = _pipe.sizeOverLifetime.size;
            Assert.That(curve.curveMultiplier, Is.EqualTo(1f).Within(EPS));
            Assert.That(curve.curve.Evaluate(0f), Is.EqualTo(1f).Within(1e-3f));
            Assert.That(curve.curve.Evaluate(1f), Is.EqualTo(1f).Within(1e-3f));
        }

        [Test]
        public void DragAndRise_FromTheSettings()
        {
            var s = new VoxelExhaustSettings { Drag = 3f, Rise = 0.5f };

            ExhaustCubesUseCase.Setup(_pipe, s);

            Assert.That(_pipe.limitVelocityOverLifetime.enabled, Is.True);
            Assert.That(_pipe.limitVelocityOverLifetime.drag.constant, Is.EqualTo(3f).Within(EPS));
            Assert.That(_pipe.forceOverLifetime.enabled, Is.True);
            Assert.That(_pipe.forceOverLifetime.space, Is.EqualTo(ParticleSystemSimulationSpace.World));
            Assert.That(_pipe.forceOverLifetime.x.constant, Is.Zero);
            Assert.That(_pipe.forceOverLifetime.y.constant, Is.EqualTo(0.5f).Within(EPS));
            Assert.That(_pipe.forceOverLifetime.z.constant, Is.Zero);
        }

        [Test]
        public void Noise_OnWithStrengthFromTheSettings()
        {
            var s = new VoxelExhaustSettings { Noise = 2f };

            ExhaustCubesUseCase.Setup(_pipe, s);

            Assert.That(_pipe.noise.enabled, Is.True);
            Assert.That(_pipe.noise.strength.constant, Is.EqualTo(0.6f).Within(EPS));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        public void Noise_ZeroOrNegative_IsOff(float noise)
        {
            var s = new VoxelExhaustSettings { Noise = noise };

            ExhaustCubesUseCase.Setup(_pipe, s);

            Assert.That(_pipe.noise.enabled, Is.False);
        }

        [Test]
        public void Colour_OpaqueThenFadesOutAfterFadeStart()
        {
            var s = new VoxelExhaustSettings { FadeStart = 0.4f };

            ExhaustCubesUseCase.Setup(_pipe, s);

            Gradient gradient = _pipe.colorOverLifetime.color.gradient;
            Assert.That(_pipe.colorOverLifetime.enabled, Is.True);
            Assert.That(gradient.Evaluate(0f).a, Is.EqualTo(1f).Within(1e-3f));
            Assert.That(gradient.Evaluate(0.4f).a, Is.EqualTo(1f).Within(1e-3f));
            Assert.That(gradient.Evaluate(0.7f).a, Is.EqualTo(0.5f).Within(1e-2f));
            Assert.That(gradient.Evaluate(1f).a, Is.EqualTo(0f).Within(1e-3f));
        }

        [Test]
        public void Colour_NegativeFadeStart_IsClampedToZero_FadesOverTheWholeLife()
        {
            var s = new VoxelExhaustSettings { FadeStart = -1f };

            ExhaustCubesUseCase.Setup(_pipe, s);

            Gradient gradient = _pipe.colorOverLifetime.color.gradient;
            Assert.That(gradient.Evaluate(0f).a, Is.EqualTo(1f).Within(1e-3f));
            Assert.That(gradient.Evaluate(0.5f).a, Is.EqualTo(0.5f).Within(1e-2f));
            Assert.That(gradient.Evaluate(1f).a, Is.EqualTo(0f).Within(1e-3f));
        }

        [Test]
        public void Colour_FadeStartOverOne_IsClampedToOne_OpaqueAllLife()
        {
            var s = new VoxelExhaustSettings { FadeStart = 2f };

            ExhaustCubesUseCase.Setup(_pipe, s);

            Gradient gradient = _pipe.colorOverLifetime.color.gradient;
            Assert.That(gradient.Evaluate(0f).a, Is.EqualTo(1f).Within(1e-3f));
            Assert.That(gradient.Evaluate(0.95f).a, Is.EqualTo(1f).Within(1e-3f));
        }

        [Test]
        public void TumbleOn_CollisionTrailsLightsSheetOff()
        {
            ExhaustCubesUseCase.Setup(_pipe, new VoxelExhaustSettings());

            Assert.That(_pipe.rotationOverLifetime.enabled, Is.True);
            Assert.That(_pipe.rotationOverLifetime.separateAxes, Is.True);
            Assert.That(_pipe.collision.enabled, Is.False);
            Assert.That(_pipe.trails.enabled, Is.False);
            Assert.That(_pipe.lights.enabled, Is.False);
            Assert.That(_pipe.textureSheetAnimation.enabled, Is.False);
        }

        [Test]
        public void Renderer_DrawsInstancedCubeMeshes_WithoutShadows()
        {
            ExhaustCubesUseCase.Setup(_pipe, new VoxelExhaustSettings());

            var renderer = _pipe.GetComponent<ParticleSystemRenderer>();
            Assert.That(renderer.renderMode, Is.EqualTo(ParticleSystemRenderMode.Mesh));
            Assert.That(renderer.mesh, Is.Not.Null);
            Assert.That(renderer.sharedMaterial, Is.Not.Null);
            Assert.That(renderer.enableGPUInstancing, Is.True);
            Assert.That(renderer.alignment, Is.EqualTo(ParticleSystemRenderSpace.World));
            Assert.That(renderer.shadowCastingMode, Is.EqualTo(ShadowCastingMode.Off));
            Assert.That(renderer.receiveShadows, Is.False);
        }

        [Test]
        public void TwoPipes_ShareTheMeshAndTheMaterial()
        {
            var other = new GameObject("OtherPipe");
            try
            {
                ParticleSystem second = other.AddComponent<ParticleSystem>();

                ExhaustCubesUseCase.Setup(_pipe, new VoxelExhaustSettings());
                ExhaustCubesUseCase.Setup(second, new VoxelExhaustSettings());

                var a = _pipe.GetComponent<ParticleSystemRenderer>();
                var b = second.GetComponent<ParticleSystemRenderer>();
                Assert.That(b.mesh, Is.SameAs(a.mesh));
                Assert.That(b.sharedMaterial, Is.SameAs(a.sharedMaterial));
            }
            finally
            {
                Object.DestroyImmediate(other);
            }
        }
    }
}
