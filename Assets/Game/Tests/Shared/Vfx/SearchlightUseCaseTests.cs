using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>A searchlight on a turret's roof: the roof's height, its place on the mount, the light turned towards its look.</summary>
    public sealed class SearchlightUseCaseTests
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

        private GameObject Make(string name, Transform parent = null, bool cube = false)
        {
            GameObject go = cube ? GameObject.CreatePrimitive(PrimitiveType.Cube) : new GameObject(name);
            go.transform.SetParent(parent, false);
            if (parent == null)
                _objects.Add(go);
            return go;
        }

        [Test]
        public void MeasureRoof_NothingDrawn_TheFallback()
        {
            GameObject turret = Make("Turret");
            Assert.AreEqual(SearchlightUseCase.ROOF_FALLBACK, SearchlightUseCase.MeasureRoof(turret.transform, null, null, 1f), 1e-5f);
        }

        [Test]
        public void MeasureRoof_TopOfTheDrawnParts_LeavingOutTheLampsAndTheLight()
        {
            GameObject turret = Make("Turret");
            GameObject lamps = Make("Lamps", turret.transform);
            GameObject light = Make("Light", turret.transform);
            Make("Armour", turret.transform, true).transform.position = new Vector3(0f, 3f, 0f);   // top at 3.5
            Make("Lamp", lamps.transform, true).transform.position = new Vector3(0f, 10f, 0f);
            Make("Glass", light.transform, true).transform.position = new Vector3(0f, 20f, 0f);

            Assert.AreEqual(2.68f, SearchlightUseCase.MeasureRoof(turret.transform, lamps.transform, light.transform, 1f), 1e-4f,
                "3.5 - 1 + 0.18");
            Assert.AreEqual(9.68f, SearchlightUseCase.MeasureRoof(turret.transform, null, light.transform, 1f), 1e-4f,
                "no lamps to leave out: the lamp's top counts");
            Assert.AreEqual(19.68f, SearchlightUseCase.MeasureRoof(turret.transform, null, null, 1f), 1e-4f, "nothing left out");
        }

        [Test]
        public void RoofLocalY_InTheMountsSpace()
        {
            GameObject mount = Make("Mount");
            mount.transform.position = new Vector3(4f, 1f, 2f);
            Assert.AreEqual(2f, SearchlightUseCase.RoofLocalY(mount.transform, 3f), 1e-5f);
            mount.transform.localScale = new Vector3(2f, 2f, 2f);
            Assert.AreEqual(1f, SearchlightUseCase.RoofLocalY(mount.transform, 3f), 1e-5f);
        }

        [Test]
        public void Aim_TurnsTowardsTheLook_AtItsRate()
        {
            Quaternion start = Quaternion.LookRotation(Vector3.right, Vector3.up);
            Quaternion still = SearchlightUseCase.Aim(start, Vector3.up, new Vector3(0f, 0f, 10f), 10f, 0f);
            Assert.AreEqual(1f, Mathf.Abs(Quaternion.Dot(start, still)), 1e-5f, "no time, no turn");

            Quaternion turned = SearchlightUseCase.Aim(start, Vector3.up, new Vector3(0f, 0f, 10f), 10f, 100f);
            Assert.AreEqual(1f, (turned * Vector3.forward).z, 1e-4f, "a long step: it looks along the look");

            // Half way in ln 2 / rate: 45° of the 90° turn.
            Quaternion half = SearchlightUseCase.Aim(start, Vector3.up, Vector3.forward, 22f, Mathf.Log(2f) / 22f);
            Assert.AreEqual(45f, Quaternion.Angle(start, half), 0.05f);
        }

        [Test]
        public void Aim_LeansWithItsMount()
        {
            Vector3 tilted = Quaternion.Euler(0f, 0f, 30f) * Vector3.up;
            Quaternion aimed = SearchlightUseCase.Aim(Quaternion.identity, tilted, Vector3.forward, 10f, 100f);
            Assert.AreEqual(tilted.x, (aimed * Vector3.up).x, 1e-4f);
            Assert.AreEqual(tilted.y, (aimed * Vector3.up).y, 1e-4f);
        }
    }
}
