using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>A tank's lamps: where they sit, the brake lights, brightness, the searchlight's roof and aim.</summary>
    public sealed class TankLampsUseCaseTests
    {
        private readonly List<GameObject> _objects = new();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _objects)
                if (go != null)
                    Object.DestroyImmediate(go);
            _objects.Clear();
        }

        private GameObject Make(string name)
        {
            var go = new GameObject(name);
            _objects.Add(go);
            return go;
        }

        [Test]
        public void MeasureHull_WithoutABox_TakesTheDefaultHull()
        {
            TankLampsUseCase.Hull hull = TankLampsUseCase.MeasureHull(new BoxCollider[0]);
            Assert.AreEqual(new Vector3(0f, 1f, 0f), hull.Center);
            Assert.AreEqual(new Vector3(1.6f, 0.6f, 3f), hull.Half);
            Assert.AreEqual(1.21f, hull.LampY, 1e-5f);
            Assert.AreEqual(1.152f, hull.LampX, 1e-5f);
        }

        [Test]
        public void MeasureHull_TakesTheBiggestSolidBox_NotATrigger()
        {
            GameObject tank = Make("Tank");
            BoxCollider trigger = tank.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(10f, 10f, 10f);
            BoxCollider small = tank.AddComponent<BoxCollider>();
            small.size = new Vector3(1f, 1f, 1f);
            BoxCollider body = tank.AddComponent<BoxCollider>();
            body.size = new Vector3(2f, 1f, 4f);
            body.center = new Vector3(0f, 0.5f, 0f);

            TankLampsUseCase.Hull hull = TankLampsUseCase.MeasureHull(tank.GetComponents<BoxCollider>());

            Assert.AreEqual(new Vector3(1f, 0.5f, 2f), hull.Half);
            Assert.AreEqual(0.675f, hull.LampY, 1e-5f);
            Assert.AreEqual(0.72f, hull.LampX, 1e-5f);
        }

        [Test]
        public void LampSpots_OnTheFrontAndBack_OnTheirSide()
        {
            TankLampsUseCase.Hull hull = TankLampsUseCase.MeasureHull(new BoxCollider[0]);
            Vector3 head = TankLampsUseCase.HeadLampSpot(hull, 1f);
            Vector3 tail = TankLampsUseCase.TailLampSpot(hull, -1f);
            Assert.AreEqual(1.152f, head.x, 1e-5f);
            Assert.AreEqual(1.21f, head.y, 1e-5f);
            Assert.AreEqual(3.12f, head.z, 1e-5f);
            Assert.AreEqual(-1.152f, tail.x, 1e-5f);
            Assert.AreEqual(-3.12f, tail.z, 1e-5f);
        }

        [Test]
        public void ForwardSpeed_ZeroWithoutABody()
        {
            Assert.AreEqual(0f, TankLampsUseCase.ForwardSpeed(null, Vector3.forward));
        }

        [Test]
        public void StepBrakes_OnBackingOrSlowing_OffAtASteadySpeed()
        {
            float last = 0f, braking = 0f;
            TankLampsUseCase.StepBrakes(-1f, 0.1f, ref last, ref braking);
            Assert.AreEqual(-1f, last);
            Assert.AreEqual(0.8f, braking, 1e-5f, "backing: eased in at 8 a second");

            last = 5f;
            TankLampsUseCase.StepBrakes(5f, 0.1f, ref last, ref braking);
            Assert.AreEqual(0f, braking, 1e-5f, "steady: eased out");

            last = 6f;
            TankLampsUseCase.StepBrakes(5f, 0.1f, ref last, ref braking);
            Assert.AreEqual(0.8f, braking, 1e-5f, "slowing by 1 in 0.1 s");
        }

        [Test]
        public void ComputeLevels_ByBrakingAndPower()
        {
            TankLampsUseCase.Levels levels = TankLampsUseCase.ComputeLevels(0.5f, 1f);
            Assert.AreEqual(3.6f, levels.Brake, 1e-5f);
            Assert.AreEqual(4.25f, levels.BrakeGlow.r, 1e-5f);
            Assert.AreEqual(12f, levels.Head, 1e-5f);
            Assert.AreEqual(6f, levels.HeadGlow.r, 1e-5f);
            Assert.AreEqual(160f, levels.Search, 1e-5f);

            TankLampsUseCase.Levels dark = TankLampsUseCase.ComputeLevels(1f, 0f);
            Assert.AreEqual(0f, dark.Brake);
            Assert.AreEqual(0f, dark.Head);
            Assert.AreEqual(0f, dark.Search);
        }

        [Test]
        public void MeasureRoof_TopOfTheDrawnParts_NotTheLamps()
        {
            GameObject turret = Make("Turret");
            GameObject lamps = Make("Lamps");
            lamps.transform.SetParent(turret.transform, false);
            Assert.AreEqual(2.2f, TankLampsUseCase.MeasureRoof(turret.transform, lamps.transform, null, 1f), 1e-5f, "nothing drawn");

            GameObject armour = GameObject.CreatePrimitive(PrimitiveType.Cube);
            armour.transform.SetParent(turret.transform, false);
            armour.transform.position = new Vector3(0f, 3f, 0f);
            GameObject lamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lamp.transform.SetParent(lamps.transform, false);
            lamp.transform.position = new Vector3(0f, 10f, 0f);

            Assert.AreEqual(2.68f, TankLampsUseCase.MeasureRoof(turret.transform, lamps.transform, null, 1f), 1e-4f);
        }

        [Test]
        public void RoofLocalY_InTheMountsSpace()
        {
            GameObject mount = Make("Mount");
            mount.transform.position = new Vector3(4f, 1f, 2f);
            Assert.AreEqual(2f, TankLampsUseCase.RoofLocalY(mount.transform, 3f), 1e-5f);
            mount.transform.localScale = new Vector3(2f, 2f, 2f);
            Assert.AreEqual(1f, TankLampsUseCase.RoofLocalY(mount.transform, 3f), 1e-5f);
        }

        [Test]
        public void FlatForward_OnTheGround_OrTheFallback()
        {
            Assert.AreEqual(Vector3.right, TankLampsUseCase.FlatForward(Vector3.up, Vector3.right));
            Vector3 flat = TankLampsUseCase.FlatForward(new Vector3(3f, 5f, 4f), Vector3.right);
            Assert.AreEqual(0.6f, flat.x, 1e-5f);
            Assert.AreEqual(0f, flat.y);
            Assert.AreEqual(0.8f, flat.z, 1e-5f);
        }

        [Test]
        public void PickSpot_WithoutShotsOrCues_AheadOfTheGun()
        {
            Assume.That(!PlayerShots.TryRecent(3f, out _) && !SearchlightCues.TryCurrent(out _), "no shot or cue now");
            Vector3 spot = TankLampsUseCase.PickSpot(new Vector3(1f, 0f, 1f), Vector3.forward, 2f);
            Vector3 expected = TankLampsUseCase.JitterSpot(new Vector3(1f, 0f, 23f), 2f);
            Assert.AreEqual(expected.x, spot.x, 1e-5f);
            Assert.AreEqual(expected.z, spot.z, 1e-5f);
        }

        [Test]
        public void JitterSpot_WandersUpTo15mOnTheGround()
        {
            for (int i = 0; i < 20; i++)
            {
                Vector3 spot = TankLampsUseCase.JitterSpot(new Vector3(10f, 2f, -5f), i * 0.37f);
                Assert.AreEqual(2f, spot.y);
                Assert.That(spot.x, Is.InRange(8.4f, 11.6f));
                Assert.That(spot.z, Is.InRange(-6.6f, -3.4f));
            }
            Vector3 at = TankLampsUseCase.JitterSpot(Vector3.zero, 1f);
            Assert.AreEqual((Mathf.PerlinNoise(2f, 1.3f) - 0.5f) * 3f, at.x, 1e-5f);
            Assert.AreEqual((Mathf.PerlinNoise(2f, 8.1f) - 0.5f) * 3f, at.z, 1e-5f);
        }

        [Test]
        public void AimSearchlight_TurnsTowardsTheSpot()
        {
            Quaternion start = Quaternion.LookRotation(Vector3.right, Vector3.up);
            Assert.AreEqual(1f, Quaternion.Dot(start, TankLampsUseCase.AimSearchlight(start, Vector3.up, Vector3.zero, new Vector3(0f, 0f, 10f), 0f)), 1e-5f,
                "no time, no turn");
            Quaternion turned = TankLampsUseCase.AimSearchlight(start, Vector3.up, Vector3.zero, new Vector3(0f, 0f, 10f), 100f);
            Vector3 forward = turned * Vector3.forward;
            Assert.AreEqual(1f, forward.z, 1e-4f, "a long step: it looks at the spot");
        }
        [Test]
        public void IsPlayerBraking_StickBack_OrLetOffWhileRolling()
        {
            Assert.IsTrue(TankLampsUseCase.IsPlayerBraking(-0.5f, 0f));
            Assert.IsTrue(TankLampsUseCase.IsPlayerBraking(0f, 1f));
            Assert.IsFalse(TankLampsUseCase.IsPlayerBraking(0f, 0.5f));
            Assert.IsFalse(TankLampsUseCase.IsPlayerBraking(0.5f, 3f));
        }

        [Test]
        public void StepPlayerBraking_8PerSecond()
        {
            Assert.AreEqual(0.4f, TankLampsUseCase.StepPlayerBraking(0f, true, 0.05f), 1e-4f);
            Assert.AreEqual(0.6f, TankLampsUseCase.StepPlayerBraking(1f, false, 0.05f), 1e-4f);
            Assert.AreEqual(1f, TankLampsUseCase.StepPlayerBraking(0.9f, true, 0.05f), 1e-4f);
        }

        [Test]
        public void ShowHeadlights_AndShowBrakes_ScaleWithPower()
        {
            var head = new GameObject("Head").AddComponent<Light>();
            var brake = new GameObject("Brake").AddComponent<Light>();
            _objects.Add(head.gameObject);
            _objects.Add(brake.gameObject);
            Shader shader = Shader.Find("Hidden/InternalErrorShader");
            var glass = new List<Material> { new(shader), new(shader) };
            try
            {
                TankLampsUseCase.ShowHeadlights(new List<Light> { head, null }, glass, TankLampsUseCase.PLAYER_HEAD_INTENSITY, 0.5f);
                Assert.AreEqual(8f, head.intensity, 1e-4f);

                TankLampsUseCase.ShowBrakes(new List<Light> { brake, null }, glass, 0.5f, 0.5f);
                Assert.AreEqual(1.8f, brake.intensity, 1e-4f);
            }
            finally
            {
                foreach (Material m in glass)
                    Object.DestroyImmediate(m);
            }
        }

    }
}
