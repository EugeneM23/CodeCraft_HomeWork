using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// Makes the greybox of the village (Docs/Game/Village/README.md, village-plan.svg): flat
    /// ground, roads as flat strips along the plan's curves, the church knoll, the pond, every
    /// building as a plain box, the graveyard fence. One flat colour per kind. All numbers are
    /// the plan's picture pixels and go through <see cref="World"/>, so a changed plan is copied
    /// into the tables below and the scene is built again.
    /// </summary>
    public static partial class VillageBlockoutBuilder
    {
        public const string SCENE_PATH = "Assets/Game/Scenes/Levels/Village/VillageBlockout.unity";
        public const string MATERIAL_FOLDER = "Assets/Game/Materials/Village/Blockout";

        /// <summary>Plan scale: 7 px = 1 m.</summary>
        private const float PX = 7f;
        private const float MAP = 72f;

        /// <summary>Road strips lie this far above the ground, lanes a little higher, so they never z-fight.</summary>
        private const float ROAD_LIFT = 0.03f;
        private const float STRIP_THICKNESS = 0.1f;

        private const float KNOLL_HEIGHT = 1.5f;

        private const string SANDBOX_SCENE = "Assets/Game/Voxels/Scenes/VoxelSandbox.unity";

        /// <summary>The sandbox's map: what the village replaces.</summary>
        private static readonly string[] RemovedRoots = { "<Town>", "<Ramps>", "<Ground>", "TargetTank" };

        /// <summary>The sandbox's cameras, placed against the tank: they move with it.</summary>
        private static readonly string[] CameraRoots = { "[CameraRoot]", "[WoT Camera]" };

        /// <summary>The tank starts where the main road passes this x (m): a few metres in from the west entrance.</summary>
        private const float SPAWN_X = -30f;

        /// <summary>Dropped onto the road from a little above, so it never starts inside the ground.</summary>
        private const float SPAWN_LIFT = 0.3f;

        /// <summary>The tank's suspension and the ground checks look for this layer (the sandbox's ground is on it).</summary>
        private const string GROUND_LAYER = "Ground";

        /// <summary>Gate in the graveyard fence and the ramp up the knoll: wide enough for the tank.</summary>
        private const float GATE_WIDTH = 5.5f;

        /// <summary>A road on the plan: a chain of cubic Bezier pieces in picture pixels (SVG "M p0 C c1 c2 p1 C ...").</summary>
        private readonly struct Road
        {
            public readonly string Name;
            public readonly float Width;
            public readonly Vector2[] Points;
            public readonly string Material;

            public Road(string name, float width, string material, params float[] xy)
            {
                Name = name;
                Width = width;
                Material = material;
                Points = new Vector2[xy.Length / 2];
                for (int i = 0; i < Points.Length; i++)
                    Points[i] = new Vector2(xy[2 * i], xy[2 * i + 1]);
            }
        }

        /// <summary>A building on the plan: centre and size in pixels, rotation as in the SVG (degrees, clockwise).</summary>
        private readonly struct Building
        {
            public readonly string Name;
            public readonly Vector2 Centre;
            public readonly Vector2 Size;
            public readonly float Angle;

            public Building(string name, float cx, float cy, float w, float h, float angle)
            {
                Name = name;
                Centre = new Vector2(cx, cy);
                Size = new Vector2(w, h);
                Angle = angle;
            }
        }

        private static readonly Road[] Roads =
        {
            new("MainRoad", 5f, "Road",
                88, 330, 140, 310, 190, 278, 235, 282, 285, 286, 300, 302, 340, 300,
                390, 298, 420, 270, 460, 250, 500, 230, 540, 210, 592, 198),
            new("ChurchLane", 3f, "Lane",
                340, 300, 326, 260, 322, 220, 332, 195, 344, 165, 366, 150, 360, 128),
            new("LowerLane", 3f, "Lane",
                232, 284, 206, 330, 192, 390, 206, 430, 222, 470, 280, 488, 330, 484,
                376, 480, 404, 450, 404, 400, 404, 360, 398, 330, 394, 296)
        };

        /// <summary>The 14 houses: plan rect 34 x 28 px (~4.9 x 4 m) about its centre.</summary>
        private static readonly Building[] Houses =
        {
            new("House_01", 129, 258, 34, 28, -12),
            new("House_02", 197, 224, 34, 28, 7),
            new("House_03", 263, 228, 34, 28, -4),
            new("House_04", 501, 176, 34, 28, -18),
            new("House_05", 563, 144, 34, 28, -14),
            new("House_06", 287, 364, 34, 28, 10),
            new("House_07", 335, 426, 34, 28, -6),
            new("House_08", 469, 314, 34, 28, -20),
            new("House_09", 533, 290, 34, 28, -15),
            new("House_10", 437, 386, 34, 28, 12),
            new("House_11", 133, 462, 34, 28, -9),
            new("House_12", 249, 514, 34, 28, 5),
            new("House_13", 429, 504, 34, 28, -11),
            new("House_14", 249, 146, 34, 28, 8)
        };

        private static readonly Building Church = new("Church", 360, 88, 76, 40, 0);
        private static readonly Building Graveyard = new("Graveyard", 360, 93, 128, 74, 0);
        private static readonly Building Police = new("PoliceStation", 408, 222, 84, 44, -8);
        private static readonly Building Diner = new("Diner", 136, 386, 84, 46, 6);
        private static readonly Vector2 PondCentre = new(520, 452);
        private static readonly Vector2 PondRadii = new(44, 28);

        private static readonly Dictionary<string, Color> Colours = new()
        {
            { "Ground", new Color(0.42f, 0.55f, 0.30f) },
            { "Knoll", new Color(0.50f, 0.60f, 0.34f) },
            { "Road", new Color(0.36f, 0.35f, 0.33f) },
            { "Lane", new Color(0.62f, 0.52f, 0.38f) },
            { "House", new Color(0.86f, 0.80f, 0.66f) },
            { "Roof", new Color(0.60f, 0.25f, 0.20f) },
            { "Church", new Color(0.92f, 0.92f, 0.95f) },
            { "Police", new Color(0.30f, 0.45f, 0.75f) },
            { "Diner", new Color(0.92f, 0.62f, 0.22f) },
            { "Water", new Color(0.30f, 0.55f, 0.85f) },
            { "Fence", new Color(0.35f, 0.25f, 0.18f) },
            { "Grave", new Color(0.55f, 0.55f, 0.58f) }
        };

        private static readonly Dictionary<string, Material> Materials = new();

        /// <summary>Plan pixel → world XZ (README formula: x = (px − 340) / 7, z = (292 − py) / 7).</summary>
        public static Vector3 World(Vector2 px, float y = 0f) => new((px.x - 340f) / PX, y, (292f - px.y) / PX);

        [MenuItem("Tools/Village/Build Blockout Scene")]
        public static void BuildScene()
        {
            LoadMaterials();

            // The sandbox scene gives the player's tank, its cameras, the game and player contexts and the HUD;
            // its own map (town, ramps, voxel ground, monsters, the target tank) is taken out.
            EnsureFolder(Path.GetDirectoryName(SCENE_PATH)!.Replace('\\', '/'));
            // Over the old file, not delete-and-copy: the scene keeps its GUID (its .meta) from one build to the next.
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SCENE_PATH) != null)
            {
                File.Copy(SANDBOX_SCENE, SCENE_PATH, true);
                AssetDatabase.ImportAsset(SCENE_PATH, ImportAssetOptions.ForceUpdate);
            }
            else
                AssetDatabase.CopyAsset(SANDBOX_SCENE, SCENE_PATH);
            Scene scene = EditorSceneManager.OpenScene(SCENE_PATH, OpenSceneMode.Single);
            // Opening the scene unloads assets nothing refers to: take the materials again.
            LoadMaterials();
            Transform tank = StripSandbox(scene);

            var root = new GameObject("<Village>").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, scene);
            BuildGround(root);
            BuildKnoll(root);
            BuildRoads(root);
            BuildPond(root);
            BuildHouses(root);
            BuildChurch(root);
            BuildGraveyard(root);
            BuildPolice(root);
            BuildDiner(root);
            BuildBorder(root);

            if (tank != null)
                PlaceTank(scene, tank);
            else
                Debug.LogWarning("[Village] No tank found (VoxelSandboxStart.Vehicle): the scene has no player tank.");

            EditorSceneManager.SaveScene(scene, SCENE_PATH);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Village] Blockout built: {SCENE_PATH}, tank {(tank != null ? tank.name : "none")}");
        }

        /// <summary>
        /// Takes the sandbox's map out of the copied scene and switches its air bombs off; returns the player's tank
        /// (the Rigidbody root of VoxelSandboxStart.Vehicle). The horde, the night mood and the debug panel come only
        /// in scenes named VoxelSandbox (SandboxHorde, DebugPanel), so this scene has none of them.
        /// </summary>
        private static Transform StripSandbox(Scene scene, string[] removed = null)
        {
            Transform tank = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (System.Array.IndexOf(removed ?? RemovedRoots, root.name) >= 0 || root.name.StartsWith("Regax_"))
                {
                    Object.DestroyImmediate(root);
                    continue;
                }

                VoxelSandboxStart start = root.GetComponentInChildren<VoxelSandboxStart>(true);
                if (start != null && start.Vehicle != null)
                {
                    Rigidbody body = start.Vehicle.GetComponentInParent<Rigidbody>();
                    if (body == null)
                        body = start.Vehicle.GetComponentInChildren<Rigidbody>();
                    if (body != null)
                        tank = body.transform;
                }
            }

            foreach (GameObject root in scene.GetRootGameObjects())
            foreach (VoxelAirStrike strike in root.GetComponentsInChildren<VoxelAirStrike>(true))
                strike.enabled = false;
            return tank;
        }

        /// <summary>
        /// Puts the tank on the main road near the west entrance, facing along the road (east), and carries the
        /// cameras with it: the follow and the orbit keep the pose the scene gives them against the tank.
        /// </summary>
        private static void PlaceTank(Scene scene, Transform tank)
        {
            List<Vector3> road = Sample(Roads[0].Points, 10);
            int i = 0;
            while (i < road.Count - 2 && road[i].x < SPAWN_X)
                i++;
            Vector3 along = road[i + 1] - road[i];
            Vector3 spawn = road[i];

            Vector3 oldPosition = tank.position;
            Quaternion turn = Quaternion.Euler(0f, Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg - tank.eulerAngles.y, 0f);
            // The sandbox's voxel ground was flat at 0 like this one: the tank keeps its height over it.
            Vector3 newPosition = new(spawn.x, oldPosition.y + SPAWN_LIFT, spawn.z);

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (System.Array.IndexOf(CameraRoots, root.name) < 0)
                    continue;
                Transform rig = root.transform;
                rig.SetPositionAndRotation(newPosition + turn * (rig.position - oldPosition), turn * rig.rotation);
            }

            tank.SetPositionAndRotation(newPosition, turn * tank.rotation);
        }

        /// <summary>Batchmode entry: builds the scene and renders the review shots into Logs/Village.</summary>
        public static void BuildAndRender()
        {
            BuildScene();
            string folder = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "Village");
            Directory.CreateDirectory(folder);
            // From straight above, the whole map with a margin.
            Render(Path.Combine(folder, "village_top.png"), new Vector3(0f, 95f, 0f), Vector3.zero, 1600, 1600, 50f, true);
            // From above at an angle, the way the plan is looked at, north up.
            Render(Path.Combine(folder, "village_oblique.png"), new Vector3(0f, 55f, -62f), new Vector3(0f, 0f, 2f), 1920, 1080, 50f, false);
            // Tank camera height: ~8 m up, ~10 m behind, at the west entrance looking east along the road.
            Render(Path.Combine(folder, "village_tank_west.png"), World(new Vector2(110, 323), 8f) + new Vector3(-6f, 0f, -2f),
                World(new Vector2(235, 282), 0f), 1920, 1080, 60f, false);
            // Tank camera at the fork, looking north up the lane to the church on its knoll.
            Render(Path.Combine(folder, "village_tank_fork.png"), World(new Vector2(345, 330), 8f), World(new Vector2(355, 150), 2f),
                1920, 1080, 60f, false);
            // Tank camera on the lower lane, looking north-east past the houses to the pond.
            Render(Path.Combine(folder, "village_tank_lower.png"), World(new Vector2(215, 470), 8f), World(new Vector2(500, 430), 0f),
                1920, 1080, 60f, false);
            Debug.Log($"[Village] Shots written to {folder}");
        }

        private static void Render(string path, Vector3 position, Vector3 target, int width, int height, float fov, bool ortho)
        {
            var go = new GameObject("ShotCamera");
            var camera = go.AddComponent<Camera>();
            go.transform.position = position;
            go.transform.rotation = ortho
                ? Quaternion.Euler(90f, 0f, 0f)
                : Quaternion.LookRotation(target - position, Vector3.up);
            camera.fieldOfView = fov;
            camera.orthographic = ortho;
            camera.orthographicSize = MAP * 0.5f + 2f;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 400f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.62f, 0.75f, 0.88f);

            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            camera.targetTexture = rt;
            camera.Render();

            RenderTexture.active = rt;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            texture.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(path, texture.EncodeToPNG());

            camera.targetTexture = null;
            Object.DestroyImmediate(texture);
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(go);
        }

        private static void BuildGround(Transform root)
        {
            OnGround(Box(root, "Ground", new Vector3(0f, -0.5f, 0f), new Vector3(MAP, 1f, MAP), 0f, "Ground"));
        }

        /// <summary>A low wall round the map's edge, so the tank cannot drive off it.</summary>
        private static void BuildBorder(Transform root)
        {
            var parent = Group(root, "Border");
            const float h = 1.2f;
            const float t = 0.3f;
            float e = MAP * 0.5f + t * 0.5f;
            Box(parent, "Border_N", new Vector3(0f, h * 0.5f, e), new Vector3(MAP + 2f * t, h, t), 0f, "Fence");
            Box(parent, "Border_S", new Vector3(0f, h * 0.5f, -e), new Vector3(MAP + 2f * t, h, t), 0f, "Fence");
            Box(parent, "Border_E", new Vector3(e, h * 0.5f, 0f), new Vector3(t, h, MAP), 0f, "Fence");
            Box(parent, "Border_W", new Vector3(-e, h * 0.5f, 0f), new Vector3(t, h, MAP), 0f, "Fence");
        }

        private static Transform OnGround(Transform t)
        {
            t.gameObject.layer = LayerMask.NameToLayer(GROUND_LAYER);
            return t;
        }

        /// <summary>Flat paint on the ground (roads, the pond, graves): seen, not driven on, so no collider to catch the tracks.</summary>
        private static Transform NoCollider(Transform t)
        {
            Object.DestroyImmediate(t.GetComponent<Collider>());
            return t;
        }

        /// <summary>The church stands on a knoll: two stacked flat tiers under the graveyard and a ramp up from the lane.</summary>
        private static void BuildKnoll(Transform root)
        {
            var parent = Group(root, "Knoll");
            Vector3 centre = World(Graveyard.Centre);
            Vector3 size = new Vector3(Graveyard.Size.x / PX + 4f, 0f, Graveyard.Size.y / PX + 4f);
            // Keep the knoll on the map: its north edge is the map's edge.
            float north = Mathf.Min(centre.z + size.z * 0.5f, MAP * 0.5f);
            float south = centre.z - size.z * 0.5f;
            centre.z = (north + south) * 0.5f;
            size.z = north - south;

            float half = KNOLL_HEIGHT * 0.5f;
            OnGround(Box(parent, "Tier_Low", new Vector3(centre.x, half * 0.5f, centre.z), new Vector3(size.x, half, size.z), 0f, "Knoll"));
            OnGround(Box(parent, "Tier_High", new Vector3(centre.x, half * 1.5f, centre.z + 1f),
                new Vector3(size.x - 4f, half, size.z - 2f), 0f, "Knoll"));

            // Ramp: the lane climbs from the ground to the top tier's edge (2 m in from the knoll's foot), over the
            // low tier's step; its top face runs from the ground at its foot to KNOLL_HEIGHT at the top.
            Vector3 laneEnd = World(Roads[1].Points[^1]);
            const float rampLength = 9f;
            const float thickness = 0.4f;
            float top = south + 2f;
            float foot = top - rampLength;
            float angle = Mathf.Atan2(KNOLL_HEIGHT, rampLength) * Mathf.Rad2Deg;
            float slope = Mathf.Sqrt(rampLength * rampLength + KNOLL_HEIGHT * KNOLL_HEIGHT);
            Quaternion tilt = Quaternion.Euler(-angle, 0f, 0f);
            Vector3 surfaceMid = new(laneEnd.x, KNOLL_HEIGHT * 0.5f, (foot + top) * 0.5f);
            var ramp = OnGround(Box(parent, "Ramp", surfaceMid - tilt * Vector3.up * (thickness * 0.5f),
                new Vector3(GATE_WIDTH - 0.5f, thickness, slope + 0.6f), 0f, "Lane"));
            ramp.localRotation = tilt;
        }

        private static void BuildRoads(Transform root)
        {
            var parent = Group(root, "Roads");
            for (int r = 0; r < Roads.Length; r++)
            {
                Road road = Roads[r];
                var group = Group(parent, road.Name);
                List<Vector3> points = Sample(road.Points, 10);
                float y = ROAD_LIFT * (r == 0 ? 1f : 2f) - STRIP_THICKNESS * 0.5f;
                for (int i = 0; i < points.Count - 1; i++)
                {
                    Vector3 a = points[i];
                    Vector3 b = points[i + 1];
                    Vector3 d = b - a;
                    float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                    // A little longer than the segment, so the bends have no gaps.
                    NoCollider(Box(group, $"Segment_{i:00}", (a + b) * 0.5f + Vector3.up * y,
                        new Vector3(road.Width, STRIP_THICKNESS, d.magnitude + road.Width * 0.3f), yaw, road.Material));
                }
            }
        }

        /// <summary>Points along a chain of cubic Bezier pieces, <paramref name="steps"/> per piece, in world space.</summary>
        private static List<Vector3> Sample(Vector2[] px, int steps)
        {
            var points = new List<Vector3> { World(px[0]) };
            for (int i = 0; i + 3 < px.Length; i += 3)
            {
                for (int s = 1; s <= steps; s++)
                {
                    float t = s / (float)steps;
                    float u = 1f - t;
                    Vector2 p = u * u * u * px[i] + 3f * u * u * t * px[i + 1] + 3f * u * t * t * px[i + 2] + t * t * t * px[i + 3];
                    points.Add(World(p));
                }
            }
            return points;
        }

        /// <summary>The pond: a flat blue ellipse a hair above the ground.</summary>
        private static void BuildPond(Transform root)
        {
            var pond = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pond.name = "Pond";
            pond.transform.SetParent(root, false);
            pond.transform.localPosition = World(PondCentre, 0.02f);
            pond.transform.localScale = new Vector3(2f * PondRadii.x / PX, 0.02f, 2f * PondRadii.y / PX);
            pond.GetComponent<Renderer>().sharedMaterial = Materials["Water"];
            NoCollider(pond.transform);
        }

        /// <summary>Each house: a 3 m body and a 1.5 m roof block with a small overhang.</summary>
        private static void BuildHouses(Transform root)
        {
            var parent = Group(root, "Houses");
            foreach (Building house in Houses)
            {
                var group = Group(parent, house.Name);
                Vector3 centre = World(house.Centre);
                group.localPosition = centre;
                group.localRotation = Quaternion.Euler(0f, house.Angle, 0f);
                Vector2 size = house.Size / PX;
                Box(group, "Body", new Vector3(0f, 1.5f, 0f), new Vector3(size.x, 3f, size.y), 0f, "House");
                Box(group, "Roof", new Vector3(0f, 3.75f, 0f), new Vector3(size.x + 0.4f, 1.5f, size.y - 0.6f), 0f, "Roof");
            }
        }

        /// <summary>The church on the knoll: a 7 m nave, a roof block, a 14 m tower at its west end.</summary>
        private static void BuildChurch(Transform root)
        {
            var group = Group(root, Church.Name);
            group.localPosition = World(Church.Centre, KNOLL_HEIGHT);
            Vector2 size = Church.Size / PX;
            Box(group, "Nave", new Vector3(0f, 3.5f, 0f), new Vector3(size.x, 7f, size.y), 0f, "Church");
            Box(group, "Roof", new Vector3(0.5f, 8f, 0f), new Vector3(size.x - 1f, 2f, size.y - 1.4f), 0f, "Church");
            float towerX = -size.x * 0.5f + 1.6f;
            Box(group, "Tower", new Vector3(towerX, 7f, 0f), new Vector3(3.2f, 14f, 3.2f), 0f, "Church");
            Box(group, "Spire", new Vector3(towerX, 15f, 0f), new Vector3(1.6f, 2f, 1.6f), 0f, "Roof");
        }

        /// <summary>The graveyard: a low fence on its bounds with a gate where the lane comes up, and rows of graves either side of the church.</summary>
        private static void BuildGraveyard(Transform root)
        {
            var group = Group(root, Graveyard.Name);
            Vector3 c = World(Graveyard.Centre, KNOLL_HEIGHT);
            Vector2 size = Graveyard.Size / PX;
            float halfX = size.x * 0.5f;
            float halfZ = size.y * 0.5f;
            float north = Mathf.Min(c.z + halfZ, MAP * 0.5f - 0.3f);
            float south = c.z - halfZ;
            const float h = 1f;
            const float t = 0.15f;
            float y = KNOLL_HEIGHT + h * 0.5f;
            float gateX = World(Roads[1].Points[^1]).x;
            const float gate = GATE_WIDTH;

            Box(group, "Fence_N", new Vector3(c.x, y, north), new Vector3(size.x, h, t), 0f, "Fence");
            Box(group, "Fence_W", new Vector3(c.x - halfX, y, (north + south) * 0.5f), new Vector3(t, h, north - south), 0f, "Fence");
            Box(group, "Fence_E", new Vector3(c.x + halfX, y, (north + south) * 0.5f), new Vector3(t, h, north - south), 0f, "Fence");
            float westLen = gateX - gate * 0.5f - (c.x - halfX);
            float eastLen = c.x + halfX - (gateX + gate * 0.5f);
            Box(group, "Fence_SW", new Vector3(c.x - halfX + westLen * 0.5f, y, south), new Vector3(westLen, h, t), 0f, "Fence");
            Box(group, "Fence_SE", new Vector3(c.x + halfX - eastLen * 0.5f, y, south), new Vector3(eastLen, h, t), 0f, "Fence");

            Vector3 church = World(Church.Centre);
            float churchHalf = Church.Size.x / PX * 0.5f;
            int index = 0;
            foreach (float side in new[] { -1f, 1f })
            {
                float inner = church.x + side * (churchHalf + 1.2f);
                float outer = c.x + side * (halfX - 0.8f);
                for (float x = inner; side * (outer - x) >= 0f; x += side * 1.6f)
                {
                    for (float z = south + 1.5f; z <= north - 1f; z += 2f)
                        NoCollider(Box(group, $"Grave_{index++:00}", new Vector3(x, KNOLL_HEIGHT + 0.4f, z), new Vector3(0.6f, 0.8f, 0.15f), 0f, "Grave"));
                }
            }
        }

        private static void BuildPolice(Transform root)
        {
            var group = Group(root, Police.Name);
            group.localPosition = World(Police.Centre);
            group.localRotation = Quaternion.Euler(0f, Police.Angle, 0f);
            Vector2 size = Police.Size / PX;
            Box(group, "Body", new Vector3(0f, 2.25f, 0f), new Vector3(size.x, 4.5f, size.y), 0f, "Police");
            Box(group, "Roof", new Vector3(0f, 4.7f, 0f), new Vector3(size.x + 0.4f, 0.4f, size.y + 0.4f), 0f, "Police");
        }

        private static void BuildDiner(Transform root)
        {
            var group = Group(root, Diner.Name);
            group.localPosition = World(Diner.Centre);
            group.localRotation = Quaternion.Euler(0f, Diner.Angle, 0f);
            Vector2 size = Diner.Size / PX;
            Box(group, "Body", new Vector3(0f, 2f, 0f), new Vector3(size.x, 4f, size.y), 0f, "Diner");
            Box(group, "Roof", new Vector3(0f, 4.2f, 0f), new Vector3(size.x + 0.6f, 0.4f, size.y + 0.6f), 0f, "Diner");
            // The sign on the roof, facing the road to the north.
            Box(group, "Sign", new Vector3(0f, 5.2f, size.y * 0.5f - 0.3f), new Vector3(5f, 1.6f, 0.2f), 0f, "Fence");
        }

        private static Transform Group(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static Transform Box(Transform parent, string name, Vector3 position, Vector3 size, float yaw, string material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = Materials[material];
            go.isStatic = true;
            return go.transform;
        }

        private static void LoadMaterials()
        {
            EnsureFolder(MATERIAL_FOLDER);
            Materials.Clear();
            foreach (KeyValuePair<string, Color> pair in Colours)
            {
                string path = $"{MATERIAL_FOLDER}/MT_Village_{pair.Key}.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    AssetDatabase.CreateAsset(material, path);
                }
                material.SetColor("_BaseColor", pair.Value);
                material.SetFloat("_Smoothness", pair.Key == "Water" ? 0.7f : 0.05f);
                EditorUtility.SetDirty(material);
                Materials[pair.Key] = material;
            }
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
                return;
            string parent = Path.GetDirectoryName(folder)!.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
