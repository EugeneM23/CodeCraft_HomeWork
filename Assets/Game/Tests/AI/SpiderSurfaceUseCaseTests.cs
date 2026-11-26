using NUnit.Framework;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary><see cref="SpiderSurfaceUseCase"/>: what the spider feels round its body.</summary>
    public sealed class SpiderSurfaceUseCaseTests
    {
        private SpiderTestRig _rig;

        [SetUp]
        public void SetUp() => _rig = new SpiderTestRig();

        [TearDown]
        public void TearDown() => _rig.Dispose();

        private Vector3 At(float x, float y, float z) => SpiderTestRig.Origin + new Vector3(x, y, z);

        [Test]
        public void Cast_FindsTheNearest_PassesLooseBodies()
        {
            _rig.Ground();
            Transform loose = _rig.Box(new Vector3(0f, 1f, 0f), Vector3.one * 0.5f);
            loose.gameObject.AddComponent<Rigidbody>();
            Physics.SyncTransforms();
            Assert.IsTrue(SpiderSurfaceUseCase.Cast(_rig.State.hits, At(0f, 3f, 0f), Vector3.down, 10f, out RaycastHit hit));
            Assert.AreEqual(SpiderTestRig.Origin.y, hit.point.y, 1e-3f, "through the loose box to the ground");
            Assert.IsFalse(SpiderSurfaceUseCase.Cast(_rig.State.hits, At(0f, 3f, 0f), Vector3.up, 10f, out _));
        }

        [Test]
        public void Broad_AHouseFace_NotAPost()
        {
            _rig.Box(new Vector3(0f, 2f, 5f), new Vector3(8f, 4f, 1f));
            _rig.Box(new Vector3(20f, 2f, 5f), new Vector3(0.3f, 4f, 0.3f));
            Assert.IsTrue(SpiderSurfaceUseCase.Broad(_rig.State.hits, At(0f, 1f, 0f), Vector3.forward, Vector3.right, 4.5f));
            Assert.IsFalse(SpiderSurfaceUseCase.Broad(_rig.State.hits, At(20f, 1f, 0f), Vector3.forward, Vector3.right, 4.85f));
        }

        [Test]
        public void Low_AChimney_ButNotAHouse()
        {
            SpiderBodyState s = _rig.State;
            _rig.Box(new Vector3(0f, 0.75f, 3f), new Vector3(2f, 1.5f, 1f));     // low: 1.5 m
            Vector3 p = At(0f, SpiderTuning.BodyHeight, 0f);
            Assert.IsTrue(SpiderSurfaceUseCase.Cast(s.hits, p, Vector3.forward, 5f, out RaycastHit wall));
            Assert.IsTrue(SpiderSurfaceUseCase.Low(s, p, wall, 0.02f, out Vector3 top));
            Assert.AreEqual(SpiderTestRig.Origin.y + 1.5f, top.y, 1e-3f);

            _rig.Box(new Vector3(10f, 4f, 3f), new Vector3(2f, 8f, 1f));          // a house's wall
            Vector3 q = At(10f, SpiderTuning.BodyHeight, 0f);
            Assert.IsTrue(SpiderSurfaceUseCase.Cast(s.hits, q, Vector3.forward, 5f, out wall));
            Assert.IsFalse(SpiderSurfaceUseCase.Low(s, q, wall, 0.02f, out _));
        }

        [Test]
        public void Bridge_ARoofAcrossAGap()
        {
            SpiderBodyState s = _rig.State;
            _rig.Box(new Vector3(0f, -0.5f, 4f), new Vector3(4f, 1f, 2f));   // the far roof 3-5 m ahead at its feet's height
            Assert.IsTrue(SpiderSurfaceUseCase.Bridge(s, At(0f, SpiderTuning.BodyHeight, 0f), 0.02f, out Vector3 across));
            Assert.AreEqual(SpiderTestRig.Origin.y, across.y, 1e-3f);
            s.up = Vector3.right;
            Assert.IsFalse(SpiderSurfaceUseCase.Bridge(s, At(0f, SpiderTuning.BodyHeight, 0f), 0.02f, out _), "not on a wall");
        }

        [Test]
        public void SideWalls_AWallBeside_RollsAndPushesOff()
        {
            SpiderBodyState s = _rig.State;
            _rig.Box(new Vector3(2f, 2f, 0f), new Vector3(1f, 4f, 8f));   // its face 1.5 m to the right
            Vector3 normals = Vector3.zero;
            SpiderSurfaceUseCase.SideWalls(s, At(0f, 1f, 0f), ref normals);
            Assert.That(normals.x, Is.LessThan(0f));
            Assert.AreEqual(1f, s.sideFor);
            Assert.That(s.sidePush.x, Is.LessThan(0f), "pushed off to the left");
        }

        [Test]
        public void Sense_FlatGround_TheGroundUnder_NoWall()
        {
            _rig.Ground();
            Vector3 normals = SpiderSurfaceUseCase.Sense(_rig.State, _rig.Root.position, 0.02f, out bool hasSurface, out Vector3 surface, out float ahead);
            Assert.IsTrue(hasSurface);
            Assert.AreEqual(SpiderTestRig.Origin.y, surface.y, 1e-3f);
            Assert.AreEqual(float.MaxValue, ahead);
            Assert.That(Vector3.Angle(normals, Vector3.up), Is.LessThan(0.1f));
        }

        [Test]
        public void Sense_AWallAhead_LeansUpOntoIt()
        {
            _rig.Ground();
            _rig.Box(new Vector3(0f, 4f, 2.5f), new Vector3(10f, 8f, 1f));
            Vector3 normals = SpiderSurfaceUseCase.Sense(_rig.State, _rig.Root.position, 0.02f, out _, out _, out float ahead);
            Assert.AreEqual(2f, ahead, 1e-3f);
            Assert.That(normals.z, Is.LessThan(0f));
            Assert.AreEqual(2f, _rig.State.wallDistance, 1e-3f);
        }
    }
}
