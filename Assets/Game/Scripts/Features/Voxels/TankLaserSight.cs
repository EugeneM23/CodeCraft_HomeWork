using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game
{
    /// <summary>
    /// A laser sight on the player's tank (the user: to see where we shoot): a small emitter on the turret's front over
    /// the gun, and a thin red line from it to where the shell will land - the first thing on the barrel's straight way
    /// (physics past the tank's own parts, and the horde's monsters, which have no colliders). The line fades out over
    /// <see cref="SHOW"/> m (the user: not that long, scattering after a while); the dot shows where it lands when that
    /// is within it. Two LineRenderers with Game/Laser; hidden while there is no tank or cannon.
    /// </summary>
    public sealed class TankLaserSight : MonoBehaviour
    {
        private const float REACH = 45f;          // m the shell's way is looked along
        private const float SHOW = 14f;           // m the line fades out over
        private const float SHELL_RADIUS = 0.3f;  // m: a shell meets a horde monster this far off its line (BulletMoveBehaviour)
        private const float WIDTH = 0.022f;       // m: the line
        private const float DOT = 0.16f;          // m: the dot
        private const float DOT_FAR = 0.35f;      // the dot's brightness at the far end of SHOW
        private const float DOT_OUT = 0.03f;      // m out from the surface the dot sits, towards the emitter
        // The emitter (the user: over the gun, on the turret): this far out from the turret's middle along the gun, this
        // far over the gun's axis.
        private const float MOUNT_OUT = 0.95f;
        private const float MOUNT_UP = 0.3f;
        private static readonly Vector3 EmitterSize = new(0.1f, 0.08f, 0.18f);
        private const string MATERIAL = "Vfx/Laser";
        private static readonly int DotId = Shader.PropertyToID("_Dot");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        private LineRenderer _line;
        private LineRenderer _dot;
        private Material _lineMaterial;
        private Material _dotMaterial;
        private Material _caseMaterial;
        private Material _lensMaterial;
        private IEntity _tank;
        private Transform _root;
        private Transform _muzzle;
        private Transform _emitter;  // the case on the turret
        private Transform _lens;     // its front: where the line starts
        private readonly Vector3[] _points = new Vector3[2];

        /// <summary>Where the shell's way ends and whether it met something (for tests and the debug readout).</summary>
        public Vector3 End { get; private set; }
        public bool OnSomething { get; private set; }

        private void Awake()
        {
            Material shared = Resources.Load<Material>(MATERIAL);
            if (shared == null)
            {
                Shader shader = Shader.Find("Game/Laser");
                if (shader == null)
                {
                    enabled = false;
                    return;
                }
                shared = new Material(shader);
            }
            _lineMaterial = new Material(shared);
            _lineMaterial.SetFloat(FadeId, 0f); // the fade over SHOW comes from the line's end colour
            _dotMaterial = new Material(shared);
            _dotMaterial.SetFloat(DotId, 1f);
            _line = MakeLine("[LaserSight]", _lineMaterial, WIDTH);
            _dot = MakeLine("[LaserDot]", _dotMaterial, DOT);
        }

        private LineRenderer MakeLine(string name, Material material, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.widthMultiplier = width;
            line.alignment = LineAlignment.View;
            line.textureMode = LineTextureMode.Stretch;
            line.numCapVertices = 0;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.lightProbeUsage = LightProbeUsage.Off;
            line.reflectionProbeUsage = ReflectionProbeUsage.Off;
            line.enabled = false;
            return line;
        }

        // After the turret has turned this frame: the line is where the barrel is now.
        private void LateUpdate() // perf-ok: one ray, one horde sweep and two line updates a frame, after the turret moved
        {
            if (!FindMuzzle())
            {
                _line.enabled = _dot.enabled = false;
                return;
            }

            // Where the shell will land: along the barrel from the muzzle.
            Vector3 muzzle = _muzzle.position;
            Vector3 way = _muzzle.forward;
            OnSomething = Cast(muzzle, way, _root, out Vector3 end);
            // The horde's monsters have no colliders (the user: stop on zombies and roaches too): the same swept test
            // the shells use, along the way up to where physics stopped it.
            if (GameContext.TryGetInstance(out GameContext game) && game.TryGetEnemyTargets(out IEnemyTargets targets)
                && targets is EnemyTargets all && all.AliveCount > 0
                && all.RaycastNonPhysical(muzzle, end, SHELL_RADIUS, out EnemyRef _, out Vector3 monster))
            {
                end = monster;
                OnSomething = true;
            }
            End = end;

            // The line: from the emitter onto that point, fading out over SHOW.
            Vector3 from = _lens.position;
            Vector3 toEnd = end - from;
            float distance = toEnd.magnitude;
            if (distance < 1e-3f)
            {
                _line.enabled = _dot.enabled = false;
                return;
            }
            Vector3 dir = toEnd / distance;
            float shown = Mathf.Min(distance, SHOW);
            float far = 1f - shown / SHOW; // what is left of it where the line stops
            _points[0] = from;
            _points[1] = from + dir * shown;
            _line.SetPositions(_points);
            _line.startColor = Color.white;
            _line.endColor = new Color(1f, 1f, 1f, far * far);
            _line.enabled = true;

            _dot.enabled = OnSomething && distance <= SHOW;
            if (_dot.enabled)
            {
                // A short line across the view at the hit: with View alignment and the dot shading it is a soft spot.
                Camera cam = Camera.main; // perf-ok: cached by Unity since 2020.2
                Vector3 side = cam != null ? cam.transform.right : Vector3.right;
                Vector3 at = end - dir * DOT_OUT;
                _points[0] = at - side * (DOT * 0.5f);
                _points[1] = at + side * (DOT * 0.5f);
                _dot.SetPositions(_points);
                var c = new Color(1f, 1f, 1f, Mathf.Lerp(1f, DOT_FAR, distance / SHOW));
                _dot.startColor = c;
                _dot.endColor = c;
            }
        }

        /// <summary>
        /// The first hit along the way within REACH that is not part of <paramref name="own"/> (the tank itself), or
        /// the far end of the reach. True when it met something.
        /// </summary>
        public static bool Cast(Vector3 from, Vector3 way, Transform own, out Vector3 end)
        {
            end = from + way * REACH;
            int n = Physics.RaycastNonAlloc(from, way, Hits, REACH, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = REACH;
            bool hit = false;
            for (int i = 0; i < n; i++)
            {
                if (own != null && Hits[i].transform.IsChildOf(own))
                    continue;
                if (Hits[i].distance < best)
                {
                    best = Hits[i].distance;
                    end = Hits[i].point;
                    hit = true;
                }
            }
            return hit;
        }

        /// <summary>
        /// Where the emitter sits: on the gun's axis <paramref name="out"/> m from the turret's middle (the pivot,
        /// at the gun's height), and <paramref name="up"/> m over it.
        /// </summary>
        public static Vector3 MountPoint(Vector3 pivot, Vector3 muzzle, Vector3 gunForward, Vector3 turretUp, float @out, float up)
        {
            Vector3 flat = new(gunForward.x, 0f, gunForward.z);
            flat = flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector3.forward;
            Vector3 middle = new(pivot.x, muzzle.y, pivot.z);
            return middle + flat * @out + turretUp * up;
        }

        // The player's tank and its cannon's fire point, looked up again when the tank changes; the emitter is put on
        // the new tank's turret then.
        private bool FindMuzzle()
        {
            IEntity tank = null;
            if (GameContext.TryGetInstance(out GameContext game) && game.TryGetPlayerContext(out PlayerContext player)
                && player.TryGetCharacter(out IReactiveVariable<IEntity> character))
                tank = character.Value;
            if (tank != _tank)
            {
                _tank = tank;
                _muzzle = null;
                _root = null;
                if (tank != null)
                {
                    tank.TryGetTransform(out _root);
                    if (tank.TryGetWeapon(out IReactiveVariable<IEntity> cannon) && cannon.Value != null)
                        cannon.Value.TryGetFirePoint(out _muzzle);
                    if (_muzzle != null)
                        Mount(tank);
                }
            }
            if (_emitter != null)
                _emitter.gameObject.SetActive(_muzzle != null);
            return _muzzle != null && _emitter != null && _muzzle.gameObject.activeInHierarchy;
        }

        // The emitter on the visible turret (it rocks on the hull's springs with it), worked out with the tank as it is now.
        private void Mount(IEntity tank)
        {
            Transform pivot = tank.TryGetTurretPivot(out Transform p) && p != null ? p : _root;
            Transform turret = tank.TryGetTurretVisual(out Transform v) && v != null ? v : pivot;
            if (pivot == null || turret == null)
                return;
            if (_emitter == null)
                _emitter = MakeEmitter();
            Vector3 at = MountPoint(pivot.position, _muzzle.position, _muzzle.forward, turret.up, MOUNT_OUT, MOUNT_UP);
            _emitter.SetParent(turret, true);
            _emitter.SetPositionAndRotation(at, Quaternion.LookRotation(_muzzle.forward, turret.up));
        }

        // A small dark case with a red lens at its front; the line starts at the lens.
        private Transform MakeEmitter()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            _caseMaterial = new Material(lit) { color = new Color(0.08f, 0.08f, 0.09f) };
            _lensMaterial = new Material(lit) { color = new Color(0.6f, 0.05f, 0.03f) };
            _lensMaterial.EnableKeyword("_EMISSION");
            _lensMaterial.SetColor(EmissionColorId, new Color(1f, 0.08f, 0.04f) * 3f);

            var root = new GameObject("[LaserEmitter]").transform;
            Part(root, Vector3.zero, EmitterSize, _caseMaterial);
            Part(root, new Vector3(0f, 0f, EmitterSize.z * 0.5f), new Vector3(0.05f, 0.05f, 0.015f), _lensMaterial);
            _lens = new GameObject("Lens").transform;
            _lens.SetParent(root, false);
            _lens.localPosition = new Vector3(0f, 0f, EmitterSize.z * 0.5f + 0.01f);
            return root;
        }

        private static void Part(Transform parent, Vector3 local, Vector3 size, Material material)
        {
            GameObject shape = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(shape.GetComponent<Collider>());
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = local;
            shape.transform.localScale = size;
            Renderer r = shape.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void OnDestroy()
        {
            if (_lineMaterial != null)
                Destroy(_lineMaterial);
            if (_dotMaterial != null)
                Destroy(_dotMaterial);
            if (_caseMaterial != null)
                Destroy(_caseMaterial);
            if (_lensMaterial != null)
                Destroy(_lensMaterial);
            if (_emitter != null)
                Destroy(_emitter.gameObject);
        }
    }
}
