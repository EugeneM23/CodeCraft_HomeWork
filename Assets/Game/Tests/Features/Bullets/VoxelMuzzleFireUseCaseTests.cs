using NUnit.Framework;
using UnityEngine;
using UC = Game.VoxelMuzzleFireUseCase;

namespace Game.Tests
{
    public sealed class VoxelMuzzleFireUseCaseTests
    {
        [SetUp]
        public void SetUp() => Random.InitState(42);

        [Test]
        public void Cone_StaysNearTheAxis()
        {
            for (int i = 0; i < 50; i++)
                Assert.That(Vector3.Angle(UC.Cone(Vector3.forward, 0.28f), Vector3.forward), Is.LessThan(20f));
        }

        [Test]
        public void CannonFlame_FlyForwardWithTheGunsVelocity()
        {
            UC.Puff p = UC.CannonFlame(Vector3.forward, new Vector3(0f, 0f, 100f));
            Assert.That(p.Velocity.z, Is.GreaterThan(100f));
            Assert.That(p.Life, Is.InRange(0.15f, 0.3f));
            Assert.That(p.Size, Is.InRange(0.09f, 0.2f));
        }

        [Test]
        public void BrakeFlame_AlternatesSides()
        {
            Assert.That(UC.BrakeFlame(0, Vector3.forward, Vector3.right, Vector3.zero).Velocity.x, Is.GreaterThan(0f));
            Assert.That(UC.BrakeFlame(1, Vector3.forward, Vector3.right, Vector3.zero).Velocity.x, Is.LessThan(0f));
        }

        [Test]
        public void CannonSpark_FastAndThin()
        {
            UC.Puff p = UC.CannonSpark(Vector3.forward, Vector3.zero);
            Assert.That(p.Velocity.magnitude, Is.InRange(14f, 32f));
            Assert.That(p.Size, Is.InRange(0.025f, 0.045f));
        }

        [Test]
        public void MachineGun_FewFlamesAndSparks()
        {
            for (int i = 0; i < 20; i++)
            {
                Assert.That(UC.MachineGunFlames(), Is.InRange(5, 8));
                Assert.That(UC.MachineGunSparks(), Is.InRange(2, 4));
            }
            Assert.That(UC.MachineGunFlame(Vector3.forward, Vector3.zero).Velocity.magnitude, Is.InRange(4f, 10f));
            Assert.That(UC.MachineGunSpark(Vector3.forward, Vector3.zero).Life, Is.InRange(0.12f, 0.3f));
        }

        [Test]
        public void FlameColor_CoolsAndDims()
        {
            Assert.That(UC.FlameColor(0f), Is.EqualTo(new Color(UC.WhiteHot.r, UC.WhiteHot.g, UC.WhiteHot.b, 1f)));
            Assert.That(UC.FlameColor(1f).a, Is.EqualTo(0f));
            Assert.That(UC.FlameColor(1f).r, Is.EqualTo(UC.Dark.r).Within(1e-6f));
        }

        [Test]
        public void Damps_FlameBrakesHarder()
        {
            Assert.That(UC.FlameDamp(0.1f), Is.EqualTo(Mathf.Exp(-0.9f)).Within(1e-6f));
            Assert.That(UC.SparkDamp(0.1f), Is.GreaterThan(UC.FlameDamp(0.1f)));
        }

        [Test]
        public void StepFlame_BrakesLiftsAndGlows()
        {
            Vector3 position = Vector3.zero, velocity = new(0f, 0f, 10f);
            UC.StepFlame(ref position, ref velocity, 0.1f, 0f, 0.5f, 0.1f, out Matrix4x4 m, out Vector4 c);
            Assert.That(velocity.z, Is.EqualTo(5f).Within(1e-5f));
            Assert.That(velocity.y, Is.EqualTo(0.2f).Within(1e-5f));
            Assert.That(position.z, Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(m.lossyScale.x, Is.EqualTo(0.06f).Within(1e-5f));
            Assert.That(c.w, Is.EqualTo(1f));
        }

        [Test]
        public void StepSpark_FallsAndStreaksAlongItsFlight()
        {
            Vector3 position = Vector3.zero, velocity = new(0f, 0f, 20f);
            UC.StepSpark(ref position, ref velocity, 0.03f, 0f, 1f, 0.1f, out Matrix4x4 m, out Vector4 c);
            Assert.That(velocity.y, Is.EqualTo(-UC.GRAVITY * 0.1f).Within(1e-5f));
            Assert.That(m.lossyScale.z, Is.GreaterThan(m.lossyScale.x));
            Assert.That(c.x, Is.EqualTo(10f).Within(1e-4f));
        }
    }
}
