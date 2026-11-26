using NUnit.Framework;
using UnityEngine;
using UC = Game.TankDirtUseCase;

namespace Game.Tests
{
    public sealed class TankDirtUseCaseTests
    {
        [Test]
        public void Splash_AddsCappedAndWets_NothingForNone()
        {
            float dirt = 0.9f, wet = 0f;
            UC.Splash(ref dirt, ref wet, 0.5f);
            Assert.That(dirt, Is.EqualTo(1f));
            Assert.That(wet, Is.EqualTo(1f));

            dirt = 0.2f;
            wet = 0.3f;
            UC.Splash(ref dirt, ref wet, 0f);
            Assert.That(dirt, Is.EqualTo(0.2f));
            Assert.That(wet, Is.EqualTo(0.3f));
        }

        [Test]
        public void Shed_TakesTheShare()
        {
            Assert.That(UC.Shed(0.8f, 0.25f), Is.EqualTo(0.6f).Within(1e-6f));
            Assert.That(UC.Shed(0.8f, 2f), Is.EqualTo(0f));
        }

        [Test]
        public void Dry_OverDryTime()
        {
            Assert.That(UC.Dry(1f, UC.DRY_TIME / 2f), Is.EqualTo(0.5f).Within(1e-6f));
            Assert.That(UC.Dry(0.1f, UC.DRY_TIME), Is.EqualTo(0f));
        }

        [Test]
        public void IsMoving_BySpeedOrTurn()
        {
            Assert.That(UC.IsMoving(Vector3.zero, 0f), Is.False);
            Assert.That(UC.IsMoving(new Vector3(0.5f, 0f, 0f), 0f), Is.True);
            Assert.That(UC.IsMoving(Vector3.zero, -0.2f), Is.True);
        }

        [Test]
        public void Melt_StartsAfterTheDelay_MovingResets()
        {
            float still = 0f;
            Assert.That(UC.Melt(0.5f, ref still, false, 1f), Is.EqualTo(0.5f));
            Assert.That(UC.Melt(0.5f, ref still, false, 1.5f), Is.EqualTo(0.5f - 1.5f / UC.MELT_TIME).Within(1e-6f));
            UC.Melt(0.5f, ref still, true, 1f);
            Assert.That(still, Is.EqualTo(0f));
        }

        [Test]
        public void Melt_CleanTankKeepsItsClock()
        {
            float still = 1f;
            Assert.That(UC.Melt(0f, ref still, false, 1f), Is.EqualTo(0f));
            Assert.That(still, Is.EqualTo(1f));
        }

        [Test]
        public void WorthSending_OnlyPastEpsilon()
        {
            Assert.That(UC.WorthSending(0.5f, 0.5f, 0.501f, 0.5f), Is.False);
            Assert.That(UC.WorthSending(0.5f, 0.5f, 0.51f, 0.5f), Is.True);
            Assert.That(UC.WorthSending(0f, 0f, -1f, -1f), Is.True);
        }

        [Test]
        public void WidenHeights_TakesTheBoxCornersInTheFrame()
        {
            float low = float.MaxValue, high = float.MinValue;
            UC.WidenHeights(new Bounds(Vector3.zero, Vector3.one), Matrix4x4.Translate(Vector3.up), ref low, ref high);
            Assert.That(low, Is.EqualTo(0.5f).Within(1e-6f));
            Assert.That(high, Is.EqualTo(1.5f).Within(1e-6f));
        }
    }
}
