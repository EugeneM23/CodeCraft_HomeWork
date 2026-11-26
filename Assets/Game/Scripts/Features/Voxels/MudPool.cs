using Game.Voxels;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game
{
    /// <summary>
    /// Draft: a pool of liquid mud in the sandbox. A bowl is dug in the voxel ground and a surface of
    /// voxel columns lies over it; the columns move as a height field (waves that spread, bounce off the
    /// rim and settle). The player's tank sinks into it about half way, pushes the mud aside where its hull
    /// is (waves and a wake), is dragged and throws mud when it moves. Drawn instanced, no GameObject per
    /// cell. Put up by code at the sandbox's start (the scene is not touched). The mud's rules are
    /// MudPoolUseCase's.
    /// </summary>
    public sealed class MudPool : MonoBehaviour
    {
        private const int CELLS = MudPoolUseCase.N * MudPoolUseCase.N;

        private readonly float[] _h = new float[CELLS];
        private readonly float[] _v = new float[CELLS];
        private readonly bool[] _inside = new bool[CELLS];
        private readonly Matrix4x4[] _dark = new Matrix4x4[CELLS];
        private readonly Matrix4x4[] _light = new Matrix4x4[CELLS];
        private int _darkCount;
        private int _lightCount;

        private float _level;
        private bool _ready;
        private float _carry;
        private float _splashDebt;

        private Rigidbody _tank;
        private Bounds _hullLocal;

        private Mesh _mesh;
        private Material _darkMaterial;
        private Material _lightMaterial;
        private bool _drawing;

        private static readonly RaycastHit[] s_hits = new RaycastHit[16];
        private static readonly Collider[] s_near = new Collider[32];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
            SpawnInSandbox();
        }

        private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) =>
            SpawnInSandbox();

        /// <summary>Put aside by the user (2026-11-18): the pool is not spawned until this is turned back on.</summary>
        private const bool ENABLED = false;

        private static void SpawnInSandbox()
        {
            if (!ENABLED)
                return;
            var start = FindFirstObjectByType<VoxelSandboxStart>();
            if (start == null || FindFirstObjectByType<MudPool>() != null)
                return;
            Transform player = start.Vehicle != null ? start.Vehicle.transform : start.transform;
            var go = new GameObject("[MudPool]");
            go.transform.position = MudPoolUseCase.PickSpot(player.position, player.forward);
            go.AddComponent<MudPool>()._tank = start.Vehicle != null ? start.Vehicle.GetComponent<Rigidbody>() : null;
        }

        private System.Collections.IEnumerator Start()
        {
            // The voxel ground gets its colliders after load: wait for it, then take the first spot round the
            // asked one where the ground is open (no house, wall or tree over it).
            Vector3 asked = transform.position;
            RaycastHit hit = default;
            Vector3 centre = asked;
            for (float t = 0f; t < 15f && hit.collider == null; t += 0.5f)
            {
                for (int k = 0; k < 24 && hit.collider == null; k++)
                {
                    Vector3 c = MudPoolUseCase.ComputeCandidate(asked, k);
                    if (_tank != null && MudPoolUseCase.IsUnderTank(c, _tank.position))
                        continue;
                    if (MudPoolUseCase.TryFindOpenGround(c, s_hits, s_near, out RaycastHit h))
                    {
                        hit = h;
                        centre = c;
                    }
                }
                if (hit.collider == null)
                    yield return new WaitForSeconds(0.5f);
            }
            if (hit.collider == null)
                yield break;

            VoxelBody ground = hit.collider.GetComponentInParent<VoxelBody>();
            ground.CarveCrater(hit.point, MudPoolUseCase.RADIUS + MudPoolUseCase.CELL, 28f, 0f, 0);
            _level = MudPoolUseCase.ComputeLevel(hit.point.y);
            transform.position = new Vector3(centre.x, _level, centre.z);

            // The bowl's colliders are rebuilt at the end of the frame: wait, then keep only the cells over the dug ground.
            yield return null;
            yield return null;
            MudPoolUseCase.MarkMudCells(_inside, centre, _level, s_hits);

            if (_tank != null)
                _hullLocal = MudPoolUseCase.MeasureHull(_tank);
            CreateLook();
            _ready = true;
        }

        private void Update()
        {
            if (!_ready)
                return;
            _carry += Mathf.Min(Time.deltaTime, 0.1f);
            while (_carry >= MudPoolUseCase.STEP)
            {
                _carry -= MudPoolUseCase.STEP;
                if (_tank != null)
                    MudPoolUseCase.Displace(_h, _v, _inside, _tank.transform, _hullLocal, transform.position, _level);
                MudPoolUseCase.StepWaves(_h, _v, _inside);
            }
            DragTank(Time.deltaTime);
            MudPoolUseCase.BuildMatrices(_h, _inside, transform.position, _level, _dark, _light, out _darkCount, out _lightCount);
        }

        /// <summary>A tank in the mud is held back and throws mud when it moves.</summary>
        private void DragTank(float dt)
        {
            if (_tank == null || !MudPoolUseCase.IsInMud(_tank.worldCenterOfMass, transform.position, _level))
                return;

            Vector3 v = _tank.linearVelocity;
            _tank.linearVelocity = MudPoolUseCase.ApplyDrag(v, dt);

            VoxelDebris debris = VoxelWorld.Instance != null ? VoxelWorld.Instance.Debris : null;
            if (debris != null)
                MudPoolUseCase.Splash(debris, _tank.transform, _hullLocal, v, _level, dt, ref _splashDebt);
        }

        // ---------- Drawing ----------

        private void CreateLook()
        {
            _mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (_mesh == null || shader == null)
                return;
            _darkMaterial = Wet(shader, new Color(0.29f, 0.2f, 0.13f));
            _lightMaterial = Wet(shader, new Color(0.42f, 0.31f, 0.2f));
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            _drawing = true;
        }

        private static Material Wet(Shader shader, Color colour)
        {
            var m = new Material(shader) { enableInstancing = true, name = "Mud (runtime)" };
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Smoothness", 0.82f);
            m.SetFloat("_Metallic", 0f);
            return m;
        }

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (camera == null || (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView))
                return;
            Draw(camera, _darkMaterial, _dark, _darkCount);
            Draw(camera, _lightMaterial, _light, _lightCount);
        }

        private void Draw(Camera camera, Material material, Matrix4x4[] matrices, int count)
        {
            if (count == 0 || material == null)
                return;
            const float side = MudPoolUseCase.N * MudPoolUseCase.CELL;
            var rp = new RenderParams(material)
            {
                camera = camera,
                worldBounds = new Bounds(transform.position, new Vector3(side, 4f, side)),
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = true
            };
            for (int start = 0; start < count; start += 1023)
                Graphics.RenderMeshInstanced(rp, _mesh, 0, matrices, Mathf.Min(1023, count - start), start);
        }

        private void OnDestroy()
        {
            if (_drawing)
                RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            if (_darkMaterial != null) Destroy(_darkMaterial);
            if (_lightMaterial != null) Destroy(_lightMaterial);
        }
    }
}
