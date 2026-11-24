using System;
using System.Collections.Generic;
using System.IO;
using Game.Voxels;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Game.EditorTools
{
    /// <summary>
    /// The village built of our voxel world instead of grey boxes (the user, 2026-11-23): the sandbox's voxel ground sized
    /// to the 72 m map, its cobbled streets laid along the plan's curves, our voxel houses along them facing the streets
    /// (the church on its knoll, the police station, the diner at the plan's places), a bog pond dug at the plan's pond,
    /// the player's tank at the west entrance. Prototype: one menu item rebuilds the scene from the sandbox.
    /// </summary>
    public static partial class VillageBlockoutBuilder
    {
        /// <summary>What the town build takes out of the copied sandbox: its houses, ramps, comparison rows and dummy.</summary>
        private static readonly string[] TownRemovedRoots =
            { "<Town>", "<Ramps>", "TargetTank", "<SimplePolyTown>", "<SimplePolyOriginals>" };

        /// <summary>Half the cobbled road's width: between the plan's 5 m main road and its 3 m lanes.</summary>
        private const float TOWN_ROAD_HALF = 1.9f;

        /// <summary>How far from a street's centre line a house's footprint must stay (road, kerb and a bit of verge).</summary>
        private const float HOUSE_ROAD_GAP = 3.1f;

        /// <summary>Clear ground between two houses.</summary>
        private const float HOUSE_GAP = 0.8f;

        private const float KNOLL_LEVEL = 1.5f;

        /// <summary>A house to place: how to set its VoxelStructure up and its footprint (m, X by Z).</summary>
        private sealed class TownHouse
        {
            public string Name;
            public VoxelStructure.Shape Shape;
            public int Blueprint;
            public Vector3Int Size;
            public int Seed;
            public Vector2 Foot => new(Size.x * 0.1f, Size.z * 0.1f);
        }

        private static TownHouse Town(string name, int seed)
        {
            for (int i = 0; i < VoxelStructure.TownCount; i++)
                if (VoxelStructure.TownName(i) == name)
                    return new TownHouse { Name = name.Replace(" ", ""), Shape = VoxelStructure.Shape.Town, Blueprint = i, Size = VoxelStructure.TownSize(i), Seed = seed };
            throw new ArgumentException("no town blueprint " + name);
        }

        private static TownHouse Victorian(int storeys, int seed) => new()
        {
            Name = $"Victorian{storeys}", Shape = VoxelStructure.Shape.Victorian, Size = new Vector3Int(64, 50 + storeys * 28, 54), Seed = seed
        };

        [MenuItem("Tools/Village/Build Voxel Town")]
        public static void BuildTown()
        {
            EnsureFolder(Path.GetDirectoryName(SCENE_PATH)!.Replace('\\', '/'));
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SCENE_PATH) != null)
            {
                File.Copy(SANDBOX_SCENE, SCENE_PATH, true);
                AssetDatabase.ImportAsset(SCENE_PATH, ImportAssetOptions.ForceUpdate);
            }
            else
                AssetDatabase.CopyAsset(SANDBOX_SCENE, SCENE_PATH);
            Scene scene = EditorSceneManager.OpenScene(SCENE_PATH, OpenSceneMode.Single);
            Transform tank = StripSandbox(scene, TownRemovedRoots);

            GameObject ground = null;
            foreach (GameObject r in scene.GetRootGameObjects())
                if (r.name == "<Ground>")
                    ground = r;
            if (ground == null)
            {
                Debug.LogError("[Village] the sandbox has no <Ground>");
                return;
            }

            var root = new GameObject("<Village>").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, scene);

            // The streets: each plan road as a chain of straight pieces along its curve.
            var streets = new List<Vector4>();
            foreach (Road road in Roads)
            {
                List<Vector3> points = Sample(road.Points, 5);
                for (int i = 0; i < points.Count - 1; i++)
                    streets.Add(new Vector4(points[i].x, points[i].z, points[i + 1].x, points[i + 1].z));
            }

            var pads = new List<Vector4>();
            var taken = new List<Rect>();
            var placed = new List<string>();
            var skipped = new List<string>();
            Transform houses = Group(root, "Houses");

            float RoadDistance(Vector2 p)
            {
                float best = float.MaxValue;
                foreach (Vector4 s in streets)
                {
                    Vector2 a = new(s.x, s.y), b = new(s.z, s.w), ab = b - a;
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                    best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
                }
                return best;
            }

            Vector2 Nearest(Vector2 p)
            {
                float best = float.MaxValue;
                Vector2 at = p;
                foreach (Vector4 s in streets)
                {
                    Vector2 a = new(s.x, s.y), b = new(s.z, s.w), ab = b - a;
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                    Vector2 c = a + ab * t;
                    float d = Vector2.Distance(p, c);
                    if (d < best) { best = d; at = c; }
                }
                return at;
            }

            // The front (local -Z) toward the nearest street, plus the plan's lean.
            float Facing(Vector2 c, float lean)
            {
                Vector2 d = Nearest(c) - c;
                return Mathf.Atan2(-d.x, -d.y) * Mathf.Rad2Deg + lean;
            }

            Rect Aabb(Vector2 c, Vector2 foot, float yaw)
            {
                var q = Quaternion.Euler(0f, yaw, 0f);
                Vector3 a = q * new Vector3(foot.x * 0.5f, 0f, foot.y * 0.5f), b = q * new Vector3(foot.x * 0.5f, 0f, -foot.y * 0.5f);
                float ex = Mathf.Max(Mathf.Abs(a.x), Mathf.Abs(b.x)), ez = Mathf.Max(Mathf.Abs(a.z), Mathf.Abs(b.z));
                return new Rect(c.x - ex, c.y - ez, ex * 2f, ez * 2f);
            }

            bool Fits(Vector2 c, Vector2 foot, float yaw, bool offRoad = true)
            {
                Rect r = Aabb(c, foot, yaw);
                if (r.xMin < -MAP * 0.5f + 0.5f || r.xMax > MAP * 0.5f - 0.5f || r.yMin < -MAP * 0.5f + 0.5f || r.yMax > MAP * 0.5f - 0.5f)
                    return false;
                var grown = new Rect(r.x - HOUSE_GAP, r.y - HOUSE_GAP, r.width + 2f * HOUSE_GAP, r.height + 2f * HOUSE_GAP);
                foreach (Rect t in taken)
                    if (t.Overlaps(grown))
                        return false;
                if (!offRoad)
                    return true;
                // The real (turned) footprint, sampled every half metre, off the streets.
                var q = Quaternion.Euler(0f, yaw, 0f);
                for (float u = -foot.x * 0.5f; u <= foot.x * 0.5f + 0.01f; u += 0.5f)
                for (float v = -foot.y * 0.5f; v <= foot.y * 0.5f + 0.01f; v += 0.5f)
                {
                    Vector3 w = q * new Vector3(u, 0f, v);
                    if (RoadDistance(c + new Vector2(w.x, w.z)) < HOUSE_ROAD_GAP)
                        return false;
                }
                return true;
            }

            void Put(TownHouse h, Vector2 c, float yaw, float level)
            {
                var go = new GameObject(h.Name + "_Village");
                go.transform.SetParent(houses, false);
                go.transform.SetPositionAndRotation(new Vector3(c.x, level, c.y), Quaternion.Euler(0f, yaw, 0f));
                go.layer = LayerMask.NameToLayer("Default");
                var s = go.AddComponent<VoxelStructure>();
                var so = new SerializedObject(s);
                so.FindProperty("_shape").enumValueIndex = (int)h.Shape;
                so.FindProperty("_size").vector3IntValue = h.Size;
                so.FindProperty("_seed").intValue = h.Seed;
                so.FindProperty("_blueprint").intValue = h.Blueprint;
                so.ApplyModifiedPropertiesWithoutUndo();
                taken.Add(Aabb(c, h.Foot, yaw));
                pads.Add(new Vector4(c.x, c.y, h.Foot.magnitude * 0.5f + 0.4f, level));
                placed.Add($"{go.name} at ({c.x:F1}, {c.y:F1}) yaw {yaw:F0}");
            }

            // Near a wanted spot: the first free place on a spiral round it, facing the street from there.
            bool PutNear(TownHouse h, Vector2 want, float lean, float level, float reach)
            {
                for (float r = 0f; r <= reach; r += 0.5f)
                {
                    int steps = r < 0.01f ? 1 : Mathf.CeilToInt(2f * Mathf.PI * r / 0.75f);
                    for (int k = 0; k < steps; k++)
                    {
                        float a = k * 2f * Mathf.PI / steps;
                        Vector2 c = want + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                        float yaw = Facing(c, lean);
                        if (Fits(c, h.Foot, yaw))
                        {
                            Put(h, c, yaw, level);
                            return true;
                        }
                    }
                }
                return false;
            }

            // Kept clear first: the tank's start on the main road, the pond with its banks.
            Vector3 spawn = SpawnPoint();
            taken.Add(new Rect(spawn.x - 6f, spawn.z - 4f, 12f, 8f));
            pads.Add(new Vector4(spawn.x, spawn.z, 4f, 0f));
            Vector3 pondCentre = World(PondCentre);
            var pondSize = new Vector2(14f, 10f);
            taken.Add(new Rect(pondCentre.x - pondSize.x * 0.5f - 2f, pondCentre.z - pondSize.y * 0.5f - 2f, pondSize.x + 4f, pondSize.y + 4f));
            pads.Add(new Vector4(pondCentre.x, pondCentre.z, 9f, 0f));

            // The landmarks at the plan's places: the church on its knoll facing down the lane, the police, the diner.
            Vector3 church = World(Church.Centre);
            pads.Add(new Vector4(church.x, church.z, 9f, KNOLL_LEVEL));
            Put(Town("Church", 5), new Vector2(church.x, church.z), 0f, KNOLL_LEVEL);
            Vector3 police = World(Police.Centre);
            if (!PutNear(Town("Police Station", 11), new Vector2(police.x, police.z), Police.Angle * 0.5f, 0f, 8f))
                skipped.Add("Police Station");
            Vector3 diner = World(Diner.Centre);
            if (!PutNear(Town("Diner", 13), new Vector2(diner.x, diner.z), Diner.Angle * 0.5f, 0f, 8f))
                skipped.Add("Diner");

            // The PolygonApocalypse four first (the user: «Подставь на карту городка»): each takes the first plan place it fits.
            var slots = new List<Building>(Houses);
            foreach (TownHouse h in new[] { Town("General Store", 41), Town("Cottage", 42), Town("Brick House", 43), Town("Burnt House", 44) })
            {
                bool put = false;
                for (int k = 0; k < slots.Count && !put; k++)
                {
                    Vector3 w = World(slots[k].Centre);
                    if (PutNear(h, new Vector2(w.x, w.z), slots[k].Angle * 0.5f, 0f, 6f))
                    {
                        slots.RemoveAt(k);
                        put = true;
                    }
                }
                if (!put)
                    skipped.Add(h.Name);
            }

            // The PolygonApocalypse originals our four are drawn from, at the map's edge for comparison, facing a street.
            // The pack is not in git: where it is missing they are left out. Off (the user: the town must hold only our
            // destructible voxel buildings); PLACE_ORIGINALS brings them back for a comparison.
            Transform originals = null;
            foreach (string pack in PLACE_ORIGINALS ? ApocalypseOriginals : System.Array.Empty<string>())
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(APOCALYPSE_PREFABS + pack + ".prefab");
                if (prefab == null)
                {
                    skipped.Add(pack + " (original: no pack)");
                    continue;
                }

                originals ??= Group(root, "ApocalypseOriginals");
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                Bounds b = default;
                bool first = true;
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
                {
                    if (first) { b = r.bounds; first = false; }
                    else b.Encapsulate(r.bounds);
                }
                var foot = new Vector2(b.size.x, b.size.z);
                float bestScore = float.MaxValue, bestYaw = 0f;
                Vector2 best = default;
                for (float x = -35f; x <= 35f; x += 0.5f)
                for (float z = -35f; z <= 35f; z += 0.5f)
                {
                    var c = new Vector2(x, z);
                    float d = RoadDistance(c);
                    if (d > 30f)
                        continue;
                    float yaw = Facing(c, 0f);
                    if (!Fits(c, foot, yaw))
                        continue;
                    float score = MAP * 0.5f - Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) + d * 0.2f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = c;
                        bestYaw = yaw;
                    }
                }

                if (bestScore == float.MaxValue)
                {
                    Object.DestroyImmediate(go);
                    skipped.Add(pack + " (original: no room)");
                    continue;
                }

                // Its front is +Z (ours face -Z): turned round to face the street.
                Quaternion q = Quaternion.Euler(0f, bestYaw + 180f, 0f);
                go.transform.SetParent(originals, true);
                go.transform.SetPositionAndRotation(new Vector3(best.x, 0f, best.y) - q * new Vector3(b.center.x, 0f, b.center.z), q);
                go.name = pack + "_Original";
                UrpMaterials(go);
                taken.Add(Aabb(best, foot, bestYaw));
                pads.Add(new Vector4(best.x, best.y, foot.magnitude * 0.5f + 0.4f, 0f));
                placed.Add($"{go.name} at ({best.x:F1}, {best.y:F1}) yaw {bestYaw + 180f:F0}");
            }

            // The 14 plan houses, small ones first, each near its plan spot and leaning as the plan has it.
            var order = new List<TownHouse>
            {
                Town("Bar", 3), Victorian(2, 18), Town("Restaurant", 21), Town("Drug Store", 4), Town("Gift Shop", 8),
                Victorian(2, 31), Town("Chicken Shop", 9), Town("Fast Food", 14), Town("Music Store", 16), Town("Books Shop", 6),
                Victorian(3, 27), Town("Shoes Shop", 12), Town("Clothing", 7), Town("Fruits Shop", 15),
                // Then the rest wherever they fit along the streets.
                Town("Villa", 3), Town("Pizza", 17), Town("Apartments", 2), Town("Offices", 10), Town("Residential", 19),
                Town("House 01", 20), Town("House 03", 22), Town("House 04", 23), Town("Coffee Shop", 24),
                new TownHouse { Name = "Shop", Shape = VoxelStructure.Shape.Shop, Size = new Vector3Int(86, 54, 70), Seed = 4 },
                Town("Auto Service", 25), Town("Gas Station", 26), Town("Super Market", 28), Town("Factory", 29), Town("Stadium", 30)
            };
            var remaining = new List<TownHouse>(order);
            foreach (Building plan in slots)
            {
                Vector3 w = World(plan.Centre);
                for (int j = 0; j < remaining.Count; j++)
                    if (PutNear(remaining[j], new Vector2(w.x, w.z), plan.Angle * 0.5f, 0f, 6f))
                    {
                        remaining.RemoveAt(j);
                        break;
                    }
            }

            // The rest: the free place nearest a street, nearest the middle of the map.
            foreach (TownHouse h in remaining)
            {
                float bestScore = float.MaxValue;
                Vector2 best = default;
                float bestYaw = 0f;
                for (float x = -35f; x <= 35f; x += 0.5f)
                for (float z = -35f; z <= 35f; z += 0.5f)
                {
                    var c = new Vector2(x, z);
                    float d = RoadDistance(c);
                    if (d > 22f)
                        continue;
                    float yaw = Facing(c, 0f);
                    if (!Fits(c, h.Foot, yaw))
                        continue;
                    float score = d - Mathf.Min(h.Foot.x, h.Foot.y) * 0.5f + c.magnitude * 0.03f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = c;
                        bestYaw = yaw;
                    }
                }

                if (bestScore < float.MaxValue)
                    Put(h, best, bestYaw, 0f);
                else
                    skipped.Add(h.Name);
            }

            // The ground: the sandbox's voxel terrain, the map's size, these streets and pads.
            var settings = ground.GetComponent<VoxelTerrainSettings>();
            var sso = new SerializedObject(settings);
            SetVectors(sso.FindProperty("_streets"), streets);
            SetVectors(sso.FindProperty("_pads"), pads);
            sso.FindProperty("_roadHalfWidth").floatValue = TOWN_ROAD_HALF;
            sso.ApplyModifiedPropertiesWithoutUndo();
            foreach (VoxelStructure s in ground.GetComponentsInChildren<VoxelStructure>())
            {
                var gso = new SerializedObject(s);
                Vector3Int size = gso.FindProperty("_size").vector3IntValue;
                gso.FindProperty("_size").vector3IntValue = new Vector3Int(Mathf.RoundToInt(MAP / 0.1f), size.y, Mathf.RoundToInt(MAP / 0.1f));
                gso.ApplyModifiedPropertiesWithoutUndo();
            }
            Transform bedrock = ground.transform.Find("Bedrock");
            if (bedrock != null)
                bedrock.localScale = new Vector3(MAP + 2f, bedrock.localScale.y, MAP + 2f);

            // The pond: SandboxPond digs it here (PondSite).
            var pond = new GameObject("PondSite");
            pond.transform.SetParent(root, false);
            pond.transform.position = pondCentre;
            pond.AddComponent<PondSite>().Configure(pondSize);

            // Zombie groups (H) and roach swarms (Y) come out on the main road, about as far ahead of the tank as in the sandbox.
            var hordeSite = new GameObject("HordeSpawnSite");
            hordeSite.transform.SetParent(root, false);
            hordeSite.transform.position = RoadPointAt(HORDE_X);
            hordeSite.AddComponent<HordeSpawnSite>();

            // The map's edge: walls nobody sees.
            Transform border = Group(root, "Border");
            float e = MAP * 0.5f + 0.25f;
            foreach ((string n, Vector3 c, Vector3 size) in new[]
                     {
                         ("Border_N", new Vector3(0f, 2f, e), new Vector3(MAP + 1f, 4f, 0.5f)),
                         ("Border_S", new Vector3(0f, 2f, -e), new Vector3(MAP + 1f, 4f, 0.5f)),
                         ("Border_E", new Vector3(e, 2f, 0f), new Vector3(0.5f, 4f, MAP + 1f)),
                         ("Border_W", new Vector3(-e, 2f, 0f), new Vector3(0.5f, 4f, MAP + 1f))
                     })
            {
                var go = new GameObject(n);
                go.transform.SetParent(border, false);
                go.transform.position = c;
                go.AddComponent<BoxCollider>().size = size;
            }

            if (tank != null)
                PlaceTank(scene, tank);

            EditorSceneManager.SaveScene(scene, SCENE_PATH);
            AssetDatabase.SaveAssets();
            string report = $"[Village] Voxel town: {placed.Count} buildings placed, skipped: {string.Join(", ", skipped)}\n  " + string.Join("\n  ", placed);
            Debug.Log(report);
            File.WriteAllText(Path.Combine("Logs", "village-town.txt"), report);
        }

        private const string APOCALYPSE_PREFABS = "Assets/PolygonApocalypse/Prefabs/Buildings/SM_Bld_";
        private const string APOCALYPSE_MATERIALS = "Assets/Game/Materials/PolygonApocalypse";

        /// <summary>The pack's buildings our Brick House, Cottage, Burnt House and General Store are drawn from.</summary>
        private static readonly string[] ApocalypseOriginals = { "House_01", "House_03", "House_Burnt_01", "Shop_Small_01" };

        /// <summary>Whether the low-poly originals are placed for comparison: off, the town is voxel buildings only (the user).</summary>
        private const bool PLACE_ORIGINALS = false;

        /// <summary>The pack's materials are built-in Standard (pink under URP): each swapped for a URP Lit copy with its texture.</summary>
        private static void UrpMaterials(GameObject go)
        {
            EnsureFolder(APOCALYPSE_MATERIALS);
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material src = mats[i];
                    if (src == null || src.shader.name.StartsWith("Universal Render Pipeline"))
                        continue;
                    string path = $"{APOCALYPSE_MATERIALS}/MT_{src.name}.mat";
                    var urp = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (urp == null)
                    {
                        urp = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                        Texture tex = src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null;
                        urp.SetTexture("_BaseMap", tex);
                        urp.SetColor("_BaseColor", src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white);
                        urp.SetFloat("_Smoothness", 0.15f);
                        if (src.HasProperty("_Mode") && Mathf.Approximately(src.GetFloat("_Mode"), 1f))
                        {
                            urp.SetFloat("_AlphaClip", 1f);
                            urp.SetFloat("_Cutoff", src.HasProperty("_Cutoff") ? src.GetFloat("_Cutoff") : 0.5f);
                            urp.EnableKeyword("_ALPHATEST_ON");
                        }
                        AssetDatabase.CreateAsset(urp, path);
                    }
                    mats[i] = urp;
                }
                r.sharedMaterials = mats;
            }
        }

        private static void SetVectors(SerializedProperty array, List<Vector4> values)
        {
            array.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++)
                array.GetArrayElementAtIndex(i).vector4Value = values[i];
        }

        /// <summary>Where PlaceTank puts the tank: the main road where it passes SPAWN_X.</summary>
        private static Vector3 SpawnPoint() => RoadPointAt(SPAWN_X);

        /// <summary>Where the horde comes out (HordeSpawnSite): the main road this far east.</summary>
        private const float HORDE_X = -12f;

        /// <summary>The main road where it passes <paramref name="x"/>.</summary>
        private static Vector3 RoadPointAt(float x)
        {
            List<Vector3> road = Sample(Roads[0].Points, 10);
            int i = 0;
            while (i < road.Count - 2 && road[i].x < x)
                i++;
            return road[i];
        }
    }
}
