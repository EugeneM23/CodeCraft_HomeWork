using System.Collections;
using Atomic.Entities;
using Game.AIKit.Adapters;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests
{
    /// <summary>
    /// The scolopendra boss (CentipedeBoss, I in the sandbox): EnemyTankSpawner.SpawnCentipede puts one down; in 3 s its
    /// head has gone more than 3 m; all the while every segment stays within GAP·SIZE·1.6 of the one ahead (the chain
    /// holds); every planted foot is on a surface (a collider within 0.3 m); KillAll removes it.
    /// </summary>
    public sealed class SandboxCentipedeTest
    {
        private const float FOOT_ON_SURFACE = 0.3f;

        private GameObject _spawned;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_spawned != null)
                Object.Destroy(_spawned);
            _spawned = null;
            SandboxSceneRig.CleanUp();
            yield return null;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator SpawnCentipede_Walks_ChainHolds_FeetPlanted_AndKillAllRemovesIt()
        {
            yield return SandboxSceneRig.Load();
            CentipedeBoss.KillAll();
            yield return null;

            MonoEntity boss = SandboxSceneRig.Spawner.SpawnCentipede();
            Assert.That(boss, Is.Not.Null, "SpawnCentipede found ground round the player");
            _spawned = boss.gameObject;
            Assert.AreEqual(1, CentipedeBoss.Alive, "one centipede alive");

            // The shape and the walk are CentipedeBodyUseCase's since 714c861ae (the head's speed is its walker's).
            int segments = CentipedeBodyUseCase.SEGMENTS;
            float gap = CentipedeBodyUseCase.GAP;
            float size = CentipedeBodyUseCase.SIZE;
            float speed = CentipedeBodyUseCase.WALKER.speed;
            float link = gap * size * 1.6f;

            Transform head = boss.transform.Find("Head");
            Assert.That(head, Is.Not.Null, "the head");
            yield return null; // the first Update / LateUpdate place the body
            yield return null;
            Vector3 start = head.position;

            var segmentArray = (IList)boss.GetCentipedeBody().segments;
            Assert.AreEqual(segments, segmentArray.Count, "the segments");
            var roots = new Transform[segments];
            for (int s = 0; s < segments; s++)
                roots[s] = (Transform)SandboxSceneRig.Field(segmentArray[s], "Root");

            float worstLink = 0f, worstFoot = 0f;
            string worstLinkAt = "", worstFootAt = "";
            int frames = 0, plantedSeen = 0;
            float t = 0f;
            float deadline = SandboxSceneRig.Deadline();
            while (t < 3f)
            {
                SandboxSceneRig.Within(deadline, "the centipede walking");
                SandboxSceneRig.TendSkills();
                yield return null;
                t += Time.deltaTime;
                frames++;

                // Read after Update, before LateUpdate: the segments are last frame's, the head this frame's (it moved
                // up to SPEED·dt since, or fell): that slack on the first link only.
                for (int s = 0; s < segments; s++)
                {
                    Vector3 front = s == 0 ? head.position : roots[s - 1].position;
                    float d = Vector3.Distance(front, roots[s].position);
                    float allowed = s == 0 ? link + speed * 2f * Time.deltaTime + 0.1f : link;
                    if (d - allowed > worstLink)
                    {
                        worstLink = d - allowed;
                        worstLinkAt = $"segment {s}: {d:0.00} m from the one ahead (allowed {allowed:0.00}) at {t:0.00} s";
                    }
                }

                // Planted feet (not in the air) stand on something.
                for (int s = 0; s < segments; s++)
                    foreach (object leg in (IList)SandboxSceneRig.Field(segmentArray[s], "Legs"))
                    {
                        if (!(bool)SandboxSceneRig.Field(leg, "Planted") || (bool)SandboxSceneRig.Field(leg, "Stepping")
                            || !(bool)SandboxSceneRig.Field(leg, "Started"))
                            continue;
                        plantedSeen++;
                        var foot = (Vector3)SandboxSceneRig.Field(leg, "Foot");
                        if (Physics.CheckSphere(foot, FOOT_ON_SURFACE, ~0, QueryTriggerInteraction.Ignore))
                            continue;
                        float off = Physics.Raycast(foot + Vector3.up * 2f, Vector3.down, out RaycastHit below, 10f, ~0,
                            QueryTriggerInteraction.Ignore) ? Vector3.Distance(below.point, foot) : float.PositiveInfinity;
                        if (off > worstFoot)
                        {
                            worstFoot = off;
                            worstFootAt = $"segment {s} foot {foot}, {off:0.00} m over the ground under it, at {t:0.00} s";
                        }
                    }
            }

            float moved = Vector3.Distance(start, head.position);
            Debug.Log($"[SandboxCentipedeTest] head moved {moved:0.0} m in {t:0.0} s ({frames} frames); worst link over " +
                      $"{worstLink:0.00} m ({worstLinkAt}); planted feet seen {plantedSeen}, worst off {worstFoot:0.00} m ({worstFootAt})");
            Assert.That(moved, Is.GreaterThan(3f), "the head walked more than 3 m in 3 s");
            Assert.That(worstLink, Is.LessThanOrEqualTo(0f), $"the chain held: {worstLinkAt}");
            Assert.That(plantedSeen, Is.GreaterThan(0), "planted feet to look at");
            Assert.That(worstFoot, Is.LessThanOrEqualTo(0f), $"every planted foot on a surface within {FOOT_ON_SURFACE} m: {worstFootAt}");

            // KillAll removes it.
            CentipedeBoss.KillAll();
            yield return null;
            yield return null;
            Assert.AreEqual(0, CentipedeBoss.Alive, "no centipede left");
            Assert.IsTrue(boss == null, "its object destroyed");
            _spawned = null;
        }
    }
}
