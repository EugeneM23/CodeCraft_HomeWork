using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The laser sight's ray: the first thing in the barrel's way, not the tank's own parts.</summary>
    public sealed class TankLaserSightTests
    {
        private readonly List<GameObject> _objects = new();
        private readonly RaycastHit[] _hits = new RaycastHit[16];

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _objects)
                if (go != null)
                    Object.DestroyImmediate(go);
            _objects.Clear();
        }

        private GameObject Box(string name, Vector3 at, Transform parent = null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            if (parent == null)
                _objects.Add(go);
            Physics.SyncTransforms();
            return go;
        }

        [Test]
        public void Ends_AtTheFirstWall_PassingOverTheTanksOwnParts()
        {
            GameObject tank = Box("Tank", new Vector3(0f, 0f, 2f));
            Box("Wall", new Vector3(0f, 0f, 10f));

            Assert.IsTrue(TankLaserSightUseCase.Cast(Vector3.zero, Vector3.forward, tank.transform, _hits, out Vector3 end));
            Assert.AreEqual(9.5f, end.z, 1e-3f, "the near face of the wall, not the tank before it");
        }

        [Test]
        public void Emitter_SitsOverTheGun_OutFromTheTurretsMiddle()
        {
            Vector3 at = TankLaserSightUseCase.MountPoint(new Vector3(1f, 0f, 1f), new Vector3(1f, 1.2f, 4f), Vector3.forward, Vector3.up, 0.9f, 0.3f);

            Assert.AreEqual(1f, at.x, 1e-4f, "on the gun's line");
            Assert.AreEqual(1.9f, at.z, 1e-4f, "0.9 m out from the turret's middle");
            Assert.AreEqual(1.5f, at.y, 1e-4f, "0.3 m over the gun's axis");
        }

        [Test]
        public void NothingInTheWay_EndsAtItsReach()
        {
            Assert.IsFalse(TankLaserSightUseCase.Cast(new Vector3(0f, 500f, 0f), Vector3.up, null, _hits, out Vector3 end));
            Assert.Greater(end.y, 520f);
        }
    }
}
