using System.Collections.Generic;
using AIKit.Crowd.EditorTools;
using UnityEditor;
using UnityEngine;
using Box = Game.Horde.EditorTools.RoachVatBaker.Box;

namespace Game.Horde.EditorTools
{
    /// <summary>
    /// The horde's second cockroach (the user: a European one, not the Madagascar one): the German cockroach
    /// (Blattella germanica), built from boxes in code like <see cref="RoachVatBaker"/>. Smaller, slimmer and flatter
    /// than the Madagascar roach, pale amber-brown; a light shield over the head with two dark stripes along it, wings
    /// lying flat over the whole back with a seam down the middle, two tail prongs (cerci), feelers longer than the body,
    /// long thin spiny legs. The same clips as the Madagascar roach: run, attack, idle, fall, and the corpse on its back.
    /// Writes Assets/Game/Horde/Art/GermanRoachHordeArtConfig and its mesh, VAT, palette and material.
    /// </summary>
    public static class GermanRoachVatBaker
    {
        public const string CONFIG_PATH = HordeVatBaker.OUTPUT_FOLDER + "/GermanRoachHordeArtConfig.asset";
        private const string PREFIX = HordeVatBaker.OUTPUT_FOLDER + "/";
        private const string BASE_MATERIAL = HordeVatBaker.OUTPUT_FOLDER + "/MT_HordeRoach.mat";
        private const float FRAME_RATE = 30f;

        private const int RUN = 12, ATTACK = 14, IDLE = 24, FALL = 14;
        private const int SWATCHES = 8;
        private const int EYE = 7;

        // Swatches: 0 wings, 1 the wing seam and tips, 2 the shield, 3 legs, 4 feelers, 5 the shield's stripes,
        // 6 head and tail prongs, 7 eyes. Alpha: wetness (the horde shader's gloss), as the Madagascar roach's.
        private static readonly Color[] Palette =
        {
            // Darker than at first (the user: far too light): a dirty chestnut-ginger, still lighter than the Madagascar roach.
            new(0.32f, 0.16f, 0.05f, 0.6f),  // 0 wings: greasy dark ginger
            new(0.16f, 0.075f, 0.025f, 0.6f),// 1 the seam where the wings meet, their darker tips
            new(0.38f, 0.24f, 0.11f, 0.5f),  // 2 the shield: dirty tan
            new(0.26f, 0.15f, 0.06f, 0.4f),  // 3 legs and their spines
            new(0.2f, 0.11f, 0.045f, 0.4f),  // 4 feelers
            new(0.06f, 0.03f, 0.015f, 0.8f), // 5 the shield's two dark stripes
            new(0.22f, 0.12f, 0.045f, 0.5f), // 6 head and tail prongs
            new(0.03f, 0.025f, 0.02f, 1f)    // 7 eyes: dark, glossy
        };

        [MenuItem("Tools/Horde/Bake German Roach VAT")]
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
                    RoachVatBaker.Build(Pose(clip, t), out Vector3[] p, out Vector3[] n);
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

            RoachVatBaker.Build(Pose(3, 1f), out Vector3[] corpsePos, out Vector3[] corpseNrm);

            var uv = new Vector2[vertexCount];
            var ids = new Vector2[vertexCount];
            for (int b = 0; b < boxes; b++)
                for (int k = 0; k < 24; k++)
                {
                    int v = b * 24 + k;
                    uv[v] = new Vector2((first[b].Swatch + 0.5f) / SWATCHES, 0.5f);
                    ids[v] = new Vector2(v, 0f);
                }
            int[] indices = RoachVatBaker.Indices(boxes);
            Vector3 a = pos[indices[0]], b0 = pos[indices[1]], c0 = pos[indices[2]];
            if (Vector3.Dot(Vector3.Cross(b0 - a, c0 - a), nrm[indices[0]]) < 0f)
                for (int i = 0; i < indices.Length; i += 3)
                    (indices[i + 1], indices[i + 2]) = (indices[i + 2], indices[i + 1]);

            Mesh crowd = CrowdVatBaker.BuildMesh("SM_HordeGermanRoach", pos, nrm, uv, ids, indices);
            crowd.bounds = bounds;
            crowd = CrowdVatBaker.SaveOrReplace(crowd, PREFIX + "SM_HordeGermanRoach.asset");
            Mesh corpse = CrowdVatBaker.SaveOrReplace(
                CrowdVatBaker.BuildMesh("SM_HordeGermanRoach_Corpse", corpsePos, corpseNrm, uv, ids, indices),
                PREFIX + "SM_HordeGermanRoach_Corpse.asset");

