using System.Collections;
using System.IO;
using System.Text;
using Game.AIKit.Adapters;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests
{
    /// <summary>
    /// The spider boss's walk (the user: the legs tangle and twitch). It walks for a few seconds at a fixed 60 fps while
    /// every frame's hips, knees, ankles and feet are recorded: the legs on each side keep their order front to back (no
    /// foot or knee passes its neighbour's), neighbouring legs' bones never touch, no foot or knee pops (the change of
    /// its per-frame motion from one frame to the next stays small) and a planted foot never slides.
    /// <para>On open flat ground, turning right round halfway: all of it. Up a house (climbing): no touching, no pops and no
    /// knee flipping over. Shots go to Logs/spider-shots, the frames to Logs/spider-gait-*.csv.</para>
    /// </summary>
    public sealed class SandboxSpiderGaitTest
    {
        private const int FPS = 60;
        private const float WARM_UP = 1.5f;   // s before recording
        private const float RECORD = 8f;      // s recorded
        private const float POP = 0.12f;      // m: a frame's change of a joint's per-frame motion past this is a pop
        private const float TOUCH = 0.16f;    // m: neighbouring legs' bones closer than this touch (they are 0.06-0.15 thick)
        private const int SHOT_WIDTH = 1600, SHOT_HEIGHT = 900;

        // Each side's legs front to back (SpiderBoss._legs: L1 R1 L2 R2 L3 R3 L4 R4).
        private static readonly int[][] SIDES = { new[] { 0, 2, 4, 6 }, new[] { 1, 3, 5, 7 } };

        private GameObject _spawned;

        private sealed class Gait
        {
            public float Moved, FootPop, KneePop, Slip, Closest = float.MaxValue;
            public int Crossings, Frames;
            public string FootPopAt = "", KneePopAt = "", SlipAt = "", ClosestAt = "", CrossAt = "";

            public override string ToString() =>
                $"{Frames} frames, moved {Moved:0.0} m; order broken {Crossings} times ({CrossAt}); closest neighbours {Closest:0.000} m "
                + $"({ClosestAt}); worst foot pop {FootPop:0.000} m ({FootPopAt}); worst knee pop {KneePop:0.000} m ({KneePopAt}); "
                + $"planted foot slip {Slip:0.000} m ({SlipAt})";
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.captureFramerate = 0;
            if (_spawned != null)
                Object.Destroy(_spawned);
            _spawned = null;
            SandboxSceneRig.CleanUp();
            yield return null;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator OnFlatGround_TurningRound_LegsKeepTheirOrder_DoNotTouch_AndDoNotPop()
        {
            yield return SandboxSceneRig.Load();
            SpiderBoss.KillAll();
            yield return null;

            Random.InitState(3);
            Assert.IsTrue(OpenGround(SandboxSceneRig.TankTransform.position, out Vector3 at, out Vector3 along), "open flat ground near the tank");
            SpiderBoss spider = SpiderBoss.Spawn(at, along);
            _spawned = spider.gameObject;
            FieldSet(spider, "_goal", at + along * 60f);

            var gait = new Gait();
            yield return Record(spider, "flat", true, gait);
            Debug.Log($"[SpiderGait] flat: {gait}");

            Assert.That(gait.Moved, Is.GreaterThan(3f), "the spider walked");
            Assert.AreEqual(0, gait.Crossings, "legs out of their order: " + gait.CrossAt);
            Assert.That(gait.Closest, Is.GreaterThan(TOUCH), "neighbouring legs touch: " + gait.ClosestAt);
            Assert.That(gait.FootPop, Is.LessThan(POP), "a foot pops: " + gait.FootPopAt);
            Assert.That(gait.KneePop, Is.LessThan(POP), "a knee pops: " + gait.KneePopAt);
            Assert.That(gait.Slip, Is.LessThan(0.01f), "a planted foot slides: " + gait.SlipAt);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator UpAHouse_LegsDoNotTouch_NoPopsAndNoKneeFlips()
        {
            yield return SandboxSceneRig.Load();
            SpiderBoss.KillAll();
            yield return null;

            Random.InitState(7);
            Assert.IsTrue(HouseWall(SandboxSceneRig.TankTransform.position, out Vector3 at, out Vector3 facing, out Vector3 beyond),
                "a house wall near the tank");
            SpiderBoss spider = SpiderBoss.Spawn(at, facing);
            _spawned = spider.gameObject;
            FieldSet(spider, "_goal", beyond);

            var gait = new Gait();
            float startY = spider.transform.position.y;
            float highest = startY;
            yield return Record(spider, "climb", false, gait, s => highest = Mathf.Max(highest, s.transform.position.y));
            Debug.Log($"[SpiderGait] climb: {gait}; climbed {highest - startY:0.0} m");

            Assert.That(highest - startY, Is.GreaterThan(1.5f), "it went up the house");
            Assert.That(gait.Closest, Is.GreaterThan(TOUCH), "neighbouring legs touch: " + gait.ClosestAt);
            // Going over an edge the body tilts fast: a foot may brush past its neighbour's bearing for a frame or two.
            Assert.That(gait.Crossings, Is.LessThan(20), "legs out of their order: " + gait.CrossAt);
            Assert.That(gait.FootPop, Is.LessThan(POP * 2f), "a foot pops: " + gait.FootPopAt);
            Assert.That(gait.KneePop, Is.LessThan(POP * 2f), "a knee pops (flips over): " + gait.KneePopAt);
            Assert.That(gait.Slip, Is.LessThan(0.01f), "a planted foot slides: " + gait.SlipAt);
        }

        // A broad house wall 8-30 m off the tank, seen at 2 m up: a spot on the ground 6 m out from it, facing it, and a
        // goal 15 m behind it (over the house).
        private static bool HouseWall(Vector3 near, out Vector3 at, out Vector3 facing, out Vector3 beyond)
        {
            float best = float.MaxValue;
            at = facing = beyond = default;
            for (int k = 0; k < 24; k++)
            {
                Vector3 dir = Quaternion.Euler(0f, k * 15f, 0f) * Vector3.forward;
                Vector3 from = SandboxSceneRig.Ground(near) + Vector3.up * 2f;
                if (!Physics.Raycast(from, dir, out RaycastHit hit, 30f, ~0, QueryTriggerInteraction.Ignore) || hit.distance < 8f
                    || Mathf.Abs(hit.normal.y) > 0.2f || hit.rigidbody != null && !hit.rigidbody.isKinematic)
                    continue;
                Vector3 normal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, normal);
                // Broad and tall: the wall is there a metre and a half either side and 4 m up.
                bool broad = true;
                foreach (Vector3 probe in new[] { side * 1.5f, -side * 1.5f, Vector3.up * 2f })
                    broad &= Physics.Raycast(hit.point + normal * 1f + probe, -normal, 1.6f, ~0, QueryTriggerInteraction.Ignore);
                if (!broad || hit.distance >= best)
                    continue;
                best = hit.distance;
                at = SandboxSceneRig.Ground(hit.point + normal * 6f);
                facing = -normal;
                beyond = hit.point - normal * 15f;
            }
            return best < float.MaxValue;
        }

        // Open flat ground: a spot 6-34 m off the tank with 22 m of level, clear ground ahead of it and 5 m either side.
        private static bool OpenGround(Vector3 near, out Vector3 at, out Vector3 along)
        {
            for (int ring = 6; ring <= 34; ring += 4)
            for (int k = 0; k < 16; k++)
            {
                along = Quaternion.Euler(0f, k * 22.5f, 0f) * Vector3.forward;
                at = SandboxSceneRig.Ground(near + along * ring);
                Vector3 right = Vector3.Cross(Vector3.up, along);
                bool level = true;
                for (int s = -4; s <= 22 && level; s += 2)
                for (int w = -5; w <= 5 && level; w += 5)
                {
                    Vector3 p = at + along * s + right * w;
                    level = p.x > SpiderBoss.MapMin.x && p.x < SpiderBoss.MapMax.x && p.z > SpiderBoss.MapMin.y && p.z < SpiderBoss.MapMax.y
                            && Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out RaycastHit hit, 60f, ~0, QueryTriggerInteraction.Ignore)
                            && Mathf.Abs(hit.point.y - at.y) < 0.45f;
                }
                if (level)
                    return true;
            }
            at = along = default;
            return false;
        }

        private static IEnumerator Record(SpiderBoss spider, string name, bool turnRound, Gait g, System.Action<SpiderBoss> each = null)
        {
            var legs = (IList)SandboxSceneRig.Field(spider, "_legs");
            Assert.AreEqual(8, legs.Count, "eight legs");
            Time.captureFramerate = FPS;
            yield return SandboxSceneRig.Wait(WARM_UP, "the spider getting going");

            int n = legs.Count;
            var prevFoot = new Vector3[n];
            var prevKnee = new Vector3[n];
            var moveFoot = new Vector3[n];
            var moveKnee = new Vector3[n];
            var wasPlanted = new bool[n];
            var segments = new Vector3[n][];
            Vector3 start = spider.transform.position;
            bool turned = false;
            int shot = 0;
            var csv = new StringBuilder("frame,leg,planted,stepping,hx,hy,hz,kx,ky,kz,ax,ay,az,fx,fy,fz,px,py,pz,upy\n");

            for (int frame = 0; frame < RECORD * FPS; frame++)
            {
                yield return null;
                SandboxSceneRig.TendSkills();
                each?.Invoke(spider);
                Transform root = spider.transform;
                Vector3 up = spider.Up;

                // Halfway: a goal behind it, the sharpest turn it makes.
                if (turnRound && !turned && frame >= RECORD * FPS / 2)
                {
                    turned = true;
                    FieldSet(spider, "_goal", root.position - root.forward * 40f + root.right * 4f);
                }

                for (int i = 0; i < n; i++)
                {
                    object leg = legs[i];
                    var foot = (Vector3)SandboxSceneRig.Field(leg, "Foot");
                    var knee = (Vector3)SandboxSceneRig.Field(leg, "KneeAt");
                    var hip = (Vector3)SandboxSceneRig.Field(leg, "HipAt");
                    var ankle = (Vector3)SandboxSceneRig.Field(leg, "AnkleAt");
                    bool planted = (bool)SandboxSceneRig.Field(leg, "Planted");
                    segments[i] = new[] { hip, knee, ankle, foot };
                    Vector3 lf = root.InverseTransformPoint(foot), lk = root.InverseTransformPoint(knee), lh = root.InverseTransformPoint(hip), la = root.InverseTransformPoint(ankle);
                    csv.AppendLine($"{frame},{i},{(planted ? 1 : 0)},{((bool)SandboxSceneRig.Field(leg, "Stepping") ? 1 : 0)},{lh.x:0.00},{lh.y:0.00},{lh.z:0.00},{lk.x:0.00},{lk.y:0.00},{lk.z:0.00},{la.x:0.00},{la.y:0.00},{la.z:0.00},{lf.x:0.00},{lf.y:0.00},{lf.z:0.00},{root.position.x:0.00},{root.position.y:0.00},{root.position.z:0.00},{up.y:0.00},{root.eulerAngles.y:0.0},{spider.Goal.x:0.0},{spider.Goal.z:0.0}");

                    if (frame > 0)
                    {
                        Vector3 mf = foot - prevFoot[i], mk = knee - prevKnee[i];
                        if (frame > 1)
                        {
                            float pf = (mf - moveFoot[i]).magnitude, pk = (mk - moveKnee[i]).magnitude;
                            if (pf > g.FootPop)
                            {
                                g.FootPop = pf;
                                g.FootPopAt = $"leg {i} frame {frame}: {pf:0.000} m";
                            }
                            if (pk > g.KneePop)
                            {
                                g.KneePop = pk;
                                g.KneePopAt = $"leg {i} frame {frame}: {pk:0.000} m";
                            }
                        }
                        // A planted foot stays put.
                        if (planted && wasPlanted[i] && mf.magnitude > g.Slip)
                        {
                            g.Slip = mf.magnitude;
                            g.SlipAt = $"leg {i} frame {frame}: {mf.magnitude:0.000} m";
                        }
                        moveFoot[i] = mf;
                        moveKnee[i] = mk;
                    }
                    prevFoot[i] = foot;
                    prevKnee[i] = knee;
                    wasPlanted[i] = planted;
                }

                // Order front to back on each side: bearings from the hip on the body's plane, the feet's and the knees'
                // (a knee straight over its hip has no bearing to speak of: those are left out).
                foreach (int[] side in SIDES)
                {
                    for (int k = 0; k + 1 < side.Length; k++)
                    {
                        int a = side[k], b = side[k + 1];
                        for (int joint = 1; joint <= 3; joint += 2) // the knee, the foot
                        {
                            if (Flat(up, segments[a][joint] - segments[a][0]) < 0.5f || Flat(up, segments[b][joint] - segments[b][0]) < 0.5f)
                                continue;
                            float ba = Bearing(root, up, segments[a][0], segments[a][joint]);
                            float bb = Bearing(root, up, segments[b][0], segments[b][joint]);
                            if (ba <= bb)
                            {
                                g.Crossings++;
                                if (g.CrossAt.Length == 0)
                                    g.CrossAt = $"legs {a}/{b} {(joint == 1 ? "knees" : "feet")} frame {frame}: {ba:0} vs {bb:0} deg";
                            }
                        }

                        // The bones of neighbours, hip to claw, never closer than TOUCH (the first 0.4 m at the hips aside).
                        for (int sa = 0; sa < 3; sa++)
                        for (int sb = 0; sb < 3; sb++)
                        {
                            Vector3 a0 = segments[a][sa], a1 = segments[a][sa + 1], b0 = segments[b][sb], b1 = segments[b][sb + 1];
                            if (sa == 0)
                                a0 = Vector3.MoveTowards(a0, a1, 0.4f);
                            if (sb == 0)
                                b0 = Vector3.MoveTowards(b0, b1, 0.4f);
                            float d = SegmentDistance(a0, a1, b0, b1);
                            if (d < g.Closest)
                            {
                                g.Closest = d;
                                g.ClosestAt = $"legs {a}/{b} bones {sa}/{sb} frame {frame}: {d:0.000} m";
                            }
                        }
                    }
                }
                g.Frames++;

                if (frame % (FPS * 2) == FPS)
                {
                    Vector3 p = root.position;
                    Vector3 side = root.right * (shot % 2 == 0 ? 1f : -1f);
                    Shot($"{name}-{shot}", p + side * 9f + root.forward * 3f + up * 5f, p);
                    Shot($"{name}-{shot}-top", p + up * 13f - root.forward * 2f, p);
                    shot++;
                }
            }

            File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", $"spider-gait-{name}.csv")), csv.ToString());
            g.Moved = Vector3.Distance(start, spider.transform.position);
        }

        private static float Flat(Vector3 up, Vector3 v) => Vector3.ProjectOnPlane(v, up).magnitude;

        // Degrees from the body's right/left towards its front, of hip → joint on the body's plane (front legs the most).
        private static float Bearing(Transform root, Vector3 up, Vector3 hip, Vector3 joint)
        {
            Vector3 d = Vector3.ProjectOnPlane(joint - hip, up);
            float across = Mathf.Abs(Vector3.Dot(d, root.right));
            float along = Vector3.Dot(d, root.forward);
            return Mathf.Atan2(along, across) * Mathf.Rad2Deg;
        }

        private static float SegmentDistance(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
        {
            Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
            float s, t;
            if (a <= 1e-8f && e <= 1e-8f)
                return r.magnitude;
            if (a <= 1e-8f)
            {
                s = 0f;
                t = Mathf.Clamp01(f / e);
            }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= 1e-8f)
                {
                    t = 0f;
                    s = Mathf.Clamp01(-c / a);
                }
                else
                {
                    float b = Vector3.Dot(d1, d2), denom = a * e - b * b;
                    s = denom > 1e-8f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0f)
                    {
                        t = 0f;
                        s = Mathf.Clamp01(-c / a);
                    }
                    else if (t > 1f)
                    {
                        t = 1f;
                        s = Mathf.Clamp01((b - c) / a);
                    }
                }
            }
            return ((p1 + d1 * s) - (p2 + d2 * t)).magnitude;
        }

        private static void FieldSet(object owner, string name, object value)
        {
            var field = owner.GetType().GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.IsNotNull(field, $"{owner.GetType().Name}.{name} (renamed?)");
            field.SetValue(owner, value);
        }

        // Camera.main from `from` at `at` into Logs/spider-shots/<name>.png; put back right after. A failed shot only logs.
        private static void Shot(string name, Vector3 from, Vector3 at)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                Debug.LogWarning($"[SpiderGait] no Camera.main for the shot {name}");
                return;
            }
            Transform camTransform = cam.transform;
            camTransform.GetPositionAndRotation(out Vector3 oldPosition, out Quaternion oldRotation);
            var rt = new RenderTexture(SHOT_WIDTH, SHOT_HEIGHT, 24);
            RenderTexture oldTarget = cam.targetTexture;
            RenderTexture oldActive = RenderTexture.active;
            Texture2D texture = null;
            try
            {
                camTransform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from, Vector3.up));
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                texture = new Texture2D(SHOT_WIDTH, SHOT_HEIGHT, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0, 0, SHOT_WIDTH, SHOT_HEIGHT), 0, 0);
                texture.Apply();
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "spider-shots"));
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, name + ".png");
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Debug.Log($"[SpiderGait] shot {path}");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[SpiderGait] shot {name} failed: {e.Message}");
            }
            finally
            {
                camTransform.SetPositionAndRotation(oldPosition, oldRotation);
                cam.targetTexture = oldTarget;
                RenderTexture.active = oldActive;
                rt.Release();
                Object.Destroy(rt);
                if (texture != null)
                    Object.Destroy(texture);
            }
        }
    }
}
