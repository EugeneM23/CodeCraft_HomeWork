using System.Collections;
using Game.AIKit.Adapters;
using Game.Voxels;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests
{
    /// <summary>
    /// The cockroach houses (HouseZombies.RoachHouses, SandboxHouseRoaches): some houses hold roaches; a few run about
    /// on their outside walls, on the bricks (within 0.5 m of the house's colliders while waiting or running); a blast on
    /// a roach house's wall starts a pour (SandboxHouseRoaches._pouring fills at once), the house stock drops
    /// (HouseZombies.TakeRoaches) and within 6 s the roach horde has more alive.
    /// </summary>
    public sealed class SandboxHouseRoachesTest
    {
        private const float ON_WALL = 0.5f;          // m: a crawling runner is this close to its house
        private const float ON_WALL_WORST = 0.75f;   // m: no sample of one further off than this
        private static readonly Collider[] Near = new Collider[32];
        private static readonly RaycastHit[] DepthHits = new RaycastHit[8];

        // What the runner's snap reads now at its band point: the depth to the real wall (NaN: nothing hit).
        private static float WallNow(object runner, object house, VoxelBody body)
        {
            var surface = (RoachHouseSurface)SandboxSceneRig.Field(house, "Surface");
            float u = (float)SandboxSceneRig.Field(runner, "U"), v = (float)SandboxSceneRig.Field(runner, "V");
            return RoachHouseUseCase.WallDepth(body, surface.Point(u, v), surface.Normal(u), float.NaN, DepthHits);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            SandboxSceneRig.CleanUp();
            yield return null;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator RoachHouses_HaveRunnersOnTheWalls_AndABlastPoursThemIntoTheSwarm()
        {
            // Which houses hold roaches, the runners on them and their every turn roll UnityEngine.Random
            // (HouseZombies, HouseRoachCrawlUseCase): seeded, the run is the same from one test run to the next.
            Random.InitState(20261126);
            yield return SandboxSceneRig.Load();
            HouseZombies houses = SandboxSceneRig.Horde.Houses;
            Assert.That(houses, Is.Not.Null, "the sandbox's house zombies");
            SandboxHouseRoaches runners = Object.FindFirstObjectByType<SandboxHouseRoaches>();
            Assert.That(runners, Is.Not.Null, "SandboxHorde.Create added SandboxHouseRoaches");
            Assert.That(SandboxRoaches.Active, Is.Not.Null, "the roach horde");

            // The houses are shared out on the first tick; the runners are put on them a second later.
            float t = 0f;
            float deadline = SandboxSceneRig.Deadline();
            while (t < 5f && ((bool)SandboxSceneRig.Field(runners, "_built") == false || RunnerList(runners).Count == 0))
            {
                SandboxSceneRig.Within(deadline, "the house roaches built");
                SandboxSceneRig.TendSkills();
                yield return null;
                t += Time.deltaTime;
            }

            Debug.Log($"[SandboxHouseRoachesTest] roach houses {houses.RoachHouses.Count}, runners {RunnerList(runners).Count}");
            if (houses.RoachHouses.Count == 0)
                Assert.Inconclusive("no house drew roaches this run (35 % a house, random)");
            Assert.That(RunnerList(runners).Count, Is.GreaterThanOrEqualTo(2 * houses.RoachHouses.Count),
                "2..4 runners on every roach house");

            // 1. On the walls: every waiting or running runner is on its house's bricks (a window's in and out is not).
            int samples = 0, close = 0;
            float worst = 0f;
            string worstAt = "";
            var far = new System.Collections.Generic.List<string>();
            for (int frame = 0; frame < 12; frame++)
            {
                yield return SandboxSceneRig.Wait(0.25f, "the runners crawling");
                foreach (object r in RunnerList(runners))
                {
                    string doing = SandboxSceneRig.Field(r, "Doing").ToString();
                    if (doing != "Wait" && doing != "Run")
                        continue;
                    var matrix = (Matrix4x4)SandboxSceneRig.Field(r, "Matrix");
                    object house = SandboxSceneRig.Field(r, "House");
                    var body = (VoxelBody)SandboxSceneRig.Field(house, "Body");
                    if (body == null)
                        continue;
                    Vector3 at = matrix.GetColumn(3);
                    float d = DistanceToBody(at, body);
                    if (d > ON_WALL && far.Count < 16)
                    {
                        var root = (Transform)SandboxSceneRig.Field(house, "Root");
                        int n = Physics.OverlapSphereNonAlloc(at, 1.5f, Near, ~0, QueryTriggerInteraction.Ignore);
                        var near = new System.Collections.Generic.List<string>();
                        for (int i = 0; i < n && near.Count < 4; i++)
                            if (Near[i] != null)
                                near.Add($"{Near[i].name}<{(Near[i].transform.parent != null ? Near[i].transform.parent.name : "")}>" +
                                         $"{(root != null && Near[i].transform.IsChildOf(root) ? "[house]" : "")}");
                        far.Add($"{doing} {d:0.00} m at {at} up {matrix.GetColumn(1)}, root {(root != null ? root.name : "-")}, " +
                                $"U {SandboxSceneRig.Field(r, "U")}, V {SandboxSceneRig.Field(r, "V")}, depth {SandboxSceneRig.Field(r, "Depth")}, " +
                                $"wall now {WallNow(r, house, body)}; within 1.5 m: {string.Join(", ", near)}");
                    }
                    samples++;
                    if (d <= ON_WALL)
                        close++;
                    if (d > worst)
                    {
                        worst = d;
                        worstAt = $"{doing} at {at}, house {body.name}";
                    }
                }
            }

            Debug.Log($"[SandboxHouseRoachesTest] on the wall {close}/{samples} samples within {ON_WALL} m, worst {worst:0.00} m ({worstAt})");
            foreach (string sample in far)
                Debug.Log("[SandboxHouseRoachesTest] off the wall: " + sample);
            Assert.That(samples, Is.GreaterThan(0), "runners waiting or running to look at");
            Assert.That(close, Is.GreaterThanOrEqualTo(Mathf.CeilToInt(samples * 0.95f)), $"runners on the bricks (worst {worstAt})");
            Assert.That(worst, Is.LessThanOrEqualTo(ON_WALL_WORST), $"no runner off in the air (worst {worstAt})");

            // 2. A blast on a roach house's wall: they pour out into the swarm.
            VoxelStructure target = houses.RoachHouses.Find(h => h != null && houses.HasStock(h.transform));
            Assert.That(target, Is.Not.Null, "a roach house with roaches left");
            VoxelBody targetBody = target.GetComponentInChildren<VoxelBody>();
            Assert.That(targetBody, Is.Not.Null, "the roach house's voxel body");
            Assert.IsTrue(TryFindWall(targetBody, out Vector3 wall, out Vector3 normal), "a wall of the roach house");

            HordeBehaviour swarm = SandboxRoaches.Active.Horde;
            swarm.KillAll();
            yield return SandboxSceneRig.Wait(0.5f, "the swarm emptied");
            int aliveBefore = swarm.AliveCount;
            int stockBefore = houses.ZombiesLeft;
            var pouring = (IList)SandboxSceneRig.Field(runners, "_pouring");
            int pouringBefore = pouring.Count;

            int carved = VoxelDamage.Blast(wall - normal * 0.3f, 1.2f, 6f, null, false);
            Debug.Log($"[SandboxHouseRoachesTest] blast at {wall} on {target.name}: {carved} voxels, pouring {pouringBefore} -> {pouring.Count}, " +
                      $"stock {stockBefore} -> {houses.ZombiesLeft}");
            Assert.That(carved, Is.GreaterThan(0), "the blast broke the wall");
            Assert.That(pouring.Count, Is.GreaterThan(pouringBefore), "a pour started (SandboxHouseRoaches._pouring)");
            Assert.That(houses.ZombiesLeft, Is.LessThan(stockBefore), "the house stock dropped (HouseZombies.TakeRoaches)");

            t = 0f;
            int maxAlive = aliveBefore;
            deadline = SandboxSceneRig.Deadline();
            while (t < 6f && maxAlive <= aliveBefore)
            {
                SandboxSceneRig.Within(deadline, "the pour reaching the ground");
                SandboxSceneRig.TendSkills();
                yield return null;
                t += Time.deltaTime;
                maxAlive = Mathf.Max(maxAlive, swarm.AliveCount);
            }

            Debug.Log($"[SandboxHouseRoachesTest] swarm alive {aliveBefore} -> {maxAlive} after {t:0.0} s");
            Assert.That(maxAlive, Is.GreaterThan(aliveBefore), "the poured roaches joined the swarm within 6 s");
        }

        private static IList RunnerList(SandboxHouseRoaches runners) => (IList)SandboxSceneRig.Field(runners, "_runners");

        /// <summary>How far <paramref name="at"/> is from the body's colliders (to 2 m; further — 2 m and more).</summary>
        private static float DistanceToBody(Vector3 at, VoxelBody body)
        {
            // Whole steps of 5 cm: adding 0.05f fifteen times gives 0.750000119, past ON_WALL_WORST for a runner 75 cm off.
            for (int step = 1; step <= 40; step++)
            {
                float r = step / 20f;
                int n = Physics.OverlapSphereNonAlloc(at, r, Near, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                    if (Near[i] != null && Near[i].transform.IsChildOf(body.transform))
                        return r;
            }

            return float.PositiveInfinity;
        }

        /// <summary>The house's outer wall 1.5 m over its foot: a ray in from outside each side, the first that hits it.</summary>
        private static bool TryFindWall(VoxelBody body, out Vector3 point, out Vector3 normal)
        {
            Bounds b = body.WorldBounds;
            Vector3[] sides = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
            foreach (Vector3 side in sides)
            {
                float reach = Mathf.Abs(Vector3.Dot(b.extents, side)) + 4f;
                Vector3 from = new Vector3(b.center.x, b.min.y + 1.5f, b.center.z) + side * reach;
                float best = float.MaxValue;
                point = default;
                foreach (RaycastHit hit in Physics.RaycastAll(from, -side, reach, ~0, QueryTriggerInteraction.Ignore))
                    if (hit.collider.transform.IsChildOf(body.transform) && hit.distance < best)
                    {
                        best = hit.distance;
                        point = hit.point;
                    }

                if (best < float.MaxValue)
                {
                    normal = side;
                    return true;
                }
            }

            point = default;
            normal = Vector3.up;
            return false;
        }
    }
}
