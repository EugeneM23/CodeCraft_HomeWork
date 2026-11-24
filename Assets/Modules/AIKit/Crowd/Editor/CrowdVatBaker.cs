using System.Collections.Generic;
using System.Text;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace AIKit.Crowd.EditorTools
{
    /// <summary>
    /// Bakes a skinned model for a GPU crowd (<see cref="CrowdBakeProfile"/>): a low-poly copy of the skin (Unity Mesh LOD
    /// generation on a copy; the import settings are not touched) with the vertex id in UV1, its vertex animation texture
    /// (RGBAHalf, one column per vertex: the positions of every frame, then their normals; each clip sampled at the
    /// profile's frame rate with a PlayableGraph, a humanoid one with SampleAnimation, and
    /// <see cref="SkinnedMeshRenderer.BakeMesh(Mesh, bool)"/>), the corpse mesh (the last frame of the corpse clip) and the
    /// material. Re-baking overwrites the assets in place (their GUIDs stay). The helpers are public for bakers that build
    /// their frames themselves (a procedural model).
    /// </summary>
    public static class CrowdVatBaker
    {
        private const string COLOR = "_Color";
        private const string MAIN_TEX = "_MainTex";
        private const string EMISSION_MAP = "_EmissionMap";
        private const string EMISSION_COLOR = "_EmissionColor";

        /// <summary>Bakes <paramref name="profile"/>, calls its <see cref="CrowdBakeProfile.OnBaked"/> and saves the assets.</summary>
        public static CrowdBakeResult Bake(CrowdBakeProfile profile)
        {
            var result = new CrowdBakeResult();
            result.report = Run(profile, result);
            return result;
        }

        private static string Run(CrowdBakeProfile p, CrowdBakeResult result)
        {
            var report = new StringBuilder(p.name).Append(": ");
            GameObject prefab = p.model;
            if (prefab == null)
                return "CrowdVatBaker: no model in " + p.name;

            Scene scene = EditorSceneManager.NewPreviewScene();
            var graph = PlayableGraph.Create("CrowdVatBaker");
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                SkinnedMeshRenderer skin = FindSkin(instance, p.skinName);
                if (skin == null)
                    return "CrowdVatBaker: no skin " + p.skinName + " in " + prefab.name;
                var animator = instance.GetComponentInChildren<Animator>();
                animator.applyRootMotion = false;
                animator.fireEvents = false;
                Mesh source = skin.sharedMesh;
                float frameRate = p.frameRate;

                // ---------------------------------------------------------- decimation
                int[] sourceIndices = CutLod(source, p.maxTriangles, p.maxLods, out int lod, out int lodCount);
                var map = new int[source.vertexCount];
                for (int i = 0; i < map.Length; i++)
                    map[i] = -1;
                var used = new List<int>();
                var indices = new int[sourceIndices.Length];
                for (int k = 0; k < sourceIndices.Length; k++)
                {
                    int v = sourceIndices[k];
                    if (map[v] < 0)
                    {
                        map[v] = used.Count;
                        used.Add(v);
                    }

                    indices[k] = map[v];
                }

                int vertexCount = used.Count;
                int triangles = indices.Length / 3;
                report.AppendLine($"source {source.vertexCount} verts {source.triangles.Length / 3} tris; Mesh LOD {lod} of {lodCount}: {vertexCount} verts {triangles} tris");

                // ---------------------------------------------------------- clips
                if (p.clips.Count == 0 || p.corpseClip == null)
                    return "CrowdVatBaker: no clips or no corpse clip in " + p.name;
                foreach (CrowdBakeClip c in p.clips)
                    if (c.clip == null)
                        return "CrowdVatBaker: clip " + c.name + " is missing in " + p.name;

                var counts = new int[p.clips.Count];
                int frames = 0;
                for (int i = 0; i < counts.Length; i++)
                {
                    CrowdBakeClip c = p.clips[i];
                    // A loop's last frame is its first again, so it is not stored; a clip played once keeps it.
                    counts[i] = c.loop
                        ? Mathf.Max(1, Mathf.RoundToInt(c.clip.length * frameRate))
                        : Mathf.Max(1, Mathf.RoundToInt(c.clip.length * frameRate) + 1);
                    frames += counts[i];
                }

                var output = AnimationPlayableOutput.Create(graph, "Bake", animator);
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var baked = new Mesh();
                var pixels = new Color[vertexCount * frames * 2];
                var vertices = new List<Vector3>();
                var normals = new List<Vector3>();
                var bounds = new Bounds();
                bool boundsSet = false;
                Vector3[] firstPositions = null;
                Vector3[] firstNormals = null;

                void Sample(AnimationClip clip, float time)
                {
                    // A humanoid clip does not move the bones through a manually evaluated graph in edit mode
                    // (the model stays in its bind pose); SampleAnimation does.
                    if (clip.humanMotion)
                    {
                        instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                        clip.SampleAnimation(instance, time);
                        instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                        skin.BakeMesh(baked, true);
                        baked.GetVertices(vertices);
                        baked.GetNormals(normals);
                        return;
                    }

                    var playable = AnimationClipPlayable.Create(graph, clip);
                    playable.SetApplyFootIK(false);
                    output.SetSourcePlayable(playable);
                    instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    playable.SetTime(time);
                    graph.Evaluate();
                    skin.BakeMesh(baked, true);
                    baked.GetVertices(vertices);
                    baked.GetNormals(normals);
                    playable.Destroy();
                }

                // Model scale: the height of the height pose to p.height (1 when the source keeps its size).
                float scale = 1f;
                if (p.height > 0f)
                {
                    Sample(p.heightPoseClip != null ? p.heightPoseClip : p.clips[0].clip, 0f);
                    float top = float.MinValue;
                    float bottom = float.MaxValue;
                    for (int v = 0; v < vertexCount; v++)
                    {
                        float y = (skin.transform.rotation * vertices[used[v]] + skin.transform.position).y;
                        top = Mathf.Max(top, y);
                        bottom = Mathf.Min(bottom, Mathf.Min(y, 0f));
                    }

                    scale = p.height / Mathf.Max(top - bottom, 0.01f);
                    report.AppendLine($"authored height {top - bottom:F2} m, scale {scale:F3}");
                }

                // World space of the baked skin (BakeMesh with scale gives the renderer's space minus its TRS), then the model scale.
                Vector3 ToModel(Vector3 v) => (skin.transform.rotation * v + skin.transform.position) * scale;
                Vector3 ToModelDir(Vector3 n) => (skin.transform.rotation * n).normalized;

                // A humanoid clip carries its root motion in the pose (a walk strides forward a loop): the hips' start
                // and their straight drift over the loop are taken off, so the model stays on its spot.
                Transform hips = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
                Vector3 HipsXZ(AnimationClip clip, float time)
                {
                    Sample(clip, time);
                    Vector3 h = hips.position;
                    return new Vector3(h.x, 0f, h.z);
                }

                int row = 0;
                void BakeClip(AnimationClip clip, int count, bool ground)
                {
                    Vector3 start = Vector3.zero;
                    Vector3 drift = Vector3.zero;
                    if (clip.humanMotion && hips != null)
                    {
                        start = HipsXZ(clip, 0f);
                        drift = (HipsXZ(clip, clip.length) - start) / clip.length;
                    }

                    for (int f = 0; f < count; f++, row++)
                    {
                        float time = f / frameRate;
                        Sample(clip, time);
                        Vector3 offset = (start + drift * time) * scale;
                        if (ground)
                        {
                            // On the ground every frame: its lowest point at the feet' level, nothing sunk into it.
                            float low = float.MaxValue;
                            for (int v = 0; v < vertexCount; v++)
                                low = Mathf.Min(low, ToModel(vertices[used[v]]).y);
                            offset.y = low;
                        }

                        for (int v = 0; v < vertexCount; v++)
                        {
                            Vector3 pos = ToModel(vertices[used[v]]) - offset;
                            Vector3 n = ToModelDir(normals[used[v]]);
                            pixels[row * vertexCount + v] = new Color(pos.x, pos.y, pos.z, 1f);
                            pixels[(frames + row) * vertexCount + v] = new Color(n.x, n.y, n.z, 0f);
                            if (!boundsSet)
                            {
                                bounds = new Bounds(pos, Vector3.zero);
                                boundsSet = true;
                            }
                            else
                            {
                                bounds.Encapsulate(pos);
                            }
                        }

                        if (firstPositions == null)
                        {
                            firstPositions = new Vector3[vertexCount];
                            firstNormals = new Vector3[vertexCount];
                            for (int v = 0; v < vertexCount; v++)
                            {
                                firstPositions[v] = ToModel(vertices[used[v]]) - offset;
                                firstNormals[v] = ToModelDir(normals[used[v]]);
                            }
                        }
                    }
                }

                Vector3 firstDrift = Vector3.zero;
                for (int i = 0; i < counts.Length; i++)
                {
                    CrowdBakeClip c = p.clips[i];
                    result.rows.Add(new CrowdBakeRow { name = c.name, start = row, count = counts[i], frameRate = frameRate, loop = c.loop });
                    BakeClip(c.clip, counts[i], c.grounded);
                    if (i == 0)
                        firstDrift = ToVector(pixels[(counts[0] - 1) * vertexCount]) - ToVector(pixels[0]);
                }

                // Corpse: the last frame of the corpse clip. A humanoid fall carries the body away from where it
                // stood, and a corpse off the death spot reads as a miss: its middle (XZ) goes on the spot.
                AnimationClip death = p.corpseClip;
                Sample(death, death.length);
                var corpsePositions = new Vector3[vertexCount];
                var corpseNormals = new Vector3[vertexCount];
                var corpseBounds = new Bounds(ToModel(vertices[used[0]]), Vector3.zero);
                for (int v = 0; v < vertexCount; v++)
                {
                    corpsePositions[v] = ToModel(vertices[used[v]]);
                    corpseNormals[v] = ToModelDir(normals[used[v]]);
                    corpseBounds.Encapsulate(corpsePositions[v]);
                }

                if (death.humanMotion)
                {
                    var middle = new Vector3(corpseBounds.center.x, 0f, corpseBounds.center.z);
                    for (int v = 0; v < vertexCount; v++)
                        corpsePositions[v] -= middle;
                }

                for (int i = 0; i < counts.Length; i++)
                {
                    CrowdBakeClip c = p.clips[i];
                    if (!c.measureRootSpeed)
                        continue;
                    CrowdBakeRow r = result.rows[i];
                    r.rootSpeed = RootSpeed(graph, output, animator, instance.transform, c.clip, frameRate) * scale;
                    report.AppendLine($"{c.name} clip root speed {r.rootSpeed:F2} m/s at render scale 1, {r.count} frames");
                }

                Object.DestroyImmediate(baked);
                var rowsText = new StringBuilder();
                foreach (CrowdBakeRow r in result.rows)
                    rowsText.Append(r.name).Append(' ').Append(r.count).Append(' ');
                report.AppendLine($"frames {rowsText}; VAT {vertexCount}x{frames * 2} RGBAHalf; bounds {bounds.center:F2} size {bounds.size:F2}; {p.clips[0].name} vertex-0 drift {firstDrift:F3}");

                // ---------------------------------------------------------- assets
                EnsureFolder(p.outputFolder);

                var uv = new List<Vector2>();
                source.GetUVs(0, uv);
                var meshUv = new Vector2[vertexCount];
                var ids = new Vector2[vertexCount];
                for (int v = 0; v < vertexCount; v++)
                {
                    meshUv[v] = used[v] < uv.Count ? uv[used[v]] : Vector2.zero;
                    ids[v] = new Vector2(v, 0f);
                }

                string prefix = p.outputFolder + "/";
                Mesh crowd = BuildMesh("SM_" + p.assetName, firstPositions, firstNormals, meshUv, ids, indices);
                crowd.bounds = bounds;
                crowd = SaveOrReplace(crowd, prefix + "SM_" + p.assetName + ".asset");

                Mesh corpse = BuildMesh("SM_" + p.assetName + "_Corpse", corpsePositions, corpseNormals, meshUv, ids, indices);
                corpse = SaveOrReplace(corpse, prefix + "SM_" + p.assetName + "_Corpse.asset");

                Texture2D vat = BuildVat("T_" + p.assetName + "_VAT", pixels, vertexCount, frames);
                vat = SaveOrReplace(vat, prefix + "T_" + p.assetName + "_VAT.asset");
                SetNotReadable(crowd);
                SetNotReadable(corpse);
                SetNotReadable(vat);

                Material material = SaveMaterial(p, prefix + "MT_" + p.assetName + ".mat", vat, frames, true);

                result.success = true;
                result.mesh = crowd;
                result.corpseMesh = corpse;
                result.vat = vat;
                result.material = material;
                result.vertexCount = vertexCount;
                result.frameCount = frames;
                result.bounds = bounds;
                result.triangles = triangles;
                result.sourceTriangles = source.triangles.Length / 3;
                result.meshLod = lod;
                result.scale = scale;
                result.report = report.ToString();
                p.OnBaked(result);
                AssetDatabase.SaveAssets();
                return result.report;
            }
            finally
            {
                if (graph.IsValid())
                    graph.Destroy();
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        // ------------------------------------------------------------------ helpers, also for procedural bakers

        /// <summary>A crowd mesh: positions and normals of one frame, the albedo UVs, the vertex id in UV1.x.</summary>
        public static Mesh BuildMesh(string name, Vector3[] positions, Vector3[] normals, Vector2[] uv, Vector2[] ids, int[] indices)
        {
            var mesh = new Mesh { name = name, indexFormat = positions.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = positions;
            mesh.normals = normals;
            mesh.uv = uv;
            mesh.uv2 = ids;
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// The vertex animation texture: <paramref name="vertexCount"/> wide, rows 0..frames-1 positions (alpha 1),
        /// rows frames..2*frames-1 normals (alpha 0); RGBAHalf, linear, point, clamped.
        /// </summary>
        public static Texture2D BuildVat(string name, Color[] pixels, int vertexCount, int frames)
        {
            var vat = new Texture2D(vertexCount, frames * 2, TextureFormat.RGBAHalf, false, true)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            vat.SetPixels(pixels);
            vat.Apply(false, false);
            return vat;
        }

        /// <summary>
        /// Saves <paramref name="asset"/> at <paramref name="path"/>, or writes it into the asset already there (its GUID
        /// stays) and destroys it; returns the saved one.
        /// </summary>
        public static T SaveOrReplace<T>(T asset, string path) where T : Object
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing is Mesh old)
            {
                // A non-readable mesh does not take CopySerialized's vertex data: write the new one into it directly.
                var fresh = asset as Mesh;
                var so = new SerializedObject(old);
                SerializedProperty readable = so.FindProperty("m_IsReadable");
                if (readable != null)
                {
                    readable.boolValue = true;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                old.Clear();
                old.indexFormat = fresh.indexFormat;
                old.vertices = fresh.vertices;
                old.normals = fresh.normals;
                old.uv = fresh.uv;
                old.uv2 = fresh.uv2;
                old.SetTriangles(fresh.triangles, 0);
                old.bounds = fresh.bounds;
                old.name = fresh.name;
                Object.DestroyImmediate(fresh);
                EditorUtility.SetDirty(old);
                return existing;
            }

            if (existing == null)
            {
                AssetDatabase.CreateAsset(asset, path);
                return asset;
            }

            EditorUtility.CopySerialized(asset, existing);
            existing.name = asset.name;
            Object.DestroyImmediate(asset);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        /// <summary>Turns Read/Write off on a mesh or texture asset (the GPU copy only).</summary>
        public static void SetNotReadable(Object asset)
        {
            var so = new SerializedObject(asset);
            SerializedProperty readable = so.FindProperty("m_IsReadable");
            if (readable == null)
                return;
            readable.boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// The material at <paramref name="path"/> on the profile's shader with the VAT set. A material that is there keeps
        /// its look (its colour is tuned by hand): a re-bake writes its VAT, the source material's colour and emission map,
        /// and the albedo.
        /// </summary>
        /// <param name="textured">With the profile's albedo; false: a plain one (white, no albedo).</param>
        public static Material SaveMaterial(CrowdBakeProfile p, string path, Texture2D vat, int frames, bool textured)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = p.shader;
            bool fresh = material == null;
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            if (p.sourceMaterial != null)
            {
                if (p.sourceMaterial.HasProperty(p.sourceColorProperty))
                    material.SetColor(COLOR, p.sourceMaterial.GetColor(p.sourceColorProperty));
                if (p.sourceMaterial.HasProperty(p.sourceEmissionProperty))
                    material.SetTexture(EMISSION_MAP, p.sourceMaterial.GetTexture(p.sourceEmissionProperty));
            }

            if (p.albedo != null)
            {
                if (fresh)
                    material.SetColor(COLOR, textured ? p.albedoColor : Color.white);
                material.SetTexture(MAIN_TEX, textured ? p.albedo : null);
                material.SetColor(EMISSION_COLOR, Color.black);
            }

            material.SetTexture(p.vatTextureProperty, vat);
            material.SetFloat(p.vatFramesProperty, frames);
            if (!string.IsNullOrEmpty(p.vatScaleProperty))
                material.SetFloat(p.vatScaleProperty, 1f);
            material.enableInstancing = false;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Creates <paramref name="folder"/> (an Assets/ path) and its parents.</summary>
        public static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
                return;
            int slash = folder.LastIndexOf('/');
            string parent = folder.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, folder.Substring(slash + 1));
        }

        private static SkinnedMeshRenderer FindSkin(GameObject instance, string name)
        {
            foreach (var skin in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (string.IsNullOrEmpty(name) || skin.name == name)
                    return skin;
            return null;
        }

        /// <summary>
        /// Average horizontal root speed of <paramref name="clip"/> over one loop, m/s of the source model: the clip
        /// played with root motion on the model's transform.
        /// </summary>
        private static float RootSpeed(PlayableGraph graph, AnimationPlayableOutput output, Animator animator, Transform root, AnimationClip clip, float frameRate)
        {
            bool rootMotion = animator.applyRootMotion;
            animator.applyRootMotion = true;
            var playable = AnimationClipPlayable.Create(graph, clip);
            playable.SetApplyFootIK(false);
            output.SetSourcePlayable(playable);
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            playable.SetTime(0);
            graph.Evaluate();
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            int steps = Mathf.Max(1, Mathf.RoundToInt(clip.length * frameRate) - 1);
            for (int i = 0; i < steps; i++)
                graph.Evaluate(1f / frameRate);
            Vector3 moved = root.position;
            playable.Destroy();
            animator.applyRootMotion = rootMotion;
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            return new Vector2(moved.x, moved.z).magnitude / (steps / frameRate);
        }

        /// <summary>
        /// Index buffer of the first generated Mesh LOD with at most <paramref name="maxTriangles"/> triangles, generated
        /// on a copy of the source. The full mesh if generation gives nothing.
        /// </summary>
        private static int[] CutLod(Mesh source, int maxTriangles, int maxLods, out int lod, out int lodCount)
        {
            Mesh copy = Object.Instantiate(source);
            try
            {
                MeshLodUtility.GenerateMeshLods(copy, 0, maxLods);
                lodCount = copy.lodCount;
                lod = 0;
                for (int i = 0; i < lodCount; i++)
                {
                    lod = i;
                    if (copy.GetLod(0, i).indexCount / 3 <= maxTriangles)
                        break;
                }

                MeshLodRange range = copy.GetLod(0, lod);
                var result = new int[range.indexCount];
                using Mesh.MeshDataArray data = Mesh.AcquireReadOnlyMeshData(copy);
                Mesh.MeshData mesh = data[0];
                if (mesh.indexFormat == IndexFormat.UInt16)
                {
                    NativeArray<ushort> all = mesh.GetIndexData<ushort>();
                    for (int k = 0; k < result.Length; k++)
                        result[k] = all[(int)range.indexStart + k];
                }
                else
                {
                    NativeArray<int> all = mesh.GetIndexData<int>();
                    for (int k = 0; k < result.Length; k++)
                        result[k] = all[(int)range.indexStart + k];
                }

                return result;
            }
            finally
            {
                Object.DestroyImmediate(copy);
            }
        }

        private static Vector3 ToVector(Color c) => new(c.r, c.g, c.b);
    }
}
