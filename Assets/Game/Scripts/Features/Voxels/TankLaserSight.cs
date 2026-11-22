using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game
{
    /// <summary>
    /// A laser sight on the player's cannon (the user: to see where we shoot): a thin red line from the muzzle along
    /// the barrel - the way the shell flies, straight - to the first thing it meets, and a dot there. The tank's own
    /// parts are passed over. Drawn with two LineRenderers and Game/Laser; hidden while there is no tank or cannon.
    /// </summary>
    public sealed class TankLaserSight : MonoBehaviour
    {
        private const float REACH = 45f;          // m it shows for at most
        private const float WIDTH = 0.022f;       // m: the line
        private const float DOT = 0.16f;          // m: the dot
        private const float DOT_OUT = 0.03f;      // m out from the surface the dot sits, towards the muzzle
        private const string MATERIAL = "Vfx/Laser";
        private static readonly int DotId = Shader.PropertyToID("_Dot");
        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        private LineRenderer _line;
        private LineRenderer _dot;
        private Material _lineMaterial;
        private Material _dotMaterial;
        private IEntity _tank;
        private Transform _root;
        private Transform _muzzle;
        private readonly Vector3[] _points = new Vector3[2];

        /// <summary>Where the line ends and whether it met something (for tests and the debug readout).</summary>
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
        private void LateUpdate() // perf-ok: one ray and two line updates a frame, drawn after the turret moved
        {
            if (!FindMuzzle())
            {
                _line.enabled = _dot.enabled = false;
                return;
            }

            Vector3 from = _muzzle.position;
            Vector3 way = _muzzle.forward;
            OnSomething = Cast(from, way, _root, out Vector3 end);
            End = end;

            _points[0] = from;
            _points[1] = end;
            _line.SetPositions(_points);
            _line.enabled = true;

            _dot.enabled = OnSomething;
            if (OnSomething)
            {
                // A short line across the view at the hit: with View alignment and the dot shading it is a soft spot.
                Camera cam = Camera.main; // perf-ok: cached by Unity since 2020.2
                Vector3 side = cam != null ? cam.transform.right : Vector3.right;
                Vector3 at = end - way * DOT_OUT;
                _points[0] = at - side * (DOT * 0.5f);
                _points[1] = at + side * (DOT * 0.5f);
                _dot.SetPositions(_points);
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

        // The player's tank and its cannon's fire point, looked up again when the tank changes.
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
                }
            }
            return _muzzle != null && _muzzle.gameObject.activeInHierarchy;
        }

        private void OnDestroy()
        {
            if (_lineMaterial != null)
                Destroy(_lineMaterial);
            if (_dotMaterial != null)
                Destroy(_dotMaterial);
        }
    }
}
