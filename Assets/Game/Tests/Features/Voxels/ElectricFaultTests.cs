using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>A tank's wiring shorts now and then: driven by a fake clock in small steps, with a fixed random seed.</summary>
    public sealed class ElectricFaultTests
    {
        private const float DT = 0.01f;         // s per fake frame
        private const float RUN = 300f;         // s simulated
        private const float BROWN_MIN = 0.15f;
        private const float BROWN_MAX = 0.5f;
        private const float FLARE_MIN = 1.05f;
        private const float FLARE_MAX = 1.35f;
        private const float EPS = 1e-4f;

        private Random.State _random;

        [SetUp]
        public void SetUp()
        {
            _random = Random.state;
            Random.InitState(12345);
        }

        [TearDown]
        public void TearDown() => Random.state = _random;

        private struct Frame
        {
            public float Time;
            public float Level;
            public bool Flared;
        }

        private static List<Frame> Run(ElectricFault fault, float seconds)
        {
            var frames = new List<Frame>();
            int steps = Mathf.RoundToInt(seconds / DT);
            for (int i = 0; i <= steps; i++)
            {
                float t = i * DT;
                float level = fault.Level(t);
                frames.Add(new Frame { Time = t, Level = level, Flared = fault.Flared });
            }
            return frames;
        }

        // Completed shorts as (first frame below/above full power, first frame back at full power).
        private static List<Vector2> Shorts(List<Frame> frames)
        {
            var shorts = new List<Vector2>();
            float start = -1f;
            foreach (Frame f in frames)
            {
                bool full = f.Level == 1f;
                if (!full && start < 0f)
                    start = f.Time;
                else if (full && start >= 0f)
                {
                    shorts.Add(new Vector2(start, f.Time));
                    start = -1f;
                }
            }
            return shorts;
        }

        [Test]
        public void BeforeTheFirstShort_TheLampsGetFullPower_AndNoSparks()
        {
            var fault = new ElectricFault();
            // The first short comes 6..25 s after the first call.
            foreach (Frame f in Run(fault, 5.9f))
            {
                Assert.AreEqual(1f, f.Level, $"full power at {f.Time} s");
                Assert.IsFalse(f.Flared, $"no sparks at {f.Time} s");
            }
        }

        [Test]
        public void DuringAShort_TheLightIsDeadBrownedOutOrFlaring_AndSparksFlyOnlyOnAFlare()
        {
            List<Frame> frames = Run(new ElectricFault(), RUN);
            int dead = 0, brown = 0, flare = 0, sparks = 0;
            foreach (Frame f in frames)
            {
                if (f.Flared)
                {
                    sparks++;
                    Assert.That(f.Level, Is.InRange(FLARE_MIN - EPS, FLARE_MAX + EPS), $"sparks only on a flare, at {f.Time} s");
                }
                if (f.Level == 1f)
                    continue;
                if (f.Level == 0f)
                    dead++;
                else if (f.Level >= BROWN_MIN - EPS && f.Level <= BROWN_MAX + EPS)
                    brown++;
                else if (f.Level >= FLARE_MIN - EPS && f.Level <= FLARE_MAX + EPS)
                    flare++;
                else
                    Assert.Fail($"level {f.Level} at {f.Time} s is neither dead, browned out nor a flare");
            }

            Assert.Greater(dead, 0, "the lamps go dead in a short");
            Assert.Greater(brown, 0, "the lamps brown out in a short");
            Assert.Greater(flare, 0, "the lamps flare in a short");
            Assert.Greater(sparks, 0, "a flare throws sparks");
            Assert.Less(sparks, flare, "sparks fly on the frame of the flare's snap only, not every frame it holds");
        }

        [TestCase(12345)]
        [TestCase(1)]
        [TestCase(777)]
        public void AfterAShort_FullPowerAgain_AndTheNextShortComes15To40SecondsLater(int seed)
        {
            Random.InitState(seed);
            List<Vector2> shorts = Shorts(Run(new ElectricFault(), RUN));

            Assert.GreaterOrEqual(shorts.Count, 5, "shorts keep coming over 300 s");
            Assert.That(shorts[0].x, Is.InRange(6f - DT, 25f + DT), "the first short comes 6..25 s in");
            for (int i = 0; i < shorts.Count; i++)
            {
                float lasts = shorts[i].y - shorts[i].x;
                Assert.That(lasts, Is.InRange(0.4f - DT, 1.5f + DT), $"short {i} lasts 0.4..1.5 s");
                if (i == 0)
                    continue;
                float gap = shorts[i].x - shorts[i - 1].y;
                Assert.That(gap, Is.InRange(15f - DT, 40f + DT), $"the gap before short {i} is 15..40 s");
            }
        }
    }
}
