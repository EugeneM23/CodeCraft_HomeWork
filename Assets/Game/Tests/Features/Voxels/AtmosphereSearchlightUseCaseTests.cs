using System.Collections.Generic;
using Atomic.Entities;
using Game.Voxels;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The searchlight on the turret's roof (AtmosphereSearchlightUseCase): its beam, its seat, what it looks at, how it turns.</summary>
    public sealed class AtmosphereSearchlightUseCaseTests
    {
        private const float EPS = 1e-4f;

        [Test]
        public void ConeMesh_21By11Vertices_1200Indices_BoundsAlongZ()
        {
            Mesh mesh = AtmosphereSearchlightUseCase.ConeMesh(10f, 0.2f, 2f);
            try
            {
                Assert.AreEqual(231, mesh.vertexCount);
                Assert.AreEqual(1200, mesh.triangles.Length);
                Assert.AreEqual(new Vector3(0f, 0f, 5f), mesh.bounds.center);
                Assert.AreEqual(new Vector3(4f, 4f, 10f), mesh.bounds.size);
                Vector3[] v = mesh.vertices;
                Assert.AreEqual(0.2f, v[0].x, EPS, "ring 0, first vertex: the lens radius on +X");
                Assert.AreEqual(2f, v[230].x, EPS, "last ring, last vertex: the far radius, round again to +X");
                Assert.AreEqual(10f, v[230].z, EPS);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void MakeBeamMesh_26MetresLong_12DegreesWide()
        {
            Mesh mesh = AtmosphereSearchlightUseCase.MakeBeamMesh();
            try
            {
                float far = 26f * Mathf.Tan(12f * Mathf.Deg2Rad); // 5.5265 m
                Assert.AreEqual(26f, mesh.bounds.size.z, EPS);
                Assert.AreEqual(far * 2f, mesh.bounds.size.x, EPS);
                Assert.AreEqual(0.12f, mesh.vertices[0].x, EPS);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void TryGetMount_ATankWithNoTurretOrBody_False()
        {
            IEntity tank = new Entity();
            Assert.IsFalse(AtmosphereSearchlightUseCase.TryGetMount(tank, out Transform pivot, out Transform mount));
            Assert.IsNull(pivot);
            Assert.IsNull(mount);
        }

        [Test]
        public void RoofOver_TheTopOfTheTurretsParts_OncePerTank()
        {
            var pivot = new GameObject("Pivot").transform;
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                cube.transform.SetParent(pivot, false);
                cube.transform.localPosition = new Vector3(0f, 1f, 0f); // its top at 1.5 m
                var state = new AtmosphereSearchlightUseCase.SearchlightState();
                IEntity tank = new Entity();

                Assert.AreEqual(1.68f, AtmosphereSearchlightUseCase.RoofOver(state, tank, pivot, null), EPS);
                cube.transform.localPosition = new Vector3(0f, 5f, 0f);
                Assert.AreEqual(1.68f, AtmosphereSearchlightUseCase.RoofOver(state, tank, pivot, null), EPS, "worked out once per tank");
                Assert.AreEqual(5.68f, AtmosphereSearchlightUseCase.RoofOver(state, new Entity(), pivot, null), EPS, "another tank");
                Assert.AreEqual(2.2f, AtmosphereSearchlightUseCase.RoofOver(state, new Entity(), pivot, cube.transform), EPS,
                    "the light's own parts do not count: the guess");
            }
            finally
            {
                Object.DestroyImmediate(pivot.gameObject);
            }
        }

        [Test]
        public void MountHeight_TheRoofInTheMountsSpace()
        {
            var mount = new GameObject("Mount").transform;
            var pivot = new GameObject("Pivot").transform;
            try
            {
                mount.position = new Vector3(3f, 1f, 2f);
                Assert.AreEqual(0.68f, AtmosphereSearchlightUseCase.MountHeight(mount, pivot, 1.68f), EPS);
                mount.localScale = new Vector3(2f, 2f, 2f);
                Assert.AreEqual(0.34f, AtmosphereSearchlightUseCase.MountHeight(mount, pivot, 1.68f), EPS);
            }
            finally
            {
                Object.DestroyImmediate(mount.gameObject);
                Object.DestroyImmediate(pivot.gameObject);
            }
        }

        [Test]
        public void PickLook_LostThemAMoment_HoldsWhereTheyWere()
        {
            var light = new GameObject("Light").transform;
            var pivot = new GameObject("Pivot").transform;
            try
            {
                light.position = new Vector3(5000f, 0f, 5000f); // no boss within reach
                var state = new AtmosphereSearchlightUseCase.SearchlightState
                {
                    Tracking = true, TrackUntil = 2f, GroupNext = 100f, TrackPoint = new Vector3(5000f, 1f, 5010f)
                };
                Vector3 look = AtmosphereSearchlightUseCase.PickLook(state, null, light, pivot, null, null, new List<VoxelBody>(), 1f, 0.02f);
                Assert.AreEqual(new Vector3(0f, 1f, 10f), look);
                Assert.IsTrue(state.Tracking);

                AtmosphereSearchlightUseCase.PickLook(state, null, light, pivot, null, null, new List<VoxelBody>(), 3f, 0.02f);
                Assert.IsFalse(state.Tracking, "held long enough: it looks about again");
            }
            finally
            {
                Object.DestroyImmediate(light.gameObject);
                Object.DestroyImmediate(pivot.gameObject);
            }
        }

        [Test]
        public void Cue_OntoIt_WithAHandsTremor()
        {
            Vector3 at = new(1f, 2f, 3f);
            Vector3 got = AtmosphereSearchlightUseCase.Cue(at, 0.5f);
            Assert.AreEqual(1f + (Mathf.PerlinNoise(4.5f, 1.3f) - 0.5f) * 0.15f, got.x, EPS);
            Assert.AreEqual(2f + (Mathf.PerlinNoise(4.5f, 4.7f) - 0.5f) * 0.15f, got.y, EPS);
            Assert.AreEqual(3f + (Mathf.PerlinNoise(4.5f, 8.1f) - 0.5f) * 0.15f, got.z, EPS);
        }

        [Test]
        public void TryAim_SwingsOntoTheLook_NothingToLookAt_False()
        {
            Assert.IsFalse(AtmosphereSearchlightUseCase.TryAim(Quaternion.identity, Vector3.up, Vector3.zero, 0.1f, out Quaternion same));
            Assert.AreEqual(Quaternion.identity, same);

            Assert.IsTrue(AtmosphereSearchlightUseCase.TryAim(Quaternion.identity, Vector3.up, Vector3.right * 5f, 100f, out Quaternion r));
            Vector3 forward = r * Vector3.forward;
            Assert.AreEqual(1f, forward.x, EPS);
            Assert.AreEqual(0f, forward.y, EPS);

            Assert.IsTrue(AtmosphereSearchlightUseCase.TryAim(Quaternion.identity, Vector3.up, Vector3.right, 0f, out Quaternion still));
            Assert.AreEqual(1f, Mathf.Abs(Quaternion.Dot(Quaternion.identity, still)), EPS, "no time: it has not moved");
        }
    }
}