            Texture2D vat = CrowdVatBaker.BuildVat("T_HordeGermanRoach_VAT", pixels, vertexCount, frames);
            vat = CrowdVatBaker.SaveOrReplace(vat, PREFIX + "T_HordeGermanRoach_VAT.asset");

            var palette = new Texture2D(SWATCHES, 1, TextureFormat.RGBA32, false)
            {
                name = "T_HordeGermanRoach_Palette", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            palette.SetPixels(Palette);
            palette.Apply(false, false);
            palette = CrowdVatBaker.SaveOrReplace(palette, PREFIX + "T_HordeGermanRoach_Palette.asset");

            // The material: the Madagascar roach's (oily sheen in patches, dark eyes), with its own palette and VAT.
            Material material = AssetDatabase.LoadAssetAtPath<Material>(PREFIX + "MT_HordeGermanRoach.mat");
            if (material == null)
            {
                Material roach = AssetDatabase.LoadAssetAtPath<Material>(BASE_MATERIAL);
                material = roach != null ? new Material(roach) : new Material(Shader.Find("Game/HordeVAT"));
                AssetDatabase.CreateAsset(material, PREFIX + "MT_HordeGermanRoach.mat");
            }
            material.SetColor("_Color", Color.white);
            material.SetFloat("_HueRange", 0.03f);
            material.SetFloat("_SatRange", 0.15f);
            material.SetFloat("_Smoothness", 0.66f);
            material.SetFloat("_Gloss", 0.55f);
            material.SetFloat("_Specular", 0.22f);
            material.SetFloat("_SheenSpots", 1f);
            material.SetColor("_EyeColor", Color.black);
            material.SetFloat("_SelfLit", 0.12f);
            material.SetFloat("_HordeSizeRange", 0.16f);
            material.SetTexture("_MainTex", palette);
            material.SetTexture("_EmissionMap", null);
            material.SetTexture("_HordeVat", vat);
            material.SetFloat("_HordeVatFrames", frames);
            material.SetFloat("_HordeScale", 1f);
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
            // Start from the Madagascar roach's config (blood, acid, tints), then this roach's own art.
            var madagascar = AssetDatabase.LoadAssetAtPath<HordeArtConfig>(RoachVatBaker.CONFIG_PATH);
            if (madagascar != null)
            {
                config.kindTints = madagascar.kindTints;
                config.kindEmission = madagascar.kindEmission;
                config.acidMesh = madagascar.acidMesh;
                config.acidSize = madagascar.acidSize;
                config.acidColor = madagascar.acidColor;
                config.acidEmission = madagascar.acidEmission;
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
            config.bodyScale = 0.4f / 2.6f;    // flatter than the Madagascar roach: mouth, chest and aim point lower
            config.runClipSpeed = 0f;
            config.reachScale = 1f;
            var shell = new Color32[] { new(107, 66, 28, 255), new(92, 56, 24, 255), new(128, 92, 48, 255) };
            var dark = new Color32[] { new(61, 36, 15, 255), new(46, 28, 12, 255) };
            config.tornSkins = new HordeTornSkins { head = dark, torso = shell, arms = dark, legs = dark };
            EditorUtility.SetDirty(config);
            CrowdVatBaker.SetNotReadable(crowd);
            CrowdVatBaker.SetNotReadable(corpse);
            CrowdVatBaker.SetNotReadable(vat);
            AssetDatabase.SaveAssets();
            return $"German roach baked: {boxes} boxes, {vertexCount} vertices, {indices.Length / 3} triangles, {frames} frames; bounds {bounds.size:F2} -> {CONFIG_PATH}";
        }

        // ------------------------------------------------------------------ the roach, posed

        /// <param name="clip">0 run, 1 attack, 2 idle, 3 fall.</param>
        /// <param name="t">0..1 through the clip.</param>
        private static List<Box> Pose(int clip, float t)
        {
            float tau = Mathf.PI * 2f;
            float bob = 0f, pitch = 0f, roll = 0f, lift = 0f, forward = 0f, yaw = 0f;
            switch (clip)
            {
                // A quick, low scuttle: little bob, a nervous side-to-side.
                case 0: bob = 0.01f * Mathf.Sin(t * tau * 2f); yaw = 4f * Mathf.Sin(t * tau); break;
                case 1:
                    float lunge = Mathf.Sin(t * tau);
                    pitch = 12f * Mathf.Max(0f, lunge); forward = 0.14f * Mathf.Max(0f, lunge); bob = 0.02f * Mathf.Max(0f, -lunge);
                    break;
                case 2: bob = 0.004f * Mathf.Sin(t * tau); break;
                case 3:
                    float k = Mathf.SmoothStep(0f, 1f, t);
                    roll = 180f * k;
                    lift = 0.4f * (1f - Mathf.Cos(k * Mathf.PI)) * 0.5f + 0.1f * Mathf.Sin(k * Mathf.PI);
                    break;
            }
            Quaternion body = Quaternion.Euler(-pitch, yaw, roll);
            Vector3 origin = new(0f, bob + lift, forward);
            Vector3 P(Vector3 local) => origin + body * local;

            var parts = new List<Box>(80);
            void Add(Vector3 local, Vector3 size, int swatch) =>
                parts.Add(new Box { Centre = P(local), Rotation = body, Size = size, Swatch = swatch });

            // A low dome: layers stepping in as they go up, straight boxes only (as the Madagascar roach).
            // smooth: every layer the piece's full depth, so pieces in a row join into one smooth surface (the wings),
            // not rings with gaps between them (the Madagascar roach's abdomen).
            void Dome(float bottom, float z, float width, float height, float depth, int swatch, bool smooth = false)
            {
                float[] wf = { 1f, 0.84f, 0.6f, 0.32f };
                float[] hf = { 0.45f, 0.25f, 0.18f, 0.12f };
                float[] df = smooth ? new[] { 1f, 1f, 1f, 1f } : new[] { 1f, 0.97f, 0.93f, 0.86f };
                float y = bottom;
                for (int l = 0; l < wf.Length; l++)
                {
                    float h = height * hf[l];
                    Add(new Vector3(0f, y + h * 0.5f, z), new Vector3(width * wf[l], h, depth * df[l]), swatch);
                    y += h;
                }
            }

            const float BOTTOM = 0.09f;

            // The shield (pronotum) over the head: a pale oval with two dark stripes along it, the German roach's mark.
            const float SHIELD_Z = 0.42f, SHIELD_H = 0.13f, SHIELD_D = 0.28f;
            Dome(BOTTOM, SHIELD_Z, 0.44f, SHIELD_H, SHIELD_D, 2);
            Dome(BOTTOM, 0.6f, 0.3f, 0.09f, 0.08f, 2);   // its rounded front, over the head
            for (int s = -1; s <= 1; s += 2)
            {
                // A box through the dome, a hair proud of its top: shows as a dark stripe on the upper layers.
                float top = BOTTOM + SHIELD_H + 0.006f;
                Add(new Vector3(s * 0.072f, (BOTTOM + top) * 0.5f, SHIELD_Z - 0.01f),
                    new Vector3(0.042f, top - BOTTOM, SHIELD_D * 0.84f), 5);
            }

            // The head, tucked under the shield, and its eyes.
            Add(new Vector3(0f, 0.08f, 0.62f), new Vector3(0.15f, 0.07f, 0.09f), 6);
            Add(new Vector3(-0.055f, 0.095f, 0.655f), new Vector3(0.05f, 0.045f, 0.04f), EYE);
            Add(new Vector3(0.055f, 0.095f, 0.655f), new Vector3(0.05f, 0.045f, 0.04f), EYE);

            // The wings: lying flat over the whole back from the shield to past the tail, widest in the middle, a
            // rounded tip, a dark seam down the middle where they meet.
            float[] wingW = { 0.44f, 0.46f, 0.47f, 0.47f, 0.46f, 0.44f, 0.41f, 0.36f, 0.29f, 0.19f };
            float[] wingH = { 0.15f, 0.155f, 0.155f, 0.15f, 0.145f, 0.14f, 0.13f, 0.115f, 0.1f, 0.08f };
            for (int r = 0; r < wingW.Length; r++)
            {
                float z = 0.22f - r * 0.12f;
                float bottom = BOTTOM - r * 0.003f;
                int swatch = r >= wingW.Length - 2 ? 1 : 0;
                Dome(bottom, z, wingW[r], wingH[r], 0.125f, swatch, true);
                float top = bottom + wingH[r] + 0.005f;
                Add(new Vector3(0f, (bottom + top) * 0.5f, z), new Vector3(0.022f, top - bottom, 0.125f), 1);
            }

            // The tail prongs (cerci), peeking out under the wing tips.
            for (int s = -1; s <= 1; s += 2)
                RoachVatBaker.Segment(parts, P(new Vector3(s * 0.04f, 0.09f, -0.9f)), P(new Vector3(s * 0.09f, 0.11f, -1.08f)), 0.022f, 6);

            // Feelers: thin and longer than the body, swept out and up, twitching.
            for (int s = -1; s <= 1; s += 2)
            {
                float speed = clip == 1 ? 3f : clip == 0 ? 2f : 1f;
                float sway = Mathf.Sin(t * tau * speed + (s > 0 ? 1.3f : 0f))
                             + 0.8f * Mathf.Sign(Mathf.Sin(t * tau * (speed * 3f + 2f) + s * 2.1f)) * Mathf.Abs(Mathf.Sin(t * tau * 5f + s));
                Vector3 baseAt = new(s * 0.045f, 0.1f, 0.66f);
                Vector3 dir = new Vector3(s * (0.32f + 0.12f * sway), 0.2f + 0.1f * Mathf.Cos(t * tau * speed), 1f).normalized;
                if (clip == 3)
                    dir = Vector3.Slerp(dir, new Vector3(s * 0.8f, -0.4f, 0.4f).normalized, t);
                // Two pieces, the outer one bending back a little: long feelers don't read as sticks.
                Vector3 mid = baseAt + dir * 0.85f;
                Vector3 tipDir = (dir + new Vector3(s * 0.25f, -0.15f, -0.1f)).normalized;
                RoachVatBaker.Segment(parts, P(baseAt), P(mid), 0.012f, 4);
                RoachVatBaker.Segment(parts, P(mid), P(mid + tipDir * 0.85f), 0.01f, 4);
            }

            // Legs: three a side, long and thin, the back pair sweeping far back. Tripod gait, a longer stride.
            float[] hipZ = { 0.36f, 0.16f, -0.04f };
            float[] footZ = { 0.62f, 0.12f, -0.66f };
            for (int s = -1; s <= 1; s += 2)
                for (int k = 0; k < 3; k++)
                {
                    Vector3 hip = new(s * 0.16f, 0.1f, hipZ[k]);
                    Vector3 foot = new(s * (0.48f + 0.07f * k), 0f, footZ[k]);
                    int group = (k + (s > 0 ? 1 : 0)) % 2;
                    switch (clip)
                    {
                        case 0:
                        {
                            float ph = Mathf.Repeat(t + group * 0.5f, 1f);
                            const float stride = 0.38f;
                            if (ph < 0.5f)
                            {
                                float u = ph / 0.5f;
                                foot.z += Mathf.Lerp(-stride * 0.5f, stride * 0.5f, u);
                                foot.y += 0.1f * Mathf.Sin(u * Mathf.PI);
                            }
                            else
                                foot.z += Mathf.Lerp(stride * 0.5f, -stride * 0.5f, (ph - 0.5f) / 0.5f);
                            break;
                        }
                        case 1:
                            if (k == 0)
                            {
                                float up = Mathf.Max(0f, Mathf.Sin(t * tau));
                                foot += new Vector3(-s * 0.15f * up, 0.3f * up, 0.15f * up);
                            }
                            break;
                        case 2:
                            foot.z += 0.015f * Mathf.Sin(t * tau * 2f + k + s);
                            break;
                        case 3:
                        {
                            float c = Mathf.SmoothStep(0f, 1f, t);
                            Vector3 curled = new(s * 0.24f, 0.36f, hipZ[k] + (footZ[k] - hipZ[k]) * 0.3f);
                            foot = Vector3.Lerp(foot, curled, c);
                            foot.x += s * 0.06f * Mathf.Sin(t * tau * 3f + k) * (1f - c * 0.5f);
                            break;
                        }
                    }
                    Vector3 knee = (hip + foot) * 0.5f + new Vector3(s * 0.08f, 0.13f, 0f);
                    if (clip != 3)
                        foot.y -= bob;
                    RoachVatBaker.Segment(parts, P(hip), P(knee), 0.04f, 3);
                    RoachVatBaker.Segment(parts, P(knee), P(foot), 0.028f, 3);
                    // Spines down the shin: the German roach's legs bristle with them.
                    for (int sp = 1; sp <= 4; sp++)
                    {
                        Vector3 at = Vector3.Lerp(knee, foot, sp * 0.19f);
                        Vector3 tip = at + new Vector3(s * 0.06f, 0.02f, -0.045f);
                        RoachVatBaker.Segment(parts, P(at), P(tip), 0.01f, 3);
                    }
                }

            return parts;
        }
    }
}
