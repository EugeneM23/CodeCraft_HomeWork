using System.Collections.Generic;
using Game.Voxels;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game
{
    /// <summary>
    /// Prototype: a big pond at the edge of the voxel sandbox (the user: water that moves like water, with waves, splashes
    /// and spray; a big pond somewhere at the map's edge). At the start a shallow bowl about 24 x 16 m is dug in open
    /// ground along the map's edge nearest the player's tank and filled with <see cref="VoxelWater"/>; the tank can drive
    /// into it and through it. Put up by code at the sandbox's start (the scene is not touched). Rain (SandboxRain, N)
    /// rings its surface. G throws a test splash where the camera looks.
    /// </summary>
    public sealed class SandboxPond : MonoBehaviour
    {
        private const float LONG = 24f;          // m, along the map's edge
        private const float SHORT = 16f;         // m, in from it
        private const float CELL = 0.2f;        // the water's columns (0.1 cost too much: the user's 150 fps)
        private const float BOWL_SLOPE = 12.5f;  // deg: banks the tank drives down and up; about 1 m deep in the middle (the user: the hull under, the turret out)
        private const float BOWL_STEP = 4f;      // m between the bowls dug along the long side
        private const float LEVEL_UNDER_GROUND = 0.05f;
        private const float MAP_HALF = 40f;      // the sandbox's map, SandboxHordeConfig mapMin/mapMax
        private const float EDGE_GAP = 4f;       // m of bank left between the pond and the map's edge
        private const float SPILL_ROOM = 2f;     // m of bank round the pond in the water's rectangle (its basin reaches 1.5 m past the pond)
        private const float DRIZZLE = 0.4f;      // rings a second per m² while it rains: a few, the bog stays still (the user)

        private VoxelWater _water;
        private VoxelRain _rain;

        /// <summary>The sandbox's pond, once it is dug (null before).</summary>
        public static VoxelWater Water { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
            Spawn();
        }

        private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) => Spawn();

        private static void Spawn()
        {
            var start = FindFirstObjectByType<VoxelSandboxStart>();
            if (start == null || FindFirstObjectByType<SandboxPond>() != null)
                return;
            new GameObject("[SandboxPond]").AddComponent<SandboxPond>();
        }

        /// <summary>A place along the map's edge: the pond's centre and its size (X, Z).</summary>
        private struct Spot
        {
            public Vector3 Centre;
            public Vector2 Size;
        }

        private System.Collections.IEnumerator Start()
        {
            var start = FindFirstObjectByType<VoxelSandboxStart>();
            Transform player = start != null && start.Vehicle != null ? start.Vehicle.transform : null;
            Vector3 origin = player != null ? player.position : Vector3.zero;

            // Every spot along the four edges, the long side along the edge, nearest the tank first (not under it).
            var spots = new List<Spot>();
            float inset = MAP_HALF - EDGE_GAP - SHORT * 0.5f;
            float run = MAP_HALF - EDGE_GAP - LONG * 0.5f;
            for (float a = -run; a <= run + 0.01f; a += 2f)
            {
                spots.Add(new Spot { Centre = new Vector3(-inset, 0f, a), Size = new Vector2(SHORT, LONG) });
                spots.Add(new Spot { Centre = new Vector3(inset, 0f, a), Size = new Vector2(SHORT, LONG) });
                spots.Add(new Spot { Centre = new Vector3(a, 0f, -inset), Size = new Vector2(LONG, SHORT) });
                spots.Add(new Spot { Centre = new Vector3(a, 0f, inset), Size = new Vector2(LONG, SHORT) });
            }
            spots.RemoveAll(s => Mathf.Abs(s.Centre.x - origin.x) < s.Size.x * 0.5f + 4f && Mathf.Abs(s.Centre.z - origin.z) < s.Size.y * 0.5f + 4f);
            spots.Sort((p, q) => Flat(p.Centre - origin).CompareTo(Flat(q.Centre - origin)));
            // A map that says where its pond goes (the village: PondSite) gets it there.
            var site = FindFirstObjectByType<PondSite>();
            if (site != null)
            {
                spots.Clear();
                spots.Add(new Spot { Centre = site.transform.position, Size = site.Size });
            }

            // The voxel ground gets its colliders after load: wait for it, then the first open spot (no house, wall or tree).
            Spot spot = default;
            float groundY = 0f;
            bool found = false;
            for (float t = 0f; t < 20f && !found; t += 0.5f)
            {
                foreach (Spot s in spots)
                    if (OpenGround(s.Centre, s.Size, out groundY))
                    {
                        spot = s;
                        found = true;
                        break;
                    }
                if (!found)
                    yield return new WaitForSeconds(0.5f);
            }
            if (!found)
            {
                Debug.LogWarning("[SandboxPond] no open ground found for the pond along the map's edge");
                yield break;
            }

            Vector3 centre = new(spot.Centre.x, groundY, spot.Centre.z);
            Dig(centre, spot.Size);
            // The bowl's colliders are rebuilt at the end of the frame.
            yield return null;
            yield return null;
            yield return new WaitForFixedUpdate();

            var go = new GameObject("VoxelWater");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(centre.x, groundY - LEVEL_UNDER_GROUND, centre.z);
            _water = go.AddComponent<VoxelWater>();
            _water.Configure(spot.Size + Vector2.one * (2f * SPILL_ROOM), CELL, false);
            _water.Build();
            Water = _water;
            Debug.Log($"[SandboxPond] pond {spot.Size.x}x{spot.Size.y} m at {centre} (tank at {origin})");
        }

        private static float Flat(Vector3 v) => new Vector2(v.x, v.z).sqrMagnitude;

        /// <summary>A row of overlapping bowls along the long side: a pond with gentle banks all round.</summary>
        private static void Dig(Vector3 centre, Vector2 size)
        {
            bool alongX = size.x >= size.y;
            float length = Mathf.Max(size.x, size.y);
            float radius = Mathf.Min(size.x, size.y) * 0.5f;
            float reach = (length - 2f * radius) * 0.5f;
            int bowls = Mathf.Max(1, Mathf.CeilToInt(2f * reach / BOWL_STEP) + 1);
            Vector3 axis = alongX ? Vector3.right : Vector3.forward;

            int n = Physics.OverlapBoxNonAlloc(centre, new Vector3(size.x * 0.5f + 1f, 2f, size.y * 0.5f + 1f), s_near,
                Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            var done = new HashSet<VoxelBody>();
            for (int i = 0; i < n; i++)
            {
                VoxelBody ground = s_near[i].GetComponentInParent<VoxelBody>();
                if (ground == null || !ground.IsTerrain || !done.Add(ground))
                    continue;
                for (int k = 0; k < bowls; k++)
                {
                    float along = bowls == 1 ? 0f : Mathf.Lerp(-reach, reach, k / (bowls - 1f));
                    ground.CarveCrater(centre + axis * along, radius, BOWL_SLOPE, 0f, 0);
                }
            }
        }

        private static readonly RaycastHit[] s_hits = new RaycastHit[16];
        private static readonly Collider[] s_near = new Collider[256];

        /// <summary>Flat voxel ground round <paramref name="c"/> with nothing else (a house, a wall, a tree) over the pond.</summary>
        private static bool OpenGround(Vector3 c, Vector2 size, out float groundY)
        {
            if (!GroundAt(c, out groundY))
                return false;

            // Flat enough: the ground at the corners and the edges' middles is about as high as in the middle.
            for (int k = 0; k < 9; k++)
            {
                var p = new Vector3(c.x + (k % 3 - 1) * size.x * 0.5f, 0f, c.z + (k / 3 - 1) * size.y * 0.5f);
                if (!GroundAt(p, out float y) || Mathf.Abs(y - groundY) > 0.35f)
                    return false;
            }

            int near = Physics.OverlapBoxNonAlloc(new Vector3(c.x, groundY + 1.6f, c.z), new Vector3(size.x * 0.5f + 1.5f, 1.4f, size.y * 0.5f + 1.5f),
                s_near, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < near; i++)
            {
                VoxelBody body = s_near[i].GetComponentInParent<VoxelBody>();
                if (body == null || !body.IsTerrain)
                    return false;
            }
            return true;
        }

        private static bool GroundAt(Vector3 c, out float groundY)
        {
            groundY = float.MinValue;
            int n = Physics.RaycastNonAlloc(new Vector3(c.x, 30f, c.z), Vector3.down, s_hits, 80f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                VoxelBody body = s_hits[i].collider.GetComponentInParent<VoxelBody>();
                if (body != null && body.IsTerrain && s_hits[i].point.y > groundY)
                    groundY = s_hits[i].point.y;
            }
            return groundY > float.MinValue;
        }

        private void Update() // perf-ok: prototype; the G test key and the rain's state, read every frame
        {
            if (_water == null)
                return;
            if (_rain == null)
                _rain = FindFirstObjectByType<VoxelRain>(); // perf-ok: prototype, until the rain is there
            _water.Drizzle = _rain != null && _rain.isActiveAndEnabled ? DRIZZLE : 0f;

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.gKey.wasPressedThisFrame)
                return;
            Camera camera = Camera.main;
            if (camera == null)
                return;
            // A test splash: where the camera looks at the water, or the pond's middle.
            Ray ray = camera.ScreenPointToRay(new Vector3(Screen.width * 0.5f, Screen.height * 0.5f));
            Vector3 at = _water.transform.position;
            if (Mathf.Abs(ray.direction.y) > 0.01f)
            {
                float t = (_water.Level - ray.origin.y) / ray.direction.y;
                Vector3 p = ray.origin + ray.direction * t;
                if (t > 0f && _water.IsWater(p))
                    at = p;
            }
            _water.Splash(at, 1f, ray.direction);
        }
    }
}
