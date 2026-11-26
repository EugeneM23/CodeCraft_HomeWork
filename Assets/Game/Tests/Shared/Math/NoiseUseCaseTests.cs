using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>Value-noise fbm: in 0..1, the same for the same point, not flat.</summary>
    public sealed class NoiseUseCaseTests
    {
        [Test]
        public void Fbm_IsInZeroToOne_Repeatable_AndVaries()
        {
            float min = 1f, max = 0f;
            for (int i = 0; i < 50; i++)
            {
                var p = new Vector2(i * 0.37f - 5f, i * 1.13f + 2f);
                float n = NoiseUseCase.Fbm(p);
                Assert.That(n, Is.InRange(0f, 1f));
                Assert.That(NoiseUseCase.Fbm(p), Is.EqualTo(n));
                min = Mathf.Min(min, n);
                max = Mathf.Max(max, n);
            }
            Assert.That(max - min, Is.GreaterThan(0.1f), "a pattern, not a flat value");
        }
    }
}
