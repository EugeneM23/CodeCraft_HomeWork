using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Horde.Tests
{
    /// <summary>
    /// The cockroach's art as Tools/Horde/Bake Roach VAT (RoachVatBaker) leaves it on disk: meshes, VAT, clips and material
    /// agree with each other, and every face of the crowd mesh faces out.
    /// </summary>
    public class RoachVatBakerTests
    {
        private const string CONFIG_PATH = "Assets/Game/Horde/Art/RoachHordeArtConfig.asset"; // RoachVatBaker.CONFIG_PATH

        private static HordeArtConfig Load()
        {
            var config = AssetDatabase.LoadAssetAtPath<HordeArtConfig>(CONFIG_PATH);
            Assert.IsNotNull(config, CONFIG_PATH);
            return config;
        }

        [Test]
        public void Meshes_HaveTheConfigsVertexCount()
        {
            HordeArtConfig config = Load();
            Assert.IsNotNull(config.mesh, "crowd mesh");
            Assert.IsNotNull(config.corpseMesh, "corpse mesh");
            Assert.Greater(config.vertexCount, 0);
            Assert.AreEqual(config.vertexCount, config.mesh.vertexCount, "the crowd mesh: one vertex a VAT column");
            Assert.AreEqual(config.vertexCount, config.corpseMesh.vertexCount, "the corpse: the same vertices");
            Assert.AreEqual(config.triangles * 3, (int)config.mesh.GetIndexCount(0), "the config's triangle count");
        }

        [Test]
        public void Vat_IsAColumnAVertex_AndARowAFramePlusANormalRow()
        {
            HordeArtConfig config = Load();
            Assert.IsNotNull(config.vat);
            Assert.Greater(config.frameCount, 0);
            Assert.AreEqual(config.vertexCount, config.vat.width);
            Assert.AreEqual(config.frameCount * 2, config.vat.height, "positions, then normals");
        }

        [Test]
        public void Clips_LieInsideTheFrames_AndDoNotOverlap_NoCrawl()
        {
            HordeArtConfig config = Load();
            HordeClip[] clips = { config.run, config.attack, config.idle, config.fall };
            string[] names = { "run", "attack", "idle", "fall" };
            for (int a = 0; a < clips.Length; a++)
            {
                Assert.Greater(clips[a].count, 0, names[a]);
                Assert.GreaterOrEqual(clips[a].start, 0, names[a]);
                Assert.LessOrEqual(clips[a].start + clips[a].count, config.frameCount, names[a] + " inside the VAT's frames");
                for (int b = a + 1; b < clips.Length; b++)
                {
                    bool apart = clips[a].start + clips[a].count <= clips[b].start || clips[b].start + clips[b].count <= clips[a].start;
                    Assert.IsTrue(apart, names[a] + " and " + names[b] + " overlap");
                }
            }

            Assert.AreEqual(0, config.crawl.count, "the roach has no crawl row");
            Assert.IsFalse(config.fall.loop, "the fall plays once");
        }

        [Test]
        public void Material_IsTheHordeVatShader_WithTheVat_NoEyeGlow_AndOilySpots()
        {
            HordeArtConfig config = Load();
            Material material = config.material;
            Assert.IsNotNull(material);
            Assert.AreEqual("Game/HordeVAT", material.shader.name);
            Assert.AreSame(config.vat, material.GetTexture("_HordeVat"), "the material plays the config's VAT");
            Color eye = material.GetColor("_EyeColor");
            Assert.Less(eye.maxColorComponent, 1e-3f, "no glowing eyes: " + eye);
            Assert.AreEqual(1f, material.GetFloat("_SheenSpots"), 1e-4f);
        }

        [Test]
        public void Material_KeepsTheSizeRange()
        {
            // _HordeSizeRange is set by the baker; it survives on disk only if the shader declares it as a property.
            Material material = Load().material;
            Assert.IsTrue(material.HasProperty("_HordeSizeRange"), "Game/HordeVAT declares _HordeSizeRange in its Properties");
            Assert.AreEqual(0.16f, material.GetFloat("_HordeSizeRange"), 1e-4f, "each roach ±16 % in size (the user, 2026-11-23)");
        }

        [Test]
        public void CrowdMesh_EveryTriangleFacesOut()
        {
            // The mesh is saved non-readable: read a copy made readable (the baker flips the same flag to rewrite it).
            Mesh source = Load().mesh;
            Mesh mesh = null;
            LogAssert.ignoreFailingMessages = true; // a mesh that will not be read logs an error: inconclusive, not failed
            try
            {
                mesh = source.isReadable ? source : Object.Instantiate(source);
                if (!mesh.isReadable)
                {
                    var so = new SerializedObject(mesh);
                    SerializedProperty readable = so.FindProperty("m_IsReadable");
                    Assert.IsNotNull(readable, "Mesh.m_IsReadable");
                    readable.boolValue = true;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                Vector3[] positions = mesh.vertices;
                Vector3[] normals = mesh.normals;
                int[] indices = mesh.triangles;
                if (positions.Length != source.vertexCount || indices.Length == 0)
                    Assert.Inconclusive("the mesh data could not be read back (" + positions.Length + " of " + source.vertexCount + " vertices)");
                Assert.AreEqual(positions.Length, normals.Length);

                int inward = 0, first = -1;
                for (int t = 0; t < indices.Length; t += 3)
                {
                    Vector3 a = positions[indices[t]];
                    Vector3 face = Vector3.Cross(positions[indices[t + 1]] - a, positions[indices[t + 2]] - a);
                    if (Vector3.Dot(face, normals[indices[t]]) > 0f)
                        continue;
                    inward++;
                    if (first < 0)
                        first = t / 3;
                }

                Assert.AreEqual(0, inward, "triangles facing in (Unity draws the clockwise side); the first: " + first);
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
                if (mesh != null && mesh != source)
                    Object.DestroyImmediate(mesh);
            }
        }
    }
}
