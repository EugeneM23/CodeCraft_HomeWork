using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game
{
    /// <summary>
    /// The armour stand in the tank destruction lab (next to TankLab): left mouse fires an armour-piercing shell from
    /// the camera at the point under the cursor. The shell's path is traced through the target's armour at once
    /// (ArmourShotUseCase) and played back by a glowing tracer slowed down to be followed: ricochets fly off with
    /// sparks and a ping, non-penetrations leave a scorched dent, penetrations punch the hole and go on inside to the
    /// crew and modules. Every hit gets a line in the readout and a marker on the tank; B shows the armour map
    /// (thin green → thick red, spaced armour blue). What each hit does is ArmourLabUseCase's.
    /// </summary>
    public sealed class TankArmourLab : MonoBehaviour
    {
        [SerializeField] private Camera _camera;

        [Tooltip("The shell type loaded (Q switches): its numbers come from TankAmmoConfig, as the player tank's.")]
        [SerializeField] private ShellKind _kind = ShellKind.ArmourPiercing;

        [Tooltip("Seconds between shells.")]
        [SerializeField] private float _reload = 0.35f;

        [Tooltip("How fast (m/s) the tracer plays the shell's path: slowed down from the real speed so it can be followed.")]
        [SerializeField] private float _tracerSpeed = 70f;

        [Tooltip("Radius (m) of the bite a penetration takes (tough armour halves it).")]
        [SerializeField] private float _holeRadius = 0.26f;

        [Tooltip("Lines kept in the readout.")]
        [SerializeField] private int _lines = 9;

        private sealed class Shot
        {
            public readonly List<ArmourHit> Hits = new();
            public readonly List<Vector3> Path = new();
            public float Length;
            public float Played;
            public int Next;
            public Transform Tracer;
            public ShellKind Kind;
        }

        private struct Marker
        {
            public Vector3 Point;
            public string Text;
            public Color Color;
            public float Until;
        }

        private readonly List<Shot> _shots = new();
        private readonly List<Shot> _free = new();
        private readonly List<string> _log = new();
        private readonly List<Marker> _markers = new();
        private float _nextShot;
        private bool _map;
        private readonly List<GameObject> _maps = new();
        private GUIStyle _style;
        private GUIStyle _markerStyle;
        private int _shotNumber;

        /// <summary>The loaded type's armour numbers (TankAmmoConfig).</summary>
        public ArmourShell Shell => ArmourLabUseCase.ShellOf(_kind, GetAmmo());

        public ShellKind Kind
        {
            get => _kind;
            set => _kind = value;
        }

        // The lab is its scene's root (no level context there): it loads the shell types itself, takes the level's
        // sparks when there is a level, else makes its own and destroys them with itself.
        private TankAmmoConfig _ammo;
        private VoxelSparks _sparks;
        private bool _ownsSparks;

        private TankAmmoConfig GetAmmo() => _ammo != null ? _ammo : _ammo = TankAmmoConfig.Load();

        private VoxelSparks GetSparks()
        {
            if (CombatVfxUseCase.Find(ref _sparks) == null)
            {
                _sparks = VoxelSparks.Create();
                _ownsSparks = true;
            }

            return _sparks;
        }

        private void OnDestroy()
        {
            if (_ownsSparks && _sparks != null)
                Destroy(_sparks.gameObject);
        }

        /// <summary>The readout's lines, newest last.</summary>
        public IReadOnlyList<string> Log => _log;

        public Camera Camera
        {
            get => _camera;
            set => _camera = value;
        }

        private void Awake()
        {
            if (_camera == null)
                _camera = Camera.main;
        }

        private void Update() // perf-ok: the lab's own input and shells, not the game
        {
            Mouse mouse = Mouse.current;
            Keyboard keyboard = Keyboard.current;
            if (mouse != null && _camera != null && mouse.leftButton.isPressed &&
                (keyboard == null || !keyboard.shiftKey.isPressed) && TimerUseCase.TryFire(ref _nextShot, Time.time, _reload))
            {
                Ray ray = _camera.ScreenPointToRay(mouse.position.ReadValue());
                Vector3 from = LabRigUseCase.ComputeMuzzle(_camera.transform, 0.25f);
                Fire(from, LabRigUseCase.PickAimPoint(ray) - from);
            }

            if (keyboard != null && keyboard.bKey.wasPressedThisFrame)
                ToggleMap();
            if (AmmoInput.SwitchPressed())
                _kind = AmmoUseCase.Next(_kind);

            Play(Time.deltaTime);
        }

        /// <summary>Fires a shell: traces it now, plays it back over the next frames.</summary>
        public void Fire(Vector3 from, Vector3 direction)
        {
            Shot shot = _free.Count > 0 ? Take() : new Shot();
            shot.Kind = _kind;
            ArmourShotUseCase.Trace(from, direction, ArmourLabUseCase.ShellOf(_kind, GetAmmo()), Random.Range(-1f, 1f), shot.Hits, shot.Path,
                explosive: _kind == ShellKind.HighExplosive);
            shot.Length = GeometryUseCase.PathLength(shot.Path);
            shot.Played = 0f;
            shot.Next = 0;
            shot.Tracer = MakeTracer();
            _shots.Add(shot);
            _shotNumber++;
        }

        private Shot Take()
        {
            Shot shot = _free[^1];
            _free.RemoveAt(_free.Count - 1);
            return shot;
        }

        /// <summary>Plays every shell in flight on to where it is now; its events go off as the tracer passes them.</summary>
        private void Play(float dt)
        {
            for (int s = _shots.Count - 1; s >= 0; s--)
            {
                Shot shot = _shots[s];
                shot.Played += _tracerSpeed * dt;
                while (ArmourLabUseCase.IsHitDue(shot.Hits, shot.Next, shot.Played))
                    Apply(shot.Kind, shot.Hits[shot.Next++]);

                if (shot.Tracer != null &&
                    GeometryUseCase.SampleAlongPath(shot.Path, shot.Played, out Vector3 position, out Vector3 direction))
                    LabRigUseCase.PlaceTracer(shot.Tracer, position, direction);
                if (shot.Played < shot.Length)
                    continue;
                while (shot.Next < shot.Hits.Count)
                    Apply(shot.Kind, shot.Hits[shot.Next++]);
                if (shot.Tracer != null)
                    Destroy(shot.Tracer.gameObject);
                shot.Tracer = null;
                _shots.RemoveAt(s);
                _free.Add(shot);
            }

            for (int i = _markers.Count - 1; i >= 0; i--)
                if (Time.time > _markers[i].Until)
                    _markers.RemoveAt(i);
        }

        /// <summary>One event of a shell: its effects on the tank, a line and a marker.</summary>
        private void Apply(ShellKind kind, in ArmourHit hit)
        {
            if (!ArmourLabUseCase.ApplyHit(kind, hit, _holeRadius, GetAmmo(), GetSparks(), out ArmourMarkSpec mark))
                return;
            if (mark.Width > 0f)
                Mark(hit, mark);

            hit.Armour.Report(GameContext.TryGetInstance(out GameContext game) ? game : null, hit);
            string line = Line(kind, hit);
            ArmourLabUseCase.AddCapped(_log, line, _lines);
            Debug.Log("[Armour] " + line);
            ArmourOutcome outcome = hit.Result.Outcome;
            _markers.Add(new Marker
            {
                Point = hit.Point, Text = ArmourMath.Label(outcome), Color = ArmourLabUseCase.PickOutcomeColour(outcome),
                Until = Time.time + 5f
            });
        }

        /// <summary>The readout line with the shell type first: «[ББ] ВЛД: …».</summary>
        public string Line(ShellKind kind, in ArmourHit hit) => ArmourLabUseCase.FormatLine(kind, hit, GetAmmo());

        /// <summary>The readout line of a hit: zone, nominal and effective mm, angle, penetration, the outcome.</summary>
        public static string Line(in ArmourHit hit) => ArmourLabUseCase.FormatLine(hit);

        // ---------- Marks ----------

        /// <summary>Most scorch and scratch marks kept; the oldest goes first.</summary>
        private const int MAX_MARKS = 96;

        private readonly Queue<GameObject> _marks = new();
        private static readonly Dictionary<Color32, Material> s_markMaterials = new();

        /// <summary>
        /// A flat mark on the struck plate (a scorch, a scratch): a thin tile just over the surface, on the struck
        /// body so it turns with it. The voxelized tank's palette is full, so voxels cannot be repainted for it.
        /// </summary>
        private void Mark(in ArmourHit hit, in ArmourMarkSpec spec)
        {
            if (hit.Body == null)
                return;
            ArmourLabUseCase.ComputeMarkPose(hit, spec.Along, out Vector3 position, out Quaternion rotation);
            var mark = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mark.name = "ArmourMark";
            DestroyImmediate(mark.GetComponent<Collider>());
            mark.transform.SetPositionAndRotation(position, rotation);
            mark.transform.localScale = new Vector3(spec.Width, spec.Length, 0.008f);
            mark.transform.SetParent(hit.Body.transform, true);
            var renderer = mark.GetComponent<Renderer>();
            renderer.sharedMaterial = MarkMaterial(spec.Color);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _marks.Enqueue(mark);
            while (_marks.Count > MAX_MARKS)
            {
                GameObject old = _marks.Dequeue();
                if (old != null)
                    Destroy(old);
            }
        }

        private static Material MarkMaterial(Color32 color)
        {
            if (s_markMaterials.TryGetValue(color, out Material material) && material != null)
                return material;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            material = new Material(shader) { name = "ArmourMark", color = color };
            s_markMaterials[color] = material;
            return material;
        }

        private static Material s_tracer;

        private static Transform MakeTracer()
        {
            if (s_tracer == null)
                s_tracer = LabRigUseCase.CreateUnlitMaterial(new Color(4f, 2.6f, 1f));
            return LabRigUseCase.CreateTracer(s_tracer, new Vector3(0.06f, 0.06f, 0.7f), "ArmourShell");
        }

        // ---------- The armour map ----------

        public bool MapShown => _map;

        /// <summary>Shows or hides the armour map on every armoured tank in the scene (rebuilt on each showing: holes count).</summary>
        public void ToggleMap()
        {
            _map = !_map;
            foreach (GameObject map in _maps)
                if (map != null)
                    Destroy(map);
            _maps.Clear();
            if (!_map)
                return;
            foreach (TankArmour armour in FindObjectsByType<TankArmour>(FindObjectsSortMode.None))
                _maps.Add(ArmourMapBuilder.Build(armour));
        }

        // ---------- Readout ----------

        private void OnGUI()
        {
            _style ??= new GUIStyle(GUI.skin.label) { fontSize = 15, richText = true };
            _markerStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };

            GUI.Label(new Rect(16, 60, 1000, 60), ArmourLabUseCase.FormatHint(GetAmmo().Get(_kind)), _style);

            float y = Screen.height - 24f * (_log.Count + 1) - 12f;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(10, y - 6, 880, 24f * _log.Count + 12), Texture2D.whiteTexture);
            GUI.color = Color.white;
            for (int i = 0; i < _log.Count; i++)
                GUI.Label(new Rect(16, y + 24f * i, 870, 24), _log[i], _style);

            if (_camera == null)
                return;
            foreach (Marker marker in _markers)
            {
                Vector3 screen = _camera.WorldToScreenPoint(marker.Point);
                if (screen.z <= 0f)
                    continue;
                var rect = new Rect(screen.x - 90f, Screen.height - screen.y - 30f, 180f, 22f);
                GUI.color = new Color(0f, 0f, 0f, 0.8f);
                GUI.Label(new Rect(rect.x + 1, rect.y + 1, rect.width, rect.height), marker.Text, _markerStyle);
                GUI.color = marker.Color;
                GUI.Label(rect, marker.Text, _markerStyle);
            }

            GUI.color = Color.white;
        }
    }
}
