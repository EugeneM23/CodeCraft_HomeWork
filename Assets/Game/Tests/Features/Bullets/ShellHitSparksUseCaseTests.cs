using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>Which way an HE hit's blood fans out of a monster (ShellHitSparksUseCase.FleshFan).</summary>
    public sealed class ShellHitSparksUseCaseTests
    {
        [Test]
        public void FleshFan_Away_GoesOnAlongTheShot_NotBackAtTheTank()
        {
            // The struck surface faces back at the tank (−z); the shot flew along +z.
            Vector3 fan = ShellHitSparksUseCase.FleshFan(Vector3.back, true, 1.4f);

            Assert.That(fan.z, Is.GreaterThan(0f));
            Assert.That(fan.y, Is.GreaterThan(fan.z), "more up than out");
            Assert.That(fan.magnitude, Is.EqualTo(1f).Within(1e-5f));
        }

        [Test]
        public void FleshFan_NotAway_GoesBackAtTheTank()
        {
            Assert.That(ShellHitSparksUseCase.FleshFan(Vector3.back, false, 0.35f).z, Is.LessThan(0f));
        }

        [Test]
        public void FleshFan_NoNormal_GoesUp()
        {
            Assert.That(ShellHitSparksUseCase.FleshFan(Vector3.zero, false, 0f), Is.EqualTo(Vector3.up));
        }
    }
}
