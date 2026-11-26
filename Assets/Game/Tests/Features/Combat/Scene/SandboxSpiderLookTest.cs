using System.Collections;
using Atomic.Entities;
using Game.AIKit.Adapters;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests
{
    /// <summary>
    /// The spider boss as a karakurt (SpiderBoss, the user): eight legs, no hair anywhere; a voxel abdomen with red spots
    /// and a cephalothorax with fangs and eyes; after a few seconds of walking every planted foot is within its leg's reach
    /// of its hip (the long legs stay on the spider).
    /// </summary>
    public sealed class SandboxSpiderLookTest
    {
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
        public IEnumerator SpawnedSpider_IsAKarakurt_EightLegsNoHair_AndItsFeetStayInReachWhileWalking()
        {
            yield return SandboxSceneRig.Load();
            SpiderBoss.KillAll();
            yield return null;

            MonoEntity spider = SandboxSceneRig.Spawner.SpawnSpider();
            Assert.That(spider, Is.Not.Null, "SpawnSpider found ground round the player");
            _spawned = spider.gameObject;

            var legs = (IList)spider.GetSpiderLegs();
            Assert.AreEqual(8, legs.Count, "eight legs");

            int hairs = 0;
            foreach (Transform t in spider.GetComponentsInChildren<Transform>(true))
                if (t.name == "Hair" || t.name == "LegHairs")
                    hairs++;
            Assert.AreEqual(0, hairs, "no hair");

            Transform body = spider.transform.Find("Body");
            Assert.That(body, Is.Not.Null, "the body");
            foreach (string part in new[] { "Abdomen", "Cephalothorax", "FangL", "FangR" })
            {
                Transform t = body.Find(part);
                Assert.That(t, Is.Not.Null, part);
                Mesh mesh = t.GetComponentInChildren<MeshFilter>().sharedMesh; // a fang hangs from its pivot
                Assert.Greater(mesh.vertexCount, 0, part + " is built");
            }

            // Red spots on the abdomen: some of its vertices are red.
            Color32[] colours = body.Find("Abdomen").GetComponent<MeshFilter>().sharedMesh.colors32;
            int red = 0;
            foreach (Color32 c in colours)
                if (c.r > 150 && c.g < 60)
                    red++;
            Assert.Greater(red, colours.Length / 50, "the red spots");
            int eyes = 0;
            foreach (Transform t in body)
                if (t.name == "Eye")
                    eyes++;
            Assert.AreEqual(8, eyes, "eight eyes");

            // A few seconds of walking: every planted foot within its leg's reach of its hip.
            Vector3 start = spider.transform.position;
            float worst = 0f;
            string worstAt = "";
            for (int round = 0; round < 4; round++)
            {
                yield return SandboxSceneRig.Wait(round == 0 ? 3f : 0.5f, "the spider walking");
                for (int i = 0; i < legs.Count; i++)
                {
                    object leg = legs[i];
                    if (!(bool)SandboxSceneRig.Field(leg, "Planted"))
                        continue;
                    var foot = (Vector3)SandboxSceneRig.Field(leg, "Foot");
                    var hip = (Vector3)SandboxSceneRig.Field(leg, "HipAt");
                    float reach = (float)leg.GetType().GetProperty("Reach").GetValue(leg);
                    float over = Vector3.Distance(foot, hip) - reach;
                    if (over > worst)
                    {
                        worst = over;
                        worstAt = $"leg {i}: {over:0.00} m past its reach";
                    }
                }
            }
            float moved = Vector3.Distance(start, spider.transform.position);
            Debug.Log($"[SandboxSpiderLookTest] moved {moved:0.0} m; worst foot {worst:0.00} m past reach ({worstAt})");
            Assert.That(moved, Is.GreaterThan(0.5f), "the spider walked");
            // The claw (0.5 m) and a step's lag on top of the femur and tibia.
            Assert.That(worst, Is.LessThanOrEqualTo(1.2f), worstAt);

            SpiderBoss.KillAll();
            yield return null;
            Assert.AreEqual(0, SpiderBoss.Alive, "KillAll removed it");
            _spawned = null;
        }
    }
}
