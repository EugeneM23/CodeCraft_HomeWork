using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The look of a centipede (<see cref="CentipedeBoss"/>; the user: repulsive, as the roach): domes of boxes, the greasy shine in
    /// blotches, the twitching feelers.
    /// </summary>
    public static class CentipedeLookUseCase
    {
        public const int GREASE_SIZE = 32;   // px, the grease map's side

        // A dome of boxes (the roach's recipe): four layers, each narrower and shorter than the one under it.
        private static readonly float[] DOME_WIDTH = { 1f, 0.86f, 0.64f, 0.36f };
        private static readonly float[] DOME_HEIGHT = { 0.48f, 0.24f, 0.17f, 0.11f };
        private static readonly float[] DOME_DEPTH = { 1f, 0.97f, 0.92f, 0.84f };

        public static int DomeLayers => DOME_WIDTH.Length;

        /// <summary>
        /// Layer <paramref name="layer"/> of a dome: its box's middle and size; <paramref name="y"/> (from the dome's
        /// bottom) is moved up to the next layer's bottom.
        /// </summary>
        public static void DomeLayer(int layer, float z, float width, float height, float depth, ref float y, out Vector3 at, out Vector3 size)
        {
            float h = height * DOME_HEIGHT[layer];
            at = new Vector3(0f, y + h * 0.5f, z);
            size = new Vector3(width * DOME_WIDTH[layer], h, depth * DOME_DEPTH[layer]);
            y += h;
        }

        /// <summary>
        /// Greasy shine in blotches: the smoothness (alpha) of the grease map's pixel, from a noise, so each face has wet
        /// smears and dull skin rather than an even plastic gloss.
        /// </summary>
        public static float GreaseAlpha(int x, int y)
        {
            float n = Mathf.PerlinNoise(x * 0.17f + 5.3f, y * 0.17f + 1.7f) * 0.7f + Mathf.PerlinNoise(x * 0.43f, y * 0.43f + 9f) * 0.3f;
            float wet = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.36f, 0.6f, n));
            return Mathf.Lerp(0.45f, 1f, wet);
        }

        /// <summary>
        /// Feelers in two joints (the user: they must twitch): a base swinging slowly, a tip flicking nervously - sudden
        /// flicks on top of a quick tremble. The turns of the feeler on <paramref name="side"/> (-1, 1) at time <paramref name="t"/>.
        /// </summary>
        public static void FeelerTurns(float t, float side, out Quaternion root, out Quaternion tip)
        {
            float seed = side > 0f ? 11.3f : 3.7f;
            float yaw = 28f * side + (Mathf.PerlinNoise(t * 1.3f, seed) - 0.5f) * 50f;
            float pitch = -12f + (Mathf.PerlinNoise(seed, t * 1.1f) - 0.5f) * 40f;
            root = Quaternion.Euler(pitch, yaw, 0f);
            float flick = Mathf.PerlinNoise(t * 4.5f, seed * 2f) > 0.68f ? Mathf.Sin(t * 40f + seed) * 35f : 0f;
            tip = Quaternion.Euler(Mathf.Sin(t * 9f + seed) * 8f + flick, (Mathf.PerlinNoise(t * 3f, seed + 5f) - 0.5f) * 60f, 0f);
        }

        // ---- The whole centipede put together under its root (CentipedeInstaller) ----

        private const int SEGMENTS = CentipedeBodyUseCase.SEGMENTS;
        private const float GAP = CentipedeBodyUseCase.GAP;

        private static readonly Color PLATE_DARK = new(0.07f, 0.02f, 0.02f); // the joints between the plates, near black
        private static readonly Color HEAD = new(0.3f, 0.04f, 0.03f);
        private static readonly Color LEGS = new(0.85f, 0.5f, 0.1f);        // the scolopendra's yellow legs
        private static readonly Color FLESH = new(0.62f, 0.5f, 0.34f);      // the pale soft skin showing between the plates, underneath
        private static readonly Color FANGS = new(0.05f, 0.04f, 0.03f);
        private static readonly Color EYES = new(1f, 0.15f, 0.05f);          // the spider's burning red

        /// <summary>The greasy shine's map (alpha: smoothness in blotches), made once and shared by every centipede.</summary>
        public static Texture2D GreaseMap()
        {
            const int size = GREASE_SIZE;
            var map = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "CentipedeGrease", wrapMode = TextureWrapMode.Repeat };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = new Color(0f, 0f, 0f, GreaseAlpha(x, y));
            map.SetPixels(px);
            map.Apply();
            return map;
        }

        /// <summary>
        /// Builds the centipede's cubes under its root (<paramref name="c"/>: the head, the segments with their leg pieces
        /// and the soft links, the tail's legs; the feelers and the materials it made), its greasy plates shining by
        /// <paramref name="grease"/>.
        /// </summary>
        public static void Build(CentipedeBodyState c, Texture2D grease)
        {
            Transform root = c.root;
            Material joint = Greasy(c, grease, PLATE_DARK, 0.97f); // slimy (the user: wet)
            Material flesh = Greasy(c, grease, FLESH, 1f); // wet through
            Material link = Greasy(c, grease, new Color(0.3f, 0.07f, 0.05f), 1f); // the soft rings between the plates: dark, slick
            Material head = Greasy(c, grease, HEAD, 0.95f); // a greasy shine, in smears
            Material legs = NewMaterial(c, LEGS, 0.25f);
            Material fangs = NewMaterial(c, FANGS, 0.6f);

            c.head = new GameObject("Head").transform;
            c.head.SetParent(root, false);
            Dome(c.head, 0f, -0.12f, 0.95f, 0.45f, 0.7f, head);
            Dome(c.head, 0.42f, -0.08f, 0.7f, 0.32f, 0.25f, head);
            // The forcipules: two hooked fangs curling in at the front.
            Box(c.head, new Vector3(-0.28f, -0.1f, 0.62f), new Vector3(0.12f, 0.12f, 0.45f), fangs);
            Box(c.head, new Vector3(0.28f, -0.1f, 0.62f), new Vector3(0.12f, 0.12f, 0.45f), fangs);
            Box(c.head, new Vector3(-0.17f, -0.1f, 0.86f), new Vector3(0.22f, 0.1f, 0.1f), fangs);
            Box(c.head, new Vector3(0.17f, -0.1f, 0.86f), new Vector3(0.22f, 0.1f, 0.1f), fangs);
            // Burning eyes, as the spider's (the user): glowing red cubes on the front of the head and their glare ahead.
            Material eyes = NewMaterial(c, EYES, 0.9f);
            eyes.EnableKeyword("_EMISSION");
            eyes.SetColor("_EmissionColor", EYES * 12f);
            Box(c.head, new Vector3(-0.19f, 0.1f, 0.56f), Vector3.one * 0.14f, eyes);
            Box(c.head, new Vector3(0.19f, 0.1f, 0.56f), Vector3.one * 0.14f, eyes);
            Box(c.head, new Vector3(-0.32f, 0.04f, 0.5f), Vector3.one * 0.09f, eyes);
            Box(c.head, new Vector3(0.32f, 0.04f, 0.5f), Vector3.one * 0.09f, eyes);
            Light glare = new GameObject("EyeGlow").AddComponent<Light>();
            glare.transform.SetParent(c.head, false);
            glare.transform.localPosition = new Vector3(0f, 0.15f, 0.95f);
            glare.type = LightType.Point;
            glare.color = EYES;
            glare.intensity = 5f;
            glare.range = 5f;
            glare.shadows = LightShadows.None;
            // Long feelers, swept forward and out.
            Feeler(c, -1f, legs);
            Feeler(c, 1f, legs);

            c.segments = new CentipedeBoss.Segment[SEGMENTS];
            for (int i = 0; i < SEGMENTS; i++)
            {
                var s = new CentipedeBoss.Segment { Root = new GameObject("Segment" + i).transform };
                s.Root.SetParent(root, false);
                float taper = CentipedeBodyUseCase.Taper(i);
                // Each plate its own shade of red and its own shine: not a tidy toy (the user: repulsive).
                // Wet things look darker and deeper: the reds a shade darker and richer.
                Color shade = Color.Lerp(new Color(0.45f, 0.04f, 0.03f), new Color(0.3f, 0.03f, 0.03f), Random.value);
                Material plate = Greasy(c, grease, shade, Random.Range(0.94f, 1f)); // slimy, wet (the user)
                // A dome, not a slab (the user: not so flat, as the roach): layers stepping in as they go up.
                Dome(s.Root, 0f, -0.1f * taper, 1.05f * taper, 0.48f * taper, GAP * 0.92f, plate);
                Box(s.Root, new Vector3(0f, -0.13f * taper, 0f), new Vector3(0.9f * taper, 0.08f * taper, GAP * 1.0f), flesh);
                Box(s.Root, new Vector3(0f, 0.02f, -GAP * 0.48f), new Vector3(0.98f * taper, 0.27f * taper, GAP * 0.12f), joint);
                for (int side = 0; side < 2; side++)
                {
                    float sx = side == 0 ? -1f : 1f;
                    s.Upper[side] = LegPart(s.Root, legs, 0.075f);
                    s.Lower[side] = LegPart(s.Root, legs, 0.06f);
                    s.Upper[side].name = sx < 0f ? "LegL" : "LegR";
                }
                // The soft ring before it, set each frame between it and the one ahead.
                s.Link = new GameObject("Link" + i).transform;
                s.Link.SetParent(root, false);
                Dome(s.Link, 0f, -0.1f * taper, 0.88f * taper, 0.4f * taper, GAP * 0.55f, link);
                c.segments[i] = s;
            }
            // The tail: two long legs trailing behind (the scolopendra's terminal legs).
            Transform tail = c.segments[SEGMENTS - 1].Root;
            Box(tail, new Vector3(-0.3f, 0f, -0.75f), new Vector3(0.08f, 0.08f, 1.1f), legs);
            Box(tail, new Vector3(0.3f, 0f, -0.75f), new Vector3(0.08f, 0.08f, 1.1f), legs);
        }

        /// <summary>The feelers twitch at time <paramref name="t"/> (<see cref="FeelerTurns"/>).</summary>
        public static void Twitch(CentipedeBodyState c, float t)
        {
            for (int i = 0; i < c.feelers.Count; i++)
            {
                CentipedeBoss.Feeler f = c.feelers[i];
                FeelerTurns(t, f.Side, out Quaternion rootTurn, out Quaternion tipTurn);
                f.Root.localRotation = rootTurn;
                f.Tip.localRotation = tipTurn;
            }
        }

        /// <summary>The centipede's look taken apart with it: its materials destroyed.</summary>
        public static void Release(CentipedeBodyState c)
        {
            foreach (Material m in c.materials)
                DestroyNow(m);
            c.materials.Clear();
        }

        // A dome of boxes (the roach's recipe): four layers, each narrower and shorter than the one under it.
        private static void Dome(Transform parent, float z, float bottom, float width, float height, float depth, Material material)
        {
            float y = bottom;
            for (int l = 0; l < DomeLayers; l++)
            {
                DomeLayer(l, z, width, height, depth, ref y, out Vector3 at, out Vector3 size);
                Box(parent, at, size, material);
            }
        }

        // Feelers in two joints (the user: they must twitch): a base swinging slowly, a tip flicking nervously.
        private static void Feeler(CentipedeBodyState c, float side, Material material)
        {
            var f = new GameObject("Feeler").transform;
            f.SetParent(c.head, false);
            f.localPosition = new Vector3(0.22f * side, 0.1f, 0.55f);
            f.localRotation = Quaternion.Euler(-12f, 28f * side, 0f);
            Box(f, new Vector3(0f, 0f, 0.35f), new Vector3(0.055f, 0.055f, 0.7f), material);
            var tip = new GameObject("Tip").transform;
            tip.SetParent(f, false);
            tip.localPosition = new Vector3(0f, 0f, 0.7f);
            Box(tip, new Vector3(0f, 0f, 0.4f), new Vector3(0.04f, 0.04f, 0.8f), material);
            c.feelers.Add(new CentipedeBoss.Feeler { Root = f, Tip = tip, Side = side });
        }

        private static Transform LegPart(Transform parent, Material material, float thickness)
        {
            var pivot = new GameObject("Leg").transform;
            pivot.SetParent(parent, false);
            Box(pivot, new Vector3(0f, 0f, 0.5f), new Vector3(thickness, thickness, 1f), material);
            return pivot;
        }

        private static Material NewMaterial(CentipedeBodyState c, Color color, float smoothness)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(lit != null ? lit : Shader.Find("Standard")) { color = color };
            m.SetFloat("_Smoothness", smoothness);
            c.materials.Add(m);
            return m;
        }

        // Greasy shine in blotches (the user: repulsive, as the roach): the smoothness from the noise map, so each face has
        // wet smears and dull skin rather than an even plastic gloss.
        private static Material Greasy(CentipedeBodyState c, Texture2D grease, Color color, float smoothness)
        {
            Material m = NewMaterial(c, color, smoothness);
            m.SetTexture("_MetallicGlossMap", grease);
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_Smoothness", smoothness); // with the map: its alpha times this
            m.SetTextureScale("_BaseMap", new Vector2(Random.Range(0.6f, 1.4f), Random.Range(0.6f, 1.4f)));
            m.SetTextureOffset("_BaseMap", new Vector2(Random.value, Random.value));
            return m;
        }

        private static void Box(Transform parent, Vector3 at, Vector3 size, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyNow(go.GetComponent<Collider>());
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
    }
}
