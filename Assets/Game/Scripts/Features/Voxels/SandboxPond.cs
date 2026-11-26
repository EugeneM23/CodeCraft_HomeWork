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
    /// rings its surface. G throws a test splash where the camera looks. Where and how: PondUseCase.
    /// </summary>
    public sealed class SandboxPond : MonoBehaviour
    {
        private const float CELL = 0.2f;        // the water's columns (0.1 cost too much: the user's 150 fps)
        private const float LEVEL_UNDER_GROUND = 0.05f;

        private static readonly RaycastHit[] s_hits = new RaycastHit[16];
        private static readonly Collider[] s_near = new Collider[256];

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

        private System.Collections.IEnumerator Start()
        {
            var start = FindFirstObjectByType<VoxelSandboxStart>();
            Transform player = start != null && start.Vehicle != null ? start.Vehicle.transform : null;
            Vector3 origin = player != null ? player.position : Vector3.zero;

            // Every spot along the four edges, the long side along the edge, nearest the tank first (not under it).
            var spots = new List<PondUseCase.Spot>();
            PondUseCase.CollectSpots(spots, origin);
            // A map that says where its pond goes (the village: PondSite) gets it there.
            var site = FindFirstObjectByType<PondSite>();
            if (site != null)
            {
                spots.Clear();
                spots.Add(new PondUseCase.Spot { Centre = site.transform.position, Size = site.Size });
            }

            // The voxel ground gets its colliders after load: wait for it, then the first open spot (no house, wall or tree).
            PondUseCase.Spot spot = default;
            float groundY = 0f;
            bool found = false;
            for (float t = 0f; t < 20f && !found; t += 0.5f)
            {
                found = PondUseCase.TryFindOpenSpot(spots, s_hits, s_near, out spot, out groundY);
                if (!found)
                    yield return new WaitForSeconds(0.5f);
            }
            if (!found)
            {
                Debug.LogWarning("[SandboxPond] no open ground found for the pond along the map's edge");
                yield break;
            }

            Vector3 centre = new(spot.Centre.x, groundY, spot.Centre.z);
            PondUseCase.Dig(centre, spot.Size, s_near);
            // The bowl's colliders are rebuilt at the end of the frame.
            yield return null;
            yield return null;
            yield return new WaitForFixedUpdate();

            var go = new GameObject("VoxelWater");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(centre.x, groundY - LEVEL_UNDER_GROUND, centre.z);
            _water = go.AddComponent<VoxelWater>();
            _water.Configure(PondUseCase.WaterSize(spot.Size), CELL, false);
            _water.Build();
            Water = _water;
            Debug.Log($"[SandboxPond] pond {spot.Size.x}x{spot.Size.y} m at {centre} (tank at {origin})");
        }

        private void Update() // perf-ok: prototype; the G test key and the rain's state, read every frame
        {
            if (_water == null)
                return;
            if (_rain == null)
                _rain = FindFirstObjectByType<VoxelRain>(); // perf-ok: prototype, until the rain is there
            _water.Drizzle = PondUseCase.PickDrizzle(_rain != null && _rain.isActiveAndEnabled);

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.gKey.wasPressedThisFrame)
                return;
            Camera camera = Camera.main;
            if (camera == null)
                return;
            // A test splash: where the camera looks at the water, or the pond's middle.
            Ray ray = camera.ScreenPointToRay(new Vector3(Screen.width * 0.5f, Screen.height * 0.5f));
            Vector3 at = _water.transform.position;
            if (PondUseCase.TryAimAtLevel(ray, _water.Level, out Vector3 p) && _water.IsWater(p))
                at = p;
            _water.Splash(at, 1f, ray.direction);
        }
    }
}
