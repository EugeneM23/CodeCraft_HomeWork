using System.Collections;
using Game.AIKit.Adapters;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests
{
    /// <summary>
    /// The spider boss's hair (SpiderBoss): hair on the legs only - 6 legs × LEG_HAIRS hairs under LegHairs, none on the
    /// body (BODY_HAIRS 0); after a few seconds of walking every leg hair is still on its own leg (its pivot within 1.5 m
    /// of the leg's hip→knee→ankle bones).
    /// </summary>
    public sealed class SandboxSpiderHairTest
    {
        private const float ON_LEG = 1.5f;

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
        public IEnumerator SpawnedSpider_HasHairOnTheLegsOnly_AndItStaysOnTheLegsWhileWalking()
        {
            yield return SandboxSceneRig.Load();
            SpiderBoss.KillAll();
            yield return null;

            SpiderBoss spider = EnemyTankSpawner.Active.SpawnSpider();
            Assert.That(spider, Is.Not.Null, "SpawnSpider found ground round the player");
            _spawned = spider.gameObject;

            int legHairs = SandboxSceneRig.Const<int>(typeof(SpiderBoss), "LEG_HAIRS");
            int bodyHairs = SandboxSceneRig.Const<int>(typeof(SpiderBoss), "BODY_HAIRS");
            Assert.AreEqual(0, bodyHairs, "BODY_HAIRS is 0: no hair on the body");

            var legs = (IList)SandboxSceneRig.Field(spider, "_legs");
            Assert.AreEqual(6, legs.Count, "six legs");

            Transform legHairRoot = spider.transform.Find("LegHairs");
            Assert.That(legHairRoot, Is.Not.Null, "the LegHairs root");
            Assert.AreEqual(6 * legHairs, legHairRoot.childCount, "6 legs × LEG_HAIRS hairs");

            Transform body = spider.transform.Find("Body");
            Assert.That(body, Is.Not.Null, "the body's cubes");
            int onBody = 0;
            foreach (Transform t in body.GetComponentsInChildren<Transform>(true))
                if (t.name == "Hair")
                    onBody++;
            Assert.AreEqual(0, onBody, "no hair on the body");

            var hairs = (IList)SandboxSceneRig.Field(spider, "_hairs");
            Assert.AreEqual(6 * legHairs, hairs.Count, "every hair is a leg hair");

            // A few seconds of walking.
            Vector3 start = spider.transform.position;
            yield return SandboxSceneRig.Wait(3f, "the spider walking");
            float moved = Vector3.Distance(start, spider.transform.position);

            float worst = 0f;
            string worstAt = "";
            for (int round = 0; round < 3; round++)
            {
                if (round > 0)
                    yield return SandboxSceneRig.Wait(0.5f, "the spider walking on");
                foreach (object hair in hairs)
                {
                    int leg = (int)SandboxSceneRig.Field(hair, "Leg");
                    Assert.That(leg, Is.InRange(0, 5), "a leg hair's leg");
                    var pivot = (Transform)SandboxSceneRig.Field(hair, "Pivot");
                    object l = legs[leg];
                    var hip = (Vector3)SandboxSceneRig.Field(l, "HipAt");
                    var knee = (Vector3)SandboxSceneRig.Field(l, "KneeAt");
                    var ankle = (Vector3)SandboxSceneRig.Field(l, "AnkleAt");
                    float d = Mathf.Min(ToSegment(pivot.position, hip, knee), ToSegment(pivot.position, knee, ankle));
                    if (d > worst)
                    {
                        worst = d;
                        worstAt = $"leg {leg}, hair at {pivot.position}, {d:0.00} m off its bones";
                    }
                }
            }

            Debug.Log($"[SandboxSpiderHairTest] moved {moved:0.0} m; worst hair {worst:0.00} m ({worstAt})");
            Assert.That(moved, Is.GreaterThan(0.5f), "the spider walked");
            Assert.That(worst, Is.LessThanOrEqualTo(ON_LEG), $"the leg hairs stay on their legs: {worstAt}");

            SpiderBoss.KillAll();
            yield return null;
            Assert.AreEqual(0, SpiderBoss.Alive, "KillAll removed it");
            _spawned = null;
        }

        private static float ToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float k = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector3.Distance(p, a + ab * k);
        }
    }
}
