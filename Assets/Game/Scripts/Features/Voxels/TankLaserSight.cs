using Atomic.Entities;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game
{
    /// <summary>
    /// A laser sight on the player's tank (the user: to see where we shoot): a small emitter on the turret's front over
    /// the gun, and a thin red line from it to where the shell will land - the first thing on the barrel's straight way
    /// (physics past the tank's own parts, and the horde's monsters, which have no colliders). The line fades out over
    /// <see cref="TankLaserSightUseCase.SHOW"/> m (the user: not that long, scattering after a while); the dot shows where
    /// it lands when that is within it. Two LineRenderers with Game/Laser; hidden while there is no tank or cannon. The
    /// rules live in <see cref="TankLaserSightUseCase"/>.
    /// </summary>
    public sealed class TankLaserSight : MonoBehaviour
    {
        private const float WIDTH = 0.022f;       // m: the line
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
            _dot = MakeLine("[LaserDot]", _dotMaterial, TankLaserSightUseCase.DOT);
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

            // Where the shell will land: along the barrel from the muzzle, stopped on a horde monster in the way.
            Vector3 muzzle = _muzzle.position;
            OnSomething = TankLaserSightUseCase.Cast(muzzle, _muzzle.forward, _root, Hits, out Vector3 end);
            if (TankLaserSightUseCase.TryStopOnMonster(muzzle, end, out Vector3 monster))
            {
                end = monster;
                OnSomething = true;
            }
            End = end;

            Camera cam = Camera.main; // perf-ok: cached by Unity since 2020.2
            TankLaserSightUseCase.Beam beam = TankLaserSightUseCase.ShapeBeam(_lens.position, end, OnSomething,
                cam != null ? cam.transform.right : Vector3.right);
            Draw(beam);
        }

        // The line from the emitter, fading out; the dot at the hit.
        private void Draw(in TankLaserSightUseCase.Beam beam)
        {
            if (!beam.Visible)
            {
                _line.enabled = _dot.enabled = false;
                return;
            }
            _points[0] = beam.From;
            _points[1] = beam.To;
            _line.SetPositions(_points);
            _line.startColor = Color.white;
            _line.endColor = new Color(1f, 1f, 1f, beam.EndAlpha);
            _line.enabled = true;

            _dot.enabled = beam.DotVisible;
            if (!beam.DotVisible)
                return;
            _points[0] = beam.DotFrom;
            _points[1] = beam.DotTo;
            _dot.SetPositions(_points);
            var c = new Color(1f, 1f, 1f, beam.DotAlpha);
            _dot.startColor = c;
            _dot.endColor = c;
        }

        // The player's tank and its cannon's fire point, looked up again when the tank changes; the emitter is put on
        // the new tank's turret then.
        private bool FindMuzzle()
        {
            IEntity tank = TankLaserSightUseCase.FindPlayerTank();
            if (tank != _tank)
            {
                _tank = tank;
                TankLaserSightUseCase.FindMuzzle(tank, out _root, out _muzzle);
                if (_muzzle != null)
                    Mount(tank);
            }
            if (_emitter != null)
                _emitter.gameObject.SetActive(_muzzle != null);
            return _muzzle != null && _emitter != null && _muzzle.gameObject.activeInHierarchy;
        }

        // The emitter on the visible turret (it rocks on the hull's springs with it), worked out with the tank as it is now.
        private void Mount(IEntity tank)
        {
            if (!TankLaserSightUseCase.PickMount(tank, _root, out Transform pivot, out Transform turret))
                return;
            if (_emitter == null)
                _emitter = MakeEmitter();
            Vector3 at = TankLaserSightUseCase.MountPoint(pivot.position, _muzzle.position, _muzzle.forward, turret.up,
                TankLaserSightUseCase.MOUNT_OUT, TankLaserSightUseCase.MOUNT_UP);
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
