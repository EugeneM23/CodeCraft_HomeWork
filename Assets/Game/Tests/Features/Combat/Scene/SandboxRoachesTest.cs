using System.Collections;
using Game.AIKit.Adapters;
using Game.Horde;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests
{
    /// <summary>
    /// The sandbox's cockroaches (SandboxRoaches): Release lets a swarm out into the roach horde; they come alive in a
    /// few seconds and run at the player's tank; they die like any enemy through IEnemyTargets (a DamageArea on one
    /// kills it); the procedural rustle is made and playing.
    /// </summary>
    public sealed class SandboxRoachesTest
    {
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            SandboxSceneRig.CleanUp();
            yield return null;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Release_SwarmComesAlive_RunsAtTheTank_DiesToDamageArea_AndRustles()
        {
            yield return SandboxSceneRig.Load();
            SandboxRoaches roaches = SandboxRoaches.Active;
            Assert.That(roaches, Is.Not.Null, "SandboxHorde.Create made the roaches (SandboxHordeConfig.roachArt set?)");
            HordeBehaviour horde = roaches.Horde;
            Assert.That(horde, Is.Not.Null, "the roach horde");
            Assert.AreNotSame(SandboxSceneRig.Horde.Horde, horde, "the roaches are a horde of their own");
            horde.KillAll();
            yield return SandboxSceneRig.Wait(0.5f, "the roach horde emptied");
            int before = horde.AliveCount;

            // 1. A swarm out.
            int released = roaches.Release();
            Debug.Log($"[SandboxRoachesTest] released {released}, alive before {before}");
            Assert.That(released, Is.GreaterThanOrEqualTo(60), "most of the swarm (80) found ground");

            // 2. Alive in the simulation (not just asked for) within a few seconds.
            HordeSimulation sim = null;
            float t = 0f;
            int live = 0;
            float deadline = SandboxSceneRig.Deadline();
            while (t < 5f)
            {
                SandboxSceneRig.Within(deadline, "the swarm coming alive");
                SandboxSceneRig.TendSkills();
                yield return null;
                t += Time.deltaTime;
                sim = horde.Simulation;
                live = sim != null ? sim.AliveCount : 0;
                if (live >= released * 3 / 4)
                    break;
            }

            Debug.Log($"[SandboxRoachesTest] live in the simulation after {t:0.0} s: {live}");
            Assert.That(live, Is.GreaterThanOrEqualTo(released * 3 / 4), "the swarm is alive in the simulation within 5 s");

            // 3. They run at the tank: the mean distance to it drops.
            yield return SandboxSceneRig.Wait(0.5f, "the swarm risen");
            float startMean = MeanDistance(horde.Simulation, SandboxSceneRig.TankTransform.position, out int counted0);
            yield return SandboxSceneRig.Wait(3f, "the swarm running");
            float endMean = MeanDistance(horde.Simulation, SandboxSceneRig.TankTransform.position, out int counted1);
            Debug.Log($"[SandboxRoachesTest] mean distance to the tank {startMean:0.0} m ({counted0}) -> {endMean:0.0} m ({counted1})");
            Assert.That(counted0, Is.GreaterThan(0), "live roaches to measure");
            Assert.That(endMean, Is.LessThan(startMean - 2f).Or.LessThan(4f), "the swarm closed on the tank (or is on it)");

            // 4. Killable through IEnemyTargets: a DamageArea on one kills it.
            Assert.IsTrue(horde.Targets.TryFindNearest(SandboxSceneRig.TankTransform.position + Vector3.up * 50f, 500f,
                out int index, out int version, out Vector3 at), "a roach to hit");
            int aliveBefore = horde.AliveCount;
            SandboxSceneRig.Targets().DamageArea(at, 1f, 100000f, 1f);
            yield return SandboxSceneRig.Wait(0.5f, "the hit roach dying");
            Assert.IsFalse(horde.Targets.IsAlive(index, version), "the roach under the DamageArea died");
            Assert.That(horde.AliveCount, Is.LessThan(aliveBefore), "the roach horde has fewer alive");

            // 5. Their sounds are made: the looping rustle plays (its volume follows the crowd at the tank).
            Transform rustle = roaches.transform.Find("RoachRustle");
            Assert.That(rustle, Is.Not.Null, "the RoachRustle source");
            var source = rustle.GetComponent<AudioSource>();
            Assert.That(source.clip, Is.Not.Null, "the rustle clip (made from noise)");
            Assert.IsTrue(source.loop, "the rustle loops");
            Assert.That(roaches.transform.Find("RoachVoice"), Is.Not.Null, "the voice source (hiss, crunch)");
            Assert.That(SandboxSceneRig.Field(roaches, "_hiss"), Is.Not.Null, "the hiss clip");
            Assert.That(SandboxSceneRig.Field(roaches, "_crunches"), Is.Not.Null, "the crunch clips");
            if (Application.isBatchMode)
                Debug.Log($"[SandboxRoachesTest] batchmode: rustle isPlaying {source.isPlaying} (not asserted, audio may be off)");
            else
                Assert.IsTrue(source.isPlaying, "the rustle is playing");
        }

        /// <summary>Mean flat distance of the live roaches to <paramref name="tank"/>.</summary>
        private static float MeanDistance(HordeSimulation sim, Vector3 tank, out int count)
        {
            count = 0;
            float sum = 0f;
            if (sim == null)
                return float.MaxValue;
            var flatTank = new float2(tank.x, tank.z);
            for (int i = 0; i < sim.HighWater; i++)
            {
                if (!sim.IsSlotLive(i))
                    continue;
                float3 p = sim.GetTargetPosition(i);
                sum += math.distance(new float2(p.x, p.z), flatTank);
                count++;
            }

            return count > 0 ? sum / count : float.MaxValue;
        }
    }
}
