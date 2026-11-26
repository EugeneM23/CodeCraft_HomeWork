using System.Collections;
using Atomic.Entities;
using Game.AIKit.Adapters;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests
{
    /// <summary>
    /// The sandbox's alarm (SandboxSceneRig.Attacked): a zombie of the main horde within 10 m of the player's tank sets it;
    /// 6 s after it is gone it is off again (still on at 5.5 s, off by 7 s). A boss (the spider) close by does not set it.
    /// Attacked is polled every frame, as the sandbox's sounds poll it.
    /// </summary>
    public sealed class SandboxAlarmTest
    {
        private const float NEAR = 5f;          // m from the tank the zombie and the spider are put down
        private const float HOLD = 6f;

        private GameObject _spider;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_spider != null)
                Object.Destroy(_spider);
            _spider = null;
            SandboxSceneRig.CleanUp();
            yield return null;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator ZombieNearTheTank_SetsTheAlarm_ItClearsSixSecondsAfter_AndASpiderDoesNot()
        {
            yield return SandboxSceneRig.Load();
            HordeBehaviour horde = SandboxSceneRig.Horde.Horde;
            Transform tank = SandboxSceneRig.TankTransform;
            horde.KillAll();
            SandboxRoaches.Active?.Horde?.KillAll();

            // Quiet first (nothing about since the load, or what was there has been gone 6 s).
            yield return WaitFor(false, HOLD + 2f, "the alarm off before the test");
            Assert.IsFalse(SandboxSceneRig.Attacked, "no alarm with nobody about (an enemy placed near the tank's start?)");

            // 1. A zombie of the main horde 5 m from the tank: the alarm.
            Vector3 at = SandboxSceneRig.Ground(tank.position + Flat(tank.forward) * NEAR);
            Assert.IsTrue(horde.SpawnWalking(at), "a zombie put down by the tank");
            float setAfter = -1f;
            float t = 0f;
            float deadline = SandboxSceneRig.Deadline();
            while (t < 3f)
            {
                SandboxSceneRig.Within(deadline, "the alarm going on");
                SandboxSceneRig.TendSkills();
                yield return null;
                t += Time.deltaTime;
                if (SandboxSceneRig.Attacked)
                {
                    setAfter = t;
                    break;
                }
            }

            Debug.Log($"[SandboxAlarmTest] zombie at {at}, {Vector3.Distance(at, tank.position):0.0} m off; alarm after {setAfter:0.00} s");
            Assert.That(setAfter, Is.GreaterThanOrEqualTo(0f), "a zombie within 10 m set the alarm within 3 s");

            // 2. Gone: on for nearly 6 s more, then off.
            horde.KillAll();
            float killedAt = Time.time;
            float offAt = -1f;
            deadline = SandboxSceneRig.Deadline();
            while (Time.time < killedAt + HOLD + 1f)
            {
                SandboxSceneRig.Within(deadline, "the alarm going off");
                SandboxSceneRig.TendSkills();
                yield return null;
                bool on = SandboxSceneRig.Attacked;
                float since = Time.time - killedAt;
                if (!on && offAt < 0f)
                    offAt = since;
                if (on && offAt >= 0f)
                    Assert.Fail($"the alarm came back on {since:0.00} s after the zombie died");
            }

            Debug.Log($"[SandboxAlarmTest] alarm off {offAt:0.00} s after the zombie died");
            Assert.That(offAt, Is.GreaterThanOrEqualTo(HOLD - 0.5f), "still on until ~6 s after the zombie is gone");
            Assert.That(offAt, Is.LessThanOrEqualTo(HOLD + 1f), "off again ~6 s after the zombie is gone");

            // 3. The spider close by: no alarm.
            Vector3 spiderAt = SandboxSceneRig.Ground(tank.position - Flat(tank.forward) * NEAR);
            MonoEntity spider = SpiderBoss.Spawn(spiderAt, tank.position - spiderAt);
            Assert.That(spider, Is.Not.Null, "a spider put down by the tank");
            _spider = spider.gameObject;
            float nearest = float.MaxValue;
            t = 0f;
            deadline = SandboxSceneRig.Deadline();
            while (t < 3f)
            {
                SandboxSceneRig.Within(deadline, "the spider about");
                SandboxSceneRig.TendSkills();
                yield return null;
                t += Time.deltaTime;
                nearest = Mathf.Min(nearest, Vector3.Distance(spider.transform.position, tank.position));
                Assert.IsFalse(SandboxSceneRig.Attacked, $"a spider {Vector3.Distance(spider.transform.position, tank.position):0.0} m off set the alarm");
            }

            Debug.Log($"[SandboxAlarmTest] spider came within {nearest:0.0} m: no alarm");
            Assert.That(nearest, Is.LessThan(10f), "the spider was within the alarm's 10 m");
            SpiderBoss.KillAll();
            yield return null;
            _spider = null;
        }

        /// <summary>Polls the alarm every frame until it is <paramref name="value"/> or <paramref name="seconds"/> are up.</summary>
        private static IEnumerator WaitFor(bool value, float seconds, string what)
        {
            float t = 0f;
            float deadline = SandboxSceneRig.Deadline();
            while (t < seconds && SandboxSceneRig.Attacked != value)
            {
                SandboxSceneRig.Within(deadline, what);
                SandboxSceneRig.TendSkills();
                yield return null;
                t += Time.deltaTime;
            }
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
        }
    }
}
