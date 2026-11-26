using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The night's street lamps (AtmosphereLampsUseCase): placing them, the town's lamps, the sick ones, the generic light steps.</summary>
    public sealed class AtmosphereLampsUseCaseTests
    {
        private const float EPS = 1e-4f;
        private static readonly Vector3 NOWHERE = new(10000f, 0f, 10000f); // far from anything on the open scene

        private Random.State _random;

        [SetUp]
        public void SetUp()
        {
            _random = Random.state;
            Random.InitState(4242);
        }

        [TearDown]
        public void TearDown() => Random.state = _random;

        [Test]
        public void FindGround_NoGround_False_AndThePointStays()
        {
            var hits = new RaycastHit[8];
            var near = new Collider[8];
            Assert.IsFalse(AtmosphereLampsUseCase.FindGround(NOWHERE, hits, near, out Vector3 point));
            Assert.AreEqual(NOWHERE, point);
        }

        [Test]
        public void TryPlaceLamp_NoGround_False_AfterTwoJitterRolls()
        {
            var hits = new RaycastHit[8];
            var near = new Collider[8];
            Assert.IsFalse(AtmosphereLampsUseCase.TryPlaceLamp(NOWHERE.x, NOWHERE.z, hits, near, out Vector3 foot, out float yaw));
            Assert.AreEqual(0f, yaw);
            Assert.That(foot.x, Is.InRange(NOWHERE.x - 4f, NOWHERE.x + 4f));
            Assert.That(foot.z, Is.InRange(NOWHERE.z - 4f, NOWHERE.z + 4f));

            Random.InitState(4242);
            Random.Range(-4f, 4f);
            Random.Range(-4f, 4f);
            float next = Random.value;
            Random.InitState(4242);
            AtmosphereLampsUseCase.TryPlaceLamp(NOWHERE.x, NOWHERE.z, hits, near, out _, out _);
            Assert.AreEqual(next, Random.value, "two rolls taken, no yaw rolled");
        }

        [Test]
        public void PlanTownLamp_StreetLamp_AmidItsHeads_Strong()
        {
            AtmosphereLampsUseCase.PlanTownLamp(new[] { new Vector3(0f, 4f, 0f), new Vector3(2f, 4f, 0f) },
                out Vector3 local, out float intensity, out float range);
            Assert.AreEqual(new Vector3(1f, 3.7f, 0f).ToString("F4"), local.ToString("F4"));
            Assert.AreEqual(45f, intensity);
            Assert.AreEqual(28f, range);
        }

        [Test]
        public void PlanTownLamp_ParkLamp_OneHead_Weaker()
        {
            AtmosphereLampsUseCase.PlanTownLamp(new[] { new Vector3(0.5f, 3f, 0f) }, out Vector3 local, out float intensity, out float range);
            Assert.AreEqual(2.7f, local.y, EPS);
            Assert.AreEqual(20f, intensity);
            Assert.AreEqual(18f, range);
        }

        [Test]
        public void RollFlicker_AQuarterOfTheLamps()
        {
            Random.InitState(7);
            bool want = Random.value < 0.25f;
            Random.InitState(7);
            Assert.AreEqual(want, AtmosphereLampsUseCase.RollFlicker());

            int sick = 0;
            Random.InitState(1);
            for (int i = 0; i < 4000; i++)
                if (AtmosphereLampsUseCase.RollFlicker())
                    sick++;
            Assert.That(sick, Is.InRange(850, 1150));
        }

        [Test]
        public void MakeSickLamp_ItsCharacterInRange()
        {
            AtmosphereLampsUseCase.SickLamp lamp = AtmosphereLampsUseCase.MakeSickLamp(null, null, null, Vector3.one, 10f);
            Assert.AreEqual(Vector3.one, lamp.Head);
            Assert.AreEqual(1f, lamp.Level);
            Assert.That(lamp.NextFit, Is.InRange(10.5f, 16f));
            Assert.That(lamp.FitMin, Is.InRange(0.3f, 0.9f));
            Assert.That(lamp.FitMax, Is.InRange(1f, 2.4f));
            Assert.That(lamp.GapMin, Is.InRange(1.5f, 4f));
            Assert.That(lamp.GapMax, Is.InRange(5f, 14f));
            Assert.That(lamp.Snap, Is.InRange(0.15f, 0.5f));
            Assert.That(lamp.Flare, Is.InRange(1.1f, 1.9f));
            Assert.That(lamp.Hum, Is.InRange(1.5f, 6f));
            Assert.That(lamp.HumDepth, Is.InRange(0.05f, 0.25f));
            Assert.That(lamp.Die, Is.InRange(0f, 0.6f));
        }

        [Test]
        public void StepFlicker_Dead_StaysOut()
        {
            var lamp = new AtmosphereLampsUseCase.SickLamp { DeadUntil = 10f };
            AtmosphereLampsUseCase.StepFlicker(lamp, 5f);
            Assert.AreEqual(0f, lamp.Level);
        }

        [Test]
        public void StepFlicker_BetweenFits_Hums()
        {
            var lamp = new AtmosphereLampsUseCase.SickLamp { NextFit = 100f, Hum = 2f, HumDepth = 0.2f, Head = new Vector3(1f, 0f, 0f) };
            AtmosphereLampsUseCase.StepFlicker(lamp, 1f);
            Assert.AreEqual(1f - 0.2f * Mathf.PerlinNoise(3.1f, 2f), lamp.Level, EPS);
        }

        [Test]
        public void StepFlicker_AFitStarts_AndMayEndInTheDark()
        {
            var lamp = new AtmosphereLampsUseCase.SickLamp
            {
                NextFit = 5f, FitMin = 0.5f, FitMax = 1f, GapMin = 2f, GapMax = 3f, Snap = 0f, Die = 0f, Level = 1f
            };
            AtmosphereLampsUseCase.StepFlicker(lamp, 10f);
            Assert.That(lamp.FitUntil, Is.InRange(10.5f, 11f));
            Assert.That(lamp.NextFit, Is.InRange(lamp.FitUntil + 2f, lamp.FitUntil + 3f));
            Assert.AreEqual(1f, lamp.Level, "no snap: the level holds");

            var dying = new AtmosphereLampsUseCase.SickLamp
            {
                NextFit = 5f, FitMin = 0.5f, FitMax = 1f, GapMin = 2f, GapMax = 3f, Snap = 0f, Die = 1f
            };
            AtmosphereLampsUseCase.StepFlicker(dying, 10f);
            Assert.That(dying.DeadUntil, Is.InRange(dying.FitUntil + 8f, dying.FitUntil + 25f));
            Assert.That(dying.NextFit, Is.InRange(dying.DeadUntil + 0.5f, dying.DeadUntil + 3f));
        }

        [Test]
        public void FlickerAll_SetsTheLight_SkipsTheGone()
        {
            var light = new GameObject("Light").AddComponent<Light>();
            var glass = new Material(Shader.Find("Hidden/InternalErrorShader"));
            try
            {
                var lamps = new List<AtmosphereLampsUseCase.SickLamp>
                {
                    new() { Light = null },
                    new() { Light = light, Glass = glass, NextFit = 100f, Hum = 1f, HumDepth = 0f },
                };
                AtmosphereLampsUseCase.FlickerAll(lamps, 1f);
                Assert.AreEqual(6f, light.intensity, EPS);
            }
            finally
            {
                Object.DestroyImmediate(light.gameObject);
                Object.DestroyImmediate(glass);
            }
        }

        [Test]
        public void Follow_HalfWayInLn2OverRate()
        {
            Assert.AreEqual(0.5f, AtmosphereLampsUseCase.Follow(2f, Mathf.Log(2f) / 2f), EPS);
            Assert.AreEqual(0f, AtmosphereLampsUseCase.Follow(5f, 0f), EPS);
        }
    }
}
