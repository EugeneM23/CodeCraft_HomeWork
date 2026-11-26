using System.Collections.Generic;
using Game.Voxels;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// A standing voxel target tank (prototype). Outside it is Tank_01 as the game shows it: a copy of
    /// the whole prefab with every behaviour, collider and body taken off before it wakes (no second
    /// tank), voxelized by Tank_01's own VoxelizedModel — the same parts, camouflage, decals and number.
    /// The voxels get box colliders (bullets hit and pierce them), and the hull is hollowed out only
    /// deep inside: armour all round, roof and floor included. In the hollow, cut to fit it: seats,
    /// levers, a lit panel, the engine in the stern, shells along a side, and four seated crewmen
    /// who pop in blood when hit (TankDummyCrew). The rules are TankDummyUseCase's; this builds the objects.
    /// </summary>
    public sealed class TankDummy : MonoBehaviour
    {
        [Tooltip("The tank whose look and voxel skin are taken (Tank_01).")]
        [SerializeField] private GameObject _tank;

        [Tooltip("Armour left round the hollow, m.")]
        [SerializeField] private float _armour = 0.06f;

        [SerializeField] private int _crew = 4;

        private const string HULL = "HullVisual";
        private const string TURRET = "TurretVisual";

        /// <summary>Two targets in the sandbox at load (off: the tank destruction lab has them now).</summary>
        private static readonly bool SANDBOX_TARGETS = false;

        private bool _built;

        /// <summary>The tank's own voxel size (its VoxelizedModel's): the hull grid's cells.</summary>
        private float _cell = TankDummyUseCase.VOXEL;

        /// <summary>
        /// The turret: its floor is opened under the hollow (it sits over the hull, nothing between), and the
        /// commander sits in it, in the middle, on that open floor.
        /// </summary>
        private float3 _commanderSeat;
        private bool _hasCommander;

        private readonly List<int3> _seats = new(4);

        private void Start() => Build();

        private void Build()
        {
            if (_built || _tank == null)
                return;
            _built = true;

            // The whole tank, under a switched-off holder: nothing in it wakes.
            var holder = new GameObject("Holder");
            holder.SetActive(false);
            GameObject copy = Instantiate(_tank, holder.transform, false);
            copy.name = "Tank";
            Strip(copy);
            SetLayer(copy.transform, gameObject.layer);
            copy.transform.SetParent(transform, false);
            Destroy(holder);

            // Its own VoxelizedModel voxelizes it as the game does; the bodies are made here (with colliders).
            var model = copy.GetComponent<VoxelizedModel>();
            if (model == null)
                return;
            _cell = (float)(typeof(VoxelizedModel).GetField("_voxelSize", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(model) ?? TankDummyUseCase.VOXEL);
            List<VoxelizedModel.Part> parts = model.Voxelize();
            DestroyImmediate(model);

            foreach (VoxelizedModel.Part part in parts)
                BuildPart(part);
        }

        private void BuildPart(VoxelizedModel.Part part)
        {
            MeshVoxelizer.Result grid = part.Grid;
            bool hull = part.Root.name == HULL;
            // The turret is a shell of armour too (it was solid steel: bullets only chipped it).
            bool turret = part.Root.name == TURRET;
            NativeArray<bool> hollow = hull || turret ? TankDummyUseCase.HollowOut(grid, _armour, _cell) : default;
            if (turret)
                _hasCommander = TankDummyUseCase.OpenTurretFloor(grid, hollow, _cell, out _commanderSeat);
            // The hull's roof is opened under the turret, so the turret and the hull are one space.
            Transform ring = hull ? part.Root.Find(TURRET) : null;
            if (ring != null)
                TankDummyUseCase.OpenHullRoof(grid, hollow, part.Root.InverseTransformPoint(ring.position), _cell);

            var go = new GameObject("Voxels") { layer = gameObject.layer };
            go.transform.SetParent(part.Root, false);
            VoxelBodySettings settings = TankDummyUseCase.MakeArmourSettings(_cell, grid.Origin, gameObject.layer);
            go.AddComponent<VoxelBody>().Init(grid.Size, grid.Voxels, grid.Palette, settings);
            foreach (MeshRenderer renderer in part.Renderers)
                renderer.enabled = false;

            if (hull)
                Furnish(part.Root, grid, hollow);
            else if (turret && _hasCommander)
                SpawnCrewman(part.Root, grid, hollow, _commanderSeat, null);
            if (hollow.IsCreated)
                hollow.Dispose();
        }

        /// <summary>Meshes only: every behaviour, collider and body of the copy goes (dependents first).</summary>
        private static void Strip(GameObject root)
        {
            for (int pass = 0; pass < 4; pass++)
            {
                Component[] all = root.GetComponentsInChildren<Component>(true);
                for (int i = all.Length - 1; i >= 0; i--)
                {
                    Component c = all[i];
                    if (c == null || c is Transform || c is MeshFilter || c is MeshRenderer || c is VoxelizedModel)
                        continue;
                    if (c is MonoBehaviour or Collider or Rigidbody or Joint or AudioSource or ParticleSystem or Light or
                        ParticleSystemRenderer or LineRenderer or TrailRenderer or Animator)
                        DestroyImmediate(c);
                }
            }
        }

        private static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform child in t)
                SetLayer(child, layer);
        }

        // ---------- The inside ----------

        /// <summary>The inside, laid out in the hollow's box and cut to the hollow itself, and the crew on its seats.</summary>
        private void Furnish(Transform hull, MeshVoxelizer.Result grid, NativeArray<bool> hollow)
        {
            if (!TankDummyUseCase.FurnishInside(grid, hollow, _cell, _seats, out float3 min, out int3 size,
                    out NativeArray<byte> voxels))
                return;

            VoxelBody inside = Spawn(hull, "Inside", size, voxels, min);
            for (int i = 0; i < _seats.Count && i < _crew; i++)
                SpawnCrewman(hull, grid, hollow, TankDummyUseCase.PlaceOnSeat(min, _seats[i]), inside);
        }

        /// <summary>A seated crewman, in khaki with a helmet, cut to the hollow: his own body, so a hit pops him.</summary>
        private void SpawnCrewman(Transform hull, MeshVoxelizer.Result grid, NativeArray<bool> hollow, float3 seat, VoxelBody inside)
        {
            if (!TankDummyUseCase.TryLayOutCrewman(grid, hollow, _cell, seat, out float3 at, out NativeArray<byte> voxels))
                return;

            VoxelBody body = Spawn(hull, "Crewman", TankDummyUseCase.CrewmanSize, voxels, at);
            body.gameObject.AddComponent<TankDummyCrew>().Watch(body, inside);
        }

        private VoxelBody Spawn(Transform parent, string name, int3 size, NativeArray<byte> voxels, float3 origin)
        {
            var go = new GameObject(name) { layer = gameObject.layer };
            go.transform.SetParent(parent, false);
            VoxelBodySettings settings = TankDummyUseCase.MakeInsideSettings(origin, gameObject.layer);
            VoxelBody body = go.AddComponent<VoxelBody>();
            body.Init(size, voxels, TankDummyUseCase.BuildPalette(), settings);
            return body;
        }

        // ---------- Placing in the sandbox ----------

        private const string RESOURCE = "TankDummy_01";

        /// <summary>
        /// Two target tanks ahead of the player's tank whenever the sandbox loads (VoxelSandboxStart in
        /// the scene): spawned from code, so the sandbox scene itself is left as it is.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Hook()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
            SpawnInSandbox();
        }

        private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) =>
            SpawnInSandbox();

        private static void SpawnInSandbox()
        {
            if (!SANDBOX_TARGETS)
                return;
            var start = FindFirstObjectByType<VoxelSandboxStart>();
            if (start == null || FindFirstObjectByType<TankDummy>() != null)
                return;
            var prefab = Resources.Load<GameObject>(RESOURCE);
            if (prefab == null)
                return;

            Transform player = start.Vehicle != null ? start.Vehicle.transform : start.transform;
            TankDummyUseCase.FlattenAxes(player.forward, out Vector3 forward, out Vector3 right);
            float playerGround = TankDummyUseCase.FindGroundUnder(player.position);
            for (int i = 0; i < 2; i++)
            {
                Vector3 at = TankDummyUseCase.PlaceSandboxTarget(player.position, forward, right, playerGround, i);
                // Broadside on to the player.
                Instantiate(prefab, at, Quaternion.LookRotation(right), null).name = RESOURCE;
            }
        }
    }
}
