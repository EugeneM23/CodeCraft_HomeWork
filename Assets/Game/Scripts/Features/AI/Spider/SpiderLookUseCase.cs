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
    }
}
