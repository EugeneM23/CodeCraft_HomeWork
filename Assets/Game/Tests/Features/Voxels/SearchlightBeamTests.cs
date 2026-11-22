using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The searchlight's visible beam: an open cone along +Z, thin at the lamp, wide at the far end.</summary>
    public sealed class SearchlightBeamTests
    {
        [Test]
        public void Cone_GoesAlongZ_FromTheLensRadius_ToTheFarRadius()
        {
            Mesh mesh = SandboxAtmosphere.ConeMesh(20f, 0.1f, 3f);
            try
            {
                Vector3[] v = mesh.vertices;
                Vector2[] uv = mesh.uv;
                float nearMax = 0f, farMin = float.MaxValue, farZ = 0f;
                for (int i = 0; i < v.Length; i++)
                {
                    float r = new Vector2(v[i].x, v[i].y).magnitude;
                    if (uv[i].y == 0f)
                    {
                        nearMax = Mathf.Max(nearMax, r);
                        Assert.AreEqual(0f, v[i].z, 1e-4f, "the lamp's end sits at 0");
                    }
                    else if (uv[i].y == 1f)
                    {
                        farMin = Mathf.Min(farMin, r);
                        farZ = v[i].z;
                    }
                }

                Assert.AreEqual(0.1f, nearMax, 1e-3f);
                Assert.AreEqual(3f, farMin, 1e-3f);
                Assert.AreEqual(20f, farZ, 1e-4f);
                Assert.That(mesh.triangles.Length % 3, Is.EqualTo(0));
                Assert.That(mesh.bounds.Contains(new Vector3(2.9f, 0f, 19.9f)), "the bounds hold the far end");
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void Normals_PointOutFromTheAxis()
        {
            Mesh mesh = SandboxAtmosphere.ConeMesh(10f, 0.2f, 2f);
            try
            {
                Vector3[] v = mesh.vertices;
                Vector3[] n = mesh.normals;
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 outward = new Vector3(v[i].x, v[i].y, 0f).normalized;
                    Assert.Greater(Vector3.Dot(n[i], outward), 0.99f);
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }
    }
}
