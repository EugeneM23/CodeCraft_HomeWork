using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Game.Horde.EditorTools
{
    /// <summary>
    /// The horde's cockroach (the user: the same zombies, another look): a giant roach built from boxes in code - a
    /// long shell, thorax, head, two glowing eyes, feelers, six two-piece legs - and its vertex animation baked the
    /// horde's way (<see cref="HordeVatBaker"/>): run (a tripod gait), attack (a lunge, front legs up), idle (feelers
    /// twitching), fall (it flips onto its back, legs curling) and the corpse (on its back). A palette texture gives
    /// the colours; the eyes are its last swatch, the shader's eye swatch (_EyeUV), so they glow as the zombies' do.
    /// Writes Assets/Game/Horde/Art/RoachHordeArtConfig and its mesh, VAT, palette and material.
    /// </summary>
    public static class RoachVatBaker
    {
        public const string CONFIG_PATH = HordeVatBaker.OUTPUT_FOLDER + "/RoachHordeArtConfig.asset";
        private const string PREFIX = HordeVatBaker.OUTPUT_FOLDER + "/";
        private const string ZOMBIE_MATERIAL = HordeVatBaker.OUTPUT_FOLDER + "/MT_HordeZombie.mat";
        private const float FRAME_RATE = 30f;

        private const int RUN = 12, ATTACK = 14, IDLE = 24, FALL = 14;
        private const int SWATCHES = 8;
        private const int EYE = 7;
        private const float TALL = 1.4f;   // the body's height over the first cut
        private const float RISE = 0.1f;   // m, and higher off the ground

        // The Madagascar hissing cockroach (the user's photo): an orange-red ringed abdomen with pale edges to its rings,
        // dark red rings in the middle, a big glossy black shield over the head, dark spiny legs.
        private static readonly Color[] Palette =
        {
            new(0.3f, 0.15f, 0.09f, 0.55f), // 0 abdomen rings: dirty brown, a wet spot now and then (the user: repulsive, not cute; no green)
            new(0.18f, 0.09f, 0.06f, 0.6f),  // 1 middle rings: dark, greasy patches
            new(0.05f, 0.045f, 0.045f, 1f),  // 2 the black shield, oily
            new(0.1f, 0.065f, 0.045f, 0.5f), // 3 legs and their spines
            new(0.17f, 0.11f, 0.08f, 0.4f),  // 4 feelers
            new(0.4f, 0.29f, 0.2f, 0.3f),    // 5 the bands between the rings: a muddy tan now, dull
            new(0.23f, 0.12f, 0.08f, 0.5f),  // 6 between
            new(0.03f, 0.025f, 0.02f, 1f)    // 7 eyes: dark, glossy
        };

        private struct Box
        {
            public Vector3 Centre;
            public Quaternion Rotation;
            public Vector3 Size;
            public int Swatch;
        }

        [MenuItem("Tools/Horde/Bake Roach VAT")]
        public static void BakeFromMenu() => Debug.Log(Bake());

        public static string Bake()
        {
            int frames = RUN + ATTACK + IDLE + FALL;
            List<Box> first = Pose(0, 0f);
            int boxes = first.Count;
            int vertexCount = boxes * 24;

            var pixels = new Color[vertexCount * frames * 2];
            var bounds = new Bounds(Vector3.zero, Vector3.zero);
            Vector3[] pos = null, nrm = null;
            int row = 0;
            void Clip(int clip, int count, bool loop)
            {
                for (int f = 0; f < count; f++, row++)
                {
                    float t = loop ? f / (float)count : f / (float)(count - 1);
                    Build(Pose(clip, t), out Vector3[] p, out Vector3[] n);
                    for (int v = 0; v < vertexCount; v++)
                    {
                        pixels[row * vertexCount + v] = new Color(p[v].x, p[v].y, p[v].z, 1f);
                        pixels[(frames + row) * vertexCount + v] = new Color(n[v].x, n[v].y, n[v].z, 0f);
                        bounds.Encapsulate(p[v]);
                    }
                    pos ??= p;
                    nrm ??= n;
                }
            }
            Clip(0, RUN, true);
            Clip(1, ATTACK, true);
            Clip(2, IDLE, true);
            Clip(3, FALL, false);

            Build(Pose(3, 1f), out Vector3[] corpsePos, out Vector3[] corpseNrm);

            // UVs: each box's swatch in the palette; ids for the VAT.
            var uv = new Vector2[vertexCount];
            var ids = new Vector2[vertexCount];
            for (int b = 0; b < boxes; b++)
                for (int k = 0; k < 24; k++)
                {
                    int v = b * 24 + k;
                    uv[v] = new Vector2((first[b].Swatch + 0.5f) / SWATCHES, 0.5f);
                    ids[v] = new Vector2(v, 0f);
                }
            int[] indices = Indices(boxes);
            // Unity draws a clockwise triangle's front: if the first one faces in, every face is turned round.
            Vector3 a = pos[indices[0]], b0 = pos[indices[1]], c0 = pos[indices[2]];
            if (Vector3.Dot(Vector3.Cross(b0 - a, c0 - a), nrm[indices[0]]) < 0f)
                for (int i = 0; i < indices.Length; i += 3)
                    (indices[i + 1], indices[i + 2]) = (indices[i + 2], indices[i + 1]);

            Mesh crowd = MakeMesh("SM_HordeRoach", pos, nrm, uv, ids, indices);
            crowd.bounds = bounds;
            crowd = Save(crowd, PREFIX + "SM_HordeRoach.asset");
            Mesh corpse = Save(MakeMesh("SM_HordeRoach_Corpse", corpsePos, corpseNrm, uv, ids, indices), PREFIX + "SM_HordeRoach_Corpse.asset");

            var vat = new Texture2D(vertexCount, frames * 2, TextureFormat.RGBAHalf, false, true)
            {
                name = "T_HordeRoach_VAT", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            vat.SetPixels(pixels);
            vat.Apply(false, false);
            vat = Save(vat, PREFIX + "T_HordeRoach_VAT.asset");

            var palette = new Texture2D(SWATCHES, 1, TextureFormat.RGBA32, false)
            {
                name = "T_HordeRoach_Palette", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            palette.SetPixels(Palette);
            palette.Apply(false, false);
            palette = Save(palette, PREFIX + "T_HordeRoach_Palette.asset");

            Material material = AssetDatabase.LoadAssetAtPath<Material>(PREFIX + "MT_HordeRoach.mat");
            if (material == null)
            {
                Material zombie = AssetDatabase.LoadAssetAtPath<Material>(ZOMBIE_MATERIAL);
                material = zombie != null ? new Material(zombie) : new Material(Shader.Find("Game/HordeVAT"));
                AssetDatabase.CreateAsset(material, PREFIX + "MT_HordeRoach.mat");
                material.SetColor("_Color", Color.white);
                material.SetFloat("_HueRange", 0.02f);
                material.SetFloat("_SatRange", 0.15f);
                material.SetFloat("_Smoothness", 0.2f);
                material.SetFloat("_Gloss", 0.3f);
                if (!material.HasProperty("_EyeColor") || material.GetColor("_EyeColor").maxColorComponent < 1f)
                    material.SetColor("_EyeColor", new Color(60f, 16f, 3f, 1f));
            }
            // No plastic shine (the user): a faint sheen only.
            material.SetFloat("_Smoothness", 0.62f); // an oily shell, in wet patches (_SheenSpots), not the even plastic of before
            material.SetFloat("_Gloss", 0.5f);
            material.SetFloat("_Specular", 0.2f);
            material.SetFloat("_SheenSpots", 1f);
            material.SetColor("_EyeColor", Color.black); // the user: no glowing eyes on the roaches
            material.SetFloat("_SelfLit", 0.12f); // the body a little brighter in the dark (the user)
            material.SetFloat("_HordeSizeRange", 0.16f); // the user: each roach a little bigger or smaller, ±16 % (±32 % was too much, 2026-11-23)
            material.SetTexture("_MainTex", palette);
            material.SetTexture("_EmissionMap", null);
            material.SetTexture("_HordeVat", vat);
            material.SetFloat("_HordeVatFrames", frames);
            material.SetFloat("_HordeScale", 1f);
            // The eyes: the palette's last swatch, at any height; the zombie's eye spheres far out of the way.
            material.SetVector("_EyeUV", new Vector4((float)EYE / SWATCHES, 0f, 1f, 1f));
            material.SetFloat("_EyeMinY", -100f);
            material.SetVector("_EyeLeft", new Vector4(0f, -100f, 0f, 0f));
            material.SetVector("_EyeRight", new Vector4(0f, -100f, 0f, 0f));
            material.SetFloat("_EyeRadius", 0.0001f);
            material.enableInstancing = false;
            EditorUtility.SetDirty(material);

            var config = AssetDatabase.LoadAssetAtPath<HordeArtConfig>(CONFIG_PATH);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<HordeArtConfig>();
                AssetDatabase.CreateAsset(config, CONFIG_PATH);
            }
            config.mesh = crowd;
            config.corpseMesh = corpse;
            config.material = material;
            config.acidMaterial = null;
            config.vat = vat;
            config.vertexCount = vertexCount;
            config.frameCount = frames;
            config.run = new HordeClip { start = 0, count = RUN, frameRate = FRAME_RATE, loop = true };
            config.attack = new HordeClip { start = RUN, count = ATTACK, frameRate = FRAME_RATE, loop = true };
            config.idle = new HordeClip { start = RUN + ATTACK, count = IDLE, frameRate = FRAME_RATE, loop = true };
            config.crawl = new HordeClip { start = 0, count = 0, frameRate = FRAME_RATE, loop = true };
            config.crawlClipSpeed = 0f;
            config.fall = new HordeClip { start = RUN + ATTACK + IDLE, count = FALL, frameRate = FRAME_RATE, loop = false };
            config.bounds = bounds;
            config.triangles = indices.Length / 3;
            config.sourceTriangles = indices.Length / 3;
            config.meshLod = 0;
            config.bodyScale = 0.6f / 2.6f;    // the roach stands ~0.6 m: mouth, chest and aim point low
            config.runClipSpeed = 0f;
            config.reachScale = 1f;
            var shell = new Color32[] { new(77, 38, 15, 255), new(61, 31, 13, 255), new(92, 51, 23, 255) };
            var dark = new Color32[] { new(36, 20, 10, 255), new(26, 15, 8, 255) };
            config.tornSkins = new HordeTornSkins { head = dark, torso = shell, arms = dark, legs = dark };
            EditorUtility.SetDirty(config);
            SetNotReadable(crowd);
            SetNotReadable(corpse);
            SetNotReadable(vat);
            AssetDatabase.SaveAssets();
            return $"Roach baked: {boxes} boxes, {vertexCount} vertices, {indices.Length / 3} triangles, {frames} frames; bounds {bounds.size:F2} -> {CONFIG_PATH}";
        }

        // ------------------------------------------------------------------ the roach, posed

        /// <param name="clip">0 run, 1 attack, 2 idle, 3 fall.</param>
        /// <param name="t">0..1 through the clip.</param>
        private static List<Box> Pose(int clip, float t)
        {
            float tau = Mathf.PI * 2f;
            // The body's own frame: bob, lunge, the flip of the fall.
            float bob = 0f, pitch = 0f, roll = 0f, lift = 0f, forward = 0f, yaw = 0f;
            switch (clip)
            {
                case 0: bob = 0.015f * Mathf.Sin(t * tau * 2f); yaw = 3f * Mathf.Sin(t * tau); break;
                case 1:
                    float lunge = Mathf.Sin(t * tau);
                    pitch = 14f * Mathf.Max(0f, lunge); forward = 0.12f * Mathf.Max(0f, lunge); bob = 0.03f * Mathf.Max(0f, -lunge);
                    break;
                case 2: bob = 0.006f * Mathf.Sin(t * tau); break;
                case 3:
                    float k = Mathf.SmoothStep(0f, 1f, t);
                    roll = 180f * k;
                    lift = 0.56f * (1f - Mathf.Cos(k * Mathf.PI)) * 0.5f + 0.12f * Mathf.Sin(k * Mathf.PI);
                    break;
            }
            Quaternion body = Quaternion.Euler(-pitch, yaw, roll);
            Vector3 origin = new(0f, bob + lift, forward);
            Vector3 P(Vector3 local) => origin + body * local;

            var parts = new List<Box>(32);
            void Add(Vector3 local, Vector3 size, int swatch, Quaternion extra = default)
            {
                // Taller than at first (the user: it was too flat): a thicker body, raised higher on its legs.
                local.y = local.y * TALL + RISE;
                size.y *= TALL;
                Quaternion r = extra == default ? Quaternion.identity : extra;
                parts.Add(new Box { Centre = P(local), Rotation = body * r, Size = size, Swatch = swatch });
            }

            // The body, front to back (the user's photos): the black shield (pronotum) with a rounded front over the head,
            // two dark red rings, then the abdomen of rings narrowing to the tail with pale bands between them. Each piece is
            // a dome, not a slab (the user: not flat but round): layers stepping in as they go up, straight boxes only.
            void Dome(float bottom, float z, float width, float height, float depth, int swatch)
            {
                float[] wf = { 1f, 0.86f, 0.64f, 0.36f };
                float[] hf = { 0.48f, 0.24f, 0.17f, 0.11f };
                float[] df = { 1f, 0.97f, 0.92f, 0.84f };
                float y = bottom;
                for (int l = 0; l < wf.Length; l++)
                {
                    float h = height * hf[l];
                    Add(new Vector3(0f, y + h * 0.5f, z), new Vector3(width * wf[l], h, depth * df[l]), swatch);
                    y += h;
                }
            }
            Dome(0.11f, 0.46f, 0.56f, 0.24f, 0.32f, 2);
            Dome(0.1f, 0.65f, 0.42f, 0.15f, 0.1f, 2);
            Add(new Vector3(0f, 0.11f, 0.7f), new Vector3(0.22f, 0.09f, 0.1f), 2);           // the head, under the shield
            Add(new Vector3(-0.08f, 0.13f, 0.75f), new Vector3(0.07f, 0.06f, 0.05f), EYE);
            Add(new Vector3(0.08f, 0.13f, 0.75f), new Vector3(0.07f, 0.06f, 0.05f), EYE);
            Dome(0.11f, 0.22f, 0.6f, 0.25f, 0.17f, 1);
            Dome(0.11f, 0.06f, 0.62f, 0.25f, 0.16f, 6);
            float[] ringW = { 0.62f, 0.6f, 0.56f, 0.5f, 0.43f, 0.34f, 0.24f };
            float[] ringH = { 0.25f, 0.245f, 0.235f, 0.215f, 0.19f, 0.16f, 0.13f };
            for (int r = 0; r < ringW.Length; r++)
            {
                float z = -0.08f - r * 0.135f;
                float bottom = 0.11f - r * 0.004f;
                Dome(bottom, z, ringW[r], ringH[r], 0.12f, 0);
                // the pale band at its rear edge, a touch proud of the ring so it shows between them
                Dome(bottom, z - 0.065f, ringW[r] * 1.01f, ringH[r] * 1.05f, 0.03f, 5);
            }

            // Feelers: long, swept out and up, twitching (fast in the attack, slow at rest).
            for (int s = -1; s <= 1; s += 2)
            {
                float speed = clip == 1 ? 3f : clip == 0 ? 2f : 1f;
                // A slow sway and nervous flicks over it (the user: more repulsive); whole beats a loop, so it closes.
                float sway = Mathf.Sin(t * tau * speed + (s > 0 ? 1.3f : 0f))
                             + 0.8f * Mathf.Sign(Mathf.Sin(t * tau * (speed * 3f + 2f) + s * 2.1f)) * Mathf.Abs(Mathf.Sin(t * tau * 5f + s));
                Vector3 baseAt = new(s * 0.06f, 0.12f * TALL + RISE, 0.76f);
                Vector3 dir = new Vector3(s * (0.4f + 0.12f * sway), 0.28f + 0.1f * Mathf.Cos(t * tau * speed), 1f).normalized;
                if (clip == 3)
                    dir = Vector3.Slerp(dir, new Vector3(s * 0.8f, -0.4f, 0.4f).normalized, t);
                Segment(parts, P(baseAt), P(baseAt + dir * 1.15f), 0.014f, 4);
            }

            // Legs: three a side, each a femur up and out to the knee and a tibia down to the foot. Tripod gait: front
            // and back on one side step with the middle on the other.
            float[] hipZ = { 0.3f, 0.12f, -0.06f };
            float[] footZ = { 0.55f, 0.12f, -0.45f };
            for (int s = -1; s <= 1; s += 2)
                for (int k = 0; k < 3; k++)
                {
                    Vector3 hip = new(s * 0.22f, 0.14f * TALL + RISE, hipZ[k]);
                    Vector3 foot = new(s * (0.48f + 0.04f * k), 0f, footZ[k]);
                    int group = (k + (s > 0 ? 1 : 0)) % 2;
                    switch (clip)
                    {
                        case 0:
                        {
                            float ph = Mathf.Repeat(t + group * 0.5f, 1f);
                            const float stride = 0.32f;
                            if (ph < 0.5f)
                            {
                                float u = ph / 0.5f; // swing: forward, lifted
                                foot.z += Mathf.Lerp(-stride * 0.5f, stride * 0.5f, u);
                                foot.y += 0.12f * Mathf.Sin(u * Mathf.PI);
                            }
                            else
                                foot.z += Mathf.Lerp(stride * 0.5f, -stride * 0.5f, (ph - 0.5f) / 0.5f);
                            break;
                        }
                        case 1:
                            if (k == 0)
                            {
                                float up = Mathf.Max(0f, Mathf.Sin(t * tau));
                                foot += new Vector3(-s * 0.15f * up, 0.35f * up, 0.15f * up);
                            }
                            break;
                        case 2:
                            foot.z += 0.015f * Mathf.Sin(t * tau * 2f + k + s);
                            break;
                        case 3:
                        {
                            // Up in the air and curling in towards the belly as it rolls over.
                            float c = Mathf.SmoothStep(0f, 1f, t);
                            Vector3 curled = new(s * 0.28f, 0.42f, hipZ[k] + (footZ[k] - hipZ[k]) * 0.3f);
                            foot = Vector3.Lerp(foot, curled, c);
                            foot.x += s * 0.06f * Mathf.Sin(t * tau * 3f + k) * (1f - c * 0.5f);
                            break;
                        }
                    }
                    Vector3 knee = (hip + foot) * 0.5f + new Vector3(s * 0.1f, 0.14f, 0f);
                    if (clip != 3)
                        foot.y -= bob; // body frame: the feet stay on the ground
                    Segment(parts, P(hip), P(knee), 0.055f, 3);
                    Segment(parts, P(knee), P(foot), 0.04f, 3);
                    // Spines down the shin (the user: more repulsive): short stiff hairs sticking out and back.
                    for (int sp = 1; sp <= 3; sp++)
                    {
                        Vector3 at = Vector3.Lerp(knee, foot, sp * 0.24f);
                        Vector3 tip = at + new Vector3(s * 0.07f, 0.02f, -0.05f);
                        Segment(parts, P(at), P(tip), 0.012f, 3);
                    }
                }

            return parts;
        }

        private static void Segment(List<Box> parts, Vector3 a, Vector3 b, float thickness, int swatch)
        {
            Vector3 d = b - a;
            float length = Mathf.Max(d.magnitude, 0.01f);
            parts.Add(new Box
            {
                Centre = (a + b) * 0.5f,
                Rotation = Quaternion.LookRotation(d / length, Mathf.Abs(d.normalized.y) > 0.95f ? Vector3.forward : Vector3.up),
                Size = new Vector3(thickness, thickness, length),
                Swatch = swatch
            });
        }

        // ------------------------------------------------------------------ mesh

        private static readonly Vector3[] FaceNormals =
            { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

        private static void Build(List<Box> parts, out Vector3[] positions, out Vector3[] normals)
        {
            positions = new Vector3[parts.Count * 24];
            normals = new Vector3[parts.Count * 24];
            for (int b = 0; b < parts.Count; b++)
            {
                Box box = parts[b];
                for (int f = 0; f < 6; f++)
                {
                    Vector3 n = FaceNormals[f];
                    Vector3 u = f < 2 ? Vector3.up : Vector3.right;
                    Vector3 w = Vector3.Cross(n, u);
                    for (int c = 0; c < 4; c++)
                    {
                        float su = c == 0 || c == 3 ? -1f : 1f;
                        float sw = c < 2 ? -1f : 1f;
                        Vector3 local = (n + u * su + w * sw) * 0.5f;
                        local.Scale(box.Size);
                        int v = b * 24 + f * 4 + c;
                        positions[v] = box.Centre + box.Rotation * local;
                        normals[v] = box.Rotation * n;
                    }
                }
            }
        }

        private static int[] Indices(int boxes)
        {
            var indices = new int[boxes * 36];
            int i = 0;
            for (int b = 0; b < boxes; b++)
                for (int f = 0; f < 6; f++)
                {
                    int v = b * 24 + f * 4;
                    // n x u = w: corners (-u,-w) (+u,-w) (+u,+w) (-u,+w) run counter-clockwise seen from outside.
                    indices[i++] = v; indices[i++] = v + 2; indices[i++] = v + 1;
                    indices[i++] = v; indices[i++] = v + 3; indices[i++] = v + 2;
                }
            return indices;
        }

        private static Mesh MakeMesh(string name, Vector3[] positions, Vector3[] normals, Vector2[] uv, Vector2[] ids, int[] indices)
        {
            var mesh = new Mesh { name = name };
            mesh.vertices = positions;
            mesh.normals = normals;
            mesh.uv = uv;
            mesh.uv2 = ids;
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static T Save<T>(T asset, string path) where T : Object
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

        private static void SetNotReadable(Object asset)
        {
            var so = new SerializedObject(asset);
            SerializedProperty readable = so.FindProperty("m_IsReadable");
            if (readable == null)
                return;
            readable.boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
