using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The look of <see cref="SpiderBoss"/> (the user: like a karakurt - a widow): a small rounded cephalothorax with
    /// fangs, a big round glossy black abdomen with red spots - their voxel grids (VoxelChunkMesh.FromGrid, Game/Voxel:
    /// alpha under 255 is wet - the gloss) and how the fangs work.
    /// </summary>
    public static class SpiderLookUseCase
    {
        public const float VOXEL = 0.1f;                  // m, the body's voxels
        public static readonly Vector3 ABDOMEN_AT = new(0f, 0.4f, -1.15f);   // its middle, in the body's space
        public static readonly Vector3 ABDOMEN_R = new(0.8f, 0.68f, 0.92f);  // its half sizes, m (the user: a little smaller)
        public static readonly Vector3 THORAX_AT = new(0f, 0f, 0.45f);
        public static readonly Vector3 THORAX_R = new(0.5f, 0.3f, 0.6f);
        public static readonly Color32 BLACK = new(14, 12, 14, 120);   // glossy: wet 0.53
        public static readonly Color32 BLACK_DULL = new(20, 18, 20, 200);
        public static readonly Color32 RED = new(235, 36, 20, 255);   // dry: the wet darkening dimmed the spots

        // The karakurt's 13 red spots: (across -1..1, along -1..1 back to front) over the abdomen's top and flanks.
        private static readonly Vector2[] SPOTS =
        {
            new(0f, 0.7f), new(-0.45f, 0.55f), new(0.45f, 0.55f),
            new(-0.25f, 0.2f), new(0.25f, 0.2f), new(-0.75f, 0.15f), new(0.75f, 0.15f),
            new(0f, -0.15f), new(-0.5f, -0.3f), new(0.5f, -0.3f),
            new(-0.25f, -0.6f), new(0.25f, -0.6f), new(0f, -0.85f)
        };
        public const float SPOT_RADIUS = 0.13f;           // m: round dots apart, not one smear

        // ---- The fangs (the user: add fangs - the old stubs hardly showed): two big chelicerae from under the front of
        // the head, going down and forward in steps, each ending in a glossy dark red fang hooked inward ----
        public const int FANG_W = 3, FANG_H = 8, FANG_L = 6;   // voxels
        public const float FANG_OPEN = 16f;                    // deg they open at most
        public const float FANG_RATE = 2.6f;                   // 1/s, the working
        public static readonly Color32 FANG_TIP = new(120, 12, 10, 150);

        /// <summary>The abdomen: a voxel ellipsoid, glossy black, the red spots on its back and flanks.</summary>
        public static Color32[,,] Abdomen(out Vector3 origin)
        {
            Color32[,,] grid = Ellipsoid(ABDOMEN_R, out origin);
            int nx = grid.GetLength(0), ny = grid.GetLength(1), nz = grid.GetLength(2);
            for (int x = 0; x < nx; x++)
            for (int y = 0; y < ny; y++)
            for (int z = 0; z < nz; z++)
            {
                if (grid[x, y, z].a == 0)
                    continue;
                Vector3 p = origin + (new Vector3(x, y, z) + Vector3.one * 0.5f) * VOXEL; // from the middle
                if (p.y < -ABDOMEN_R.y * 0.15f)
                    continue; // the spots are on the back and flanks only
                // The spot's centre on the shell: its (across, along) on the top, raised onto the ellipsoid.
                foreach (Vector2 s in SPOTS)
                {
                    float sx = s.x * ABDOMEN_R.x * 0.95f, sz = s.y * ABDOMEN_R.z * 0.95f;
                    float k = 1f - (sx * sx) / (ABDOMEN_R.x * ABDOMEN_R.x) - (sz * sz) / (ABDOMEN_R.z * ABDOMEN_R.z);
                    var centre = new Vector3(sx, ABDOMEN_R.y * Mathf.Sqrt(Mathf.Max(0f, k)), sz);
                    if ((p - centre).sqrMagnitude < SPOT_RADIUS * SPOT_RADIUS)
                    {
                        grid[x, y, z] = RED;
                        break;
                    }
                }
            }
            return grid;
        }

        /// <summary>
        /// A chelicera with its fang for the <paramref name="side"/> (-1 left, 1 right): a 3x3 column from the root down,
        /// a voxel further forward every two layers; the fang one voxel thick on the inner side, forward, then hooked back
        /// and in.
        /// </summary>
        public static Color32[,,] Fang(int side)
        {
            var grid = new Color32[FANG_W, FANG_H, FANG_L];
            for (int y = 3; y < FANG_H; y++)
            {
                int z0 = (FANG_H - 1 - y) / 2;
                for (int x = 0; x < FANG_W; x++)
                for (int z = z0; z < z0 + 3 && z < FANG_L; z++)
                    grid[x, y, z] = BLACK;
            }
            int inner = side < 0 ? FANG_W - 1 : 0;
            int across = side < 0 ? FANG_W - 2 : 1;
            grid[inner, 2, 4] = FANG_TIP;
            grid[inner, 2, 5] = FANG_TIP;
            grid[inner, 1, 5] = FANG_TIP;
            grid[inner, 0, 4] = FANG_TIP;
            grid[across, 0, 4] = FANG_TIP;
            return grid;
        }

        /// <summary>The fangs opening and shutting slowly, a little out of step with each other, at time <paramref name="t"/>.</summary>
        public static void FangTurns(float t, out Quaternion left, out Quaternion right)
        {
            float open = (Mathf.Sin(t * FANG_RATE) * 0.5f + 0.5f) * FANG_OPEN;
            float other = (Mathf.Sin(t * FANG_RATE + 0.6f) * 0.5f + 0.5f) * FANG_OPEN;
            left = Quaternion.Euler(-open * 0.3f, 0f, -open);
            right = Quaternion.Euler(-other * 0.3f, 0f, other);
        }

        /// <summary>A voxel ellipsoid of half sizes r (m), glossy black, the underside a little duller; origin: its grid's min corner from its middle.</summary>
        public static Color32[,,] Ellipsoid(Vector3 r, out Vector3 origin)
        {
            int nx = Mathf.CeilToInt(r.x * 2f / VOXEL), ny = Mathf.CeilToInt(r.y * 2f / VOXEL), nz = Mathf.CeilToInt(r.z * 2f / VOXEL);
            origin = -new Vector3(nx, ny, nz) * (VOXEL * 0.5f);
            var grid = new Color32[nx, ny, nz];
            for (int x = 0; x < nx; x++)
            for (int y = 0; y < ny; y++)
            for (int z = 0; z < nz; z++)
            {
                Vector3 p = origin + (new Vector3(x, y, z) + Vector3.one * 0.5f) * VOXEL;
                float d = (p.x * p.x) / (r.x * r.x) + (p.y * p.y) / (r.y * r.y) + (p.z * p.z) / (r.z * r.z);
                if (d <= 1f)
                    grid[x, y, z] = y < ny / 3 ? BLACK_DULL : BLACK; // the underside a little duller
            }
            return grid;
        }

        /// <summary>Every voxel of the grid set to <paramref name="c"/>.</summary>
        public static void Fill(Color32[,,] grid, Color32 c)
        {
            for (int x = 0; x < grid.GetLength(0); x++)
            for (int y = 0; y < grid.GetLength(1); y++)
            for (int z = 0; z < grid.GetLength(2); z++)
                grid[x, y, z] = c;
        }

        // ---- The whole spider put together under its root (SpiderInstaller): the voxel body, the fangs, the eyes and
        // their glare, eight long thin legs ----

        private static readonly Color SKIN = new(0.035f, 0.03f, 0.035f);   // a widow's black
        private static readonly Color CLAWS = new(0.05f, 0.05f, 0.05f);
        private static readonly Color EYES = new(1f, 0.04f, 0.02f);
        private const float REST_OUT = 1.12f;   // the rest spots a little further out (the user: put the feet further)

        /// <summary>
        /// Builds the spider's look under <paramref name="root"/> (its parts and materials into <paramref name="parts"/>)
        /// and its eight legs, each knowing the legs either side of it, for a body <paramref name="bodyHeight"/> m up.
        /// </summary>
        public static SpiderLeg[] Build(Transform root, SpiderLookParts parts, float bodyHeight)
        {
            Material skin = NewMaterial(parts, SKIN, false, 0.75f);   // the legs: glossy black
            Material claws = NewMaterial(parts, CLAWS, false, 0.6f);
            Material eyes = NewMaterial(parts, EYES, true, 0.9f);

            Transform look = new GameObject("Body").transform;
            look.SetParent(root, false);
            parts.body = look;
            Color32[,,] abdomen = Abdomen(out Vector3 abdomenOrigin);
            VoxelChunkMesh.FromGrid("Abdomen", abdomen, VOXEL, ABDOMEN_AT + abdomenOrigin, look);
            Cephalothorax(look);
            parts.fangL = FangPivot(look, -1);
            parts.fangR = FangPivot(look, 1);
            Eyes(look, eyes);
            // Their glow on what is in front of it (the user: brighter, bigger eyes).
            Light glare = new GameObject("EyeGlow").AddComponent<Light>();
            glare.transform.SetParent(look, false);
            glare.transform.localPosition = new Vector3(0f, 0.25f, 2.3f); // ahead, off its own body
            glare.type = LightType.Point;
            glare.color = EYES;
            glare.intensity = 2.5f;
            glare.range = 3.5f;
            glare.shadows = LightShadows.None;

            var legsRoot = new GameObject("Legs").transform;
            legsRoot.SetParent(root, false);
            float h = bodyHeight;
            // Eight legs from the cephalothorax's sides, long (the user: much longer): the first and the last pairs the
            // longest, as a widow's. The rest spots fan out round the body ~30-50 deg apart as seen from the hips, so the
            // feet's sweeps never meet. A wave gait (the user: on a house it stood on 1-2 feet): one leg lifts every eighth
            // of the cycle, each side back to front (L4 L3 L2 L1, the right half a cycle and a beat on), so at most three
            // are up and five or more stand: the phase in the gait cycle each foot lifts at.
            SpiderLeg[] legs =
            {
                Leg(legsRoot, -1, 0.85f, new Vector3(-2.6f, -h, 3.8f), 0.75f, skin, claws, 2.7f, 3.1f),
                Leg(legsRoot, 1, 0.85f, new Vector3(2.6f, -h, 3.8f), 0.375f, skin, claws, 2.7f, 3.1f),
                Leg(legsRoot, -1, 0.6f, new Vector3(-3.7f, -h, 1.6f), 0.5f, skin, claws, 2.3f, 2.6f),
                Leg(legsRoot, 1, 0.6f, new Vector3(3.7f, -h, 1.6f), 0.125f, skin, claws, 2.3f, 2.6f),
                Leg(legsRoot, -1, 0.3f, new Vector3(-3.5f, -h, -1.4f), 0.25f, skin, claws, 2.2f, 2.5f),
                Leg(legsRoot, 1, 0.3f, new Vector3(3.5f, -h, -1.4f), 0.875f, skin, claws, 2.2f, 2.5f),
                Leg(legsRoot, -1, 0.05f, new Vector3(-2.5f, -h, -3.6f), 0f, skin, claws, 2.6f, 3.0f),
                Leg(legsRoot, 1, 0.05f, new Vector3(2.5f, -h, -3.6f), 0.625f, skin, claws, 2.6f, 3.0f),
            };
            // Each knows the legs either side of it on its side, to keep off them.
            for (int i = 0; i < legs.Length; i++)
            {
                legs[i].Ahead = i >= 2 ? legs[i - 2] : null;
                legs[i].Behind = i + 2 < legs.Length ? legs[i + 2] : null;
            }
            return legs;
        }

        // A leg from the cephalothorax's flank at z.
        private static SpiderLeg Leg(Transform parent, int side, float z, Vector3 rest, float phase, Material skin, Material claws,
            float femur, float tibia) =>
            new(parent, new Vector3(side * (THORAX_R.x - 0.05f), THORAX_AT.y, z),
                new Vector3(rest.x * REST_OUT, rest.y, rest.z * REST_OUT), phase, skin, claws, femur, tibia, 0.5f);

        // The cephalothorax and the head in front of it (one rounded piece), the waist to the abdomen.
        private static void Cephalothorax(Transform parent)
        {
            Color32[,,] grid = Ellipsoid(THORAX_R, out Vector3 origin);
            VoxelChunkMesh.FromGrid("Cephalothorax", grid, VOXEL, THORAX_AT + origin, parent);

            // The waist (pedicel): a short narrow neck between the two.
            var waist = new Color32[2, 2, 3];
            Fill(waist, BLACK_DULL);
            VoxelChunkMesh.FromGrid("Waist", waist, VOXEL, new Vector3(-0.1f, 0f, THORAX_AT.z - THORAX_R.z - 0.25f), parent);
        }

        // A chelicera hangs from a pivot at its root under the front of the head, a little apart, and works slowly open
        // and shut (SpiderLegsBehaviour).
        private static Transform FangPivot(Transform parent, int side)
        {
            Color32[,,] grid = Fang(side);
            var pivot = new GameObject(side < 0 ? "FangL" : "FangR").transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = new Vector3(side * 0.17f, THORAX_AT.y - 0.08f, THORAX_AT.z + THORAX_R.z - 0.3f);
            VoxelChunkMesh.FromGrid("Chelicera", grid, VOXEL, new Vector3(-FANG_W * 0.5f, -FANG_H, 0f) * VOXEL, pivot);
            return pivot;
        }

        // Eight eyes: two rows of four on the front of the head, glowing red, the middle pair the biggest.
        private static void Eyes(Transform parent, Material eyes)
        {
            float front = THORAX_AT.z + THORAX_R.z - 0.12f;
            float top = THORAX_AT.y + THORAX_R.y - 0.02f;
            float[] across = { -0.24f, -0.08f, 0.08f, 0.24f };
            for (int i = 0; i < 4; i++)
            {
                float big = i == 1 || i == 2 ? 0.1f : 0.07f;
                Box(parent, "Eye", new Vector3(across[i], top, front), Vector3.one * big, eyes);
                Box(parent, "Eye", new Vector3(across[i] * 1.15f, top - 0.1f, front + 0.06f), Vector3.one * 0.07f, eyes);
            }
        }

        private static Material NewMaterial(SpiderLookParts parts, Color color, bool glow, float smoothness)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(lit != null ? lit : Shader.Find("Standard")) { color = color };
            m.SetFloat("_Smoothness", smoothness);
            if (glow)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", color * 3f); // bright, still red (at 12 the bloom washed them white)
            }
            parts.materials.Add(m);
            return m;
        }

        private static void Box(Transform parent, string name, Vector3 at, Vector3 size, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyNow(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
        }

        // Destroy in Play (as ever); at once in edit mode, where Destroy is not allowed (the EditMode tests build one).
        private static void DestroyNow(Object o)
        {
            if (Application.isPlaying)
                Object.Destroy(o);
            else
                Object.DestroyImmediate(o);
        }

        /// <summary>The spider's look taken apart with it: its materials destroyed.</summary>
        public static void Release(SpiderLookParts parts)
        {
            foreach (Material m in parts.materials)
                DestroyNow(m);
            parts.materials.Clear();
        }
    }
}
