using NUnit.Framework;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary><see cref="SpiderPilotUseCase"/>: the player driving a spider - the choice, the keys, the camera, the readout.</summary>
    public sealed class SpiderPilotUseCaseTests
    {
        private SpiderTestRig _rig;   // boxes far off the scene

        [SetUp]
        public void SetUp() => _rig = new SpiderTestRig();

        [TearDown]
        public void TearDown() => _rig.Dispose();

        [Test]
        public void Nearest_TheOneByTheTank_AnyWithoutATank()
        {
            // AddComponent in edit mode runs no Awake: bare spiders, only their positions.
            var near = new GameObject("near").AddComponent<SpiderBoss>();
            var far = new GameObject("far").AddComponent<SpiderBoss>();
            try
            {
                near.transform.position = new Vector3(3f, 0f, 0f);
                far.transform.position = new Vector3(30f, 0f, 0f);
                Assert.AreSame(near, SpiderPilotUseCase.Nearest(new[] { far, near }, Vector3.zero, true));
                Assert.AreSame(far, SpiderPilotUseCase.Nearest(new[] { far, near }, Vector3.zero, false), "no tank: the first");
                Assert.IsNull(SpiderPilotUseCase.Nearest(new SpiderBoss[0], Vector3.zero, true));
            }
            finally
            {
                Object.DestroyImmediate(near.gameObject);
                Object.DestroyImmediate(far.gameObject);
            }
        }

        [Test]
        public void SpawnFacing_TheTanksHeadingOnTheFlat()
        {
            Assert.That(Vector3.Distance(SpiderPilotUseCase.SpawnFacing(new Vector3(1f, 1f, 0f)), Vector3.right), Is.LessThan(1e-5f));
            Assert.AreEqual(Vector3.forward, SpiderPilotUseCase.SpawnFacing(Vector3.up));
        }

        [Test]
        public void YawOf_TheHeadingInDegrees()
        {
            Assert.AreEqual(0f, SpiderPilotUseCase.YawOf(Vector3.forward), 1e-4f);
            Assert.AreEqual(90f, SpiderPilotUseCase.YawOf(Vector3.right), 1e-4f);
        }

        [Test]
        public void Look_YawFree_PitchClamped()
        {
            float yaw = 0f, pitch = 25f;
            SpiderPilotUseCase.Look(ref yaw, ref pitch, new Vector2(100f, 10000f));
            Assert.AreEqual(100f * SpiderPilotUseCase.LOOK_SENSITIVITY, yaw, 1e-4f);
            Assert.AreEqual(SpiderPilotUseCase.MIN_PITCH, pitch);
        }

        [Test]
        public void Zoom_InStepsWithinBounds_NoWheelNoChange()
        {
            Assert.AreEqual(16f * 0.88f, SpiderPilotUseCase.Zoom(16f, 1f), 1e-4f);
            Assert.AreEqual(16f * 1.12f, SpiderPilotUseCase.Zoom(16f, -1f), 1e-4f);
            Assert.AreEqual(SpiderPilotUseCase.MIN_DISTANCE, SpiderPilotUseCase.Zoom(6.1f, 1f));
            Assert.AreEqual(16f, SpiderPilotUseCase.Zoom(16f, 0f));
        }

        [Test]
        public void Drive_AlongTheView_AtMostOne_SBacks()
        {
            Vector3 move = SpiderPilotUseCase.Drive(new Vector2(1f, 1f), 90f, out bool reverse);
            Assert.IsFalse(reverse);
            Assert.AreEqual(1f, move.magnitude, 1e-5f);
            Assert.That(move.x, Is.GreaterThan(0.6f), "W+D looking right: right and back");
            SpiderPilotUseCase.Drive(new Vector2(0f, -1f), 0f, out reverse);
            Assert.IsTrue(reverse);
        }

        [Test]
        public void Orbit_FreeBehind_PulledInAndUpByAWall()
        {
            Vector3 pivot = SpiderTestRig.Origin + Vector3.up * 2f;
            var hits = new RaycastHit[16];
            float rise = 0f;
            Vector3 eye = SpiderPilotUseCase.Orbit(hits, pivot, 0f, 0f, 16f, ref rise, 0.02f);
            Assert.That(Vector3.Distance(eye, pivot + Vector3.back * 16f), Is.LessThan(1e-4f));
            Assert.AreEqual(0f, rise);

            _rig.Box(new Vector3(0f, 2f, -3f), new Vector3(10f, 10f, 1f));   // a wall 2.5 m behind
            for (int i = 0; i < 60; i++)
                eye = SpiderPilotUseCase.Orbit(hits, pivot, 0f, 0f, 16f, ref rise, 0.05f);
            Assert.That(eye.z, Is.GreaterThan(SpiderTestRig.Origin.z - 2.5f), "in front of the wall");
            Assert.That(rise, Is.GreaterThan(1f), "risen over the spider");
        }

        [Test]
        public void Follow_CatchesUpWithTheSpidersMiddle()
        {
            Vector3 pivot = Vector3.zero;
            for (int i = 0; i < 200; i++)
                pivot = SpiderPilotUseCase.Follow(pivot, new Vector3(5f, 0f, 0f), 0.05f);
            Assert.That(Vector3.Distance(pivot, new Vector3(5f, SpiderPilotUseCase.PIVOT_UP, 0f)), Is.LessThan(1e-3f));
        }

        [Test]
        public void Readout_SaysWhatItDoes()
        {
            string text = SpiderPilotUseCase.Readout(3.4f, 12f, true, false, true, 6, 1, 1, -1f, 30f, false, true);
            StringAssert.Contains("назад, бег", text);
            StringAssert.Contains("на опоре 6, в шаге 1, висят 1", text);
            StringAssert.Contains("нет опоры под телом", text);
            StringAssert.Contains("на доме", text);
        }
    }
}
