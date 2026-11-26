using System.Collections;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Prototype (the user): an underground worm. A crack opens in the ground far off and runs at the player, the earth
    /// breaking along it; some way short of the player the ground bursts and the monster (a cube for now) tears out of
    /// it, stands a few seconds, then leaps and dives back into the ground. U in the sandbox (EnemyTankSpawner).
    /// Where it goes and what it breaks is <see cref="WormCrackUseCase"/>'s, <see cref="WormMoveUseCase"/>'s and
    /// <see cref="WormGroundUseCase"/>'s; here only the phases run and the body and the rift's light are shown.
    /// </summary>
    public sealed class WormPrototype : MonoBehaviour
    {
        private const float CRACK_TIMEOUT = 12f;
        private const float IDLE_TIME = 3f;
        private static readonly Vector3 BODY = new(1.6f, 4f, 1.6f);

        private static readonly Color SKIN = new(0.35f, 0.12f, 0.22f);
        private static readonly RaycastHit[] s_hits = new RaycastHit[16];

        /// <summary>XZ corners of the ground it may come out of (the sandbox's map, a margin in).</summary>
        public static Vector2 MapMin { get; set; } = new(-1000f, -1000f);

        public static Vector2 MapMax { get; set; } = new(1000f, 1000f);

        private readonly PlayerTank _player = new();
        private Transform _body;
        private Light _glow;   // the light in the rift (the user: the crack lit from inside)

        /// <summary>A worm under the ground some way off the player, coming at it. Null — no player or no ground.</summary>
        public static WormPrototype Spawn()
        {
            if (SpawnSwitch.Off)
                return null; // the debug panel's «Все спавны выкл.»
            Atomic.Entities.MonoEntity entity = BossAgent.Create("[Worm]", Vector3.zero, Quaternion.identity);
            WormPrototype worm = entity.gameObject.AddComponent<WormPrototype>();
            global::AIKit.Entities.AIAgentInstaller.AddTo(entity, new WormActuator(worm), Graph());
            return worm;
        }

        // ---- What it does and in what order is its AI Kit graph's; each phase is the body's own (BeginPhase) ----

        public const string SURFACE = "Surface";
        public const string CRACK = "Crack";
        public const string BURST = "Burst";
        public const string WATCH = "Watch";
        public const string DIVE = "Dive";

        /// <summary>
        /// The worm's graph: <c>Brain ─► Start (once) → Run Phase Surface → Crack → Burst → Watch → Dive</c>. Surface — a
        /// spot 30 m off the player on a random side (none: it is gone); Crack — the rift runs at the player and stops 8 m
        /// short of it; Burst — it tears out; Watch — 3 s turned to the player; Dive — a leap into the ground, and it is gone.
        /// </summary>
        public static global::AIKit.BehaviorGraph Graph()
        {
            var g = new global::AIKit.BrainGraphBuilder();
            global::AIKit.AgentState start = g.Decision(new global::AIKit.StartReasoner(), 1, "Start");
            g.Chain(start,
                new global::AIKit.RunPhaseTask { Phase = SURFACE },
                new global::AIKit.RunPhaseTask { Phase = CRACK },
                new global::AIKit.RunPhaseTask { Phase = BURST },
                new global::AIKit.RunPhaseTask { Phase = WATCH },
                new global::AIKit.RunPhaseTask { Phase = DIVE });
            return g.Build();
        }

        private Vector3 _head;
        private Coroutine _phase;

        /// <summary>How the phase begun last stands.</summary>
        public global::AIKit.PhaseState PhaseState { get; private set; }

        /// <summary>Starts a phase of the worm (its graph's Run Phase). False — no such phase.</summary>
        public bool BeginPhase(string phase)
        {
            IEnumerator run;
            switch (phase)
            {
                case SURFACE:
                    _player.Refresh();
                    Transform player = _player.Transform;
                    // A random side, inside the map, over ground.
                    if (player == null || !WormCrackUseCase.TryPickStart(player.position, MapMin, MapMax, s_hits, out _head))
                    {
                        PhaseState = global::AIKit.PhaseState.Failed;
                        Destroy(gameObject);                  // nowhere to come up: it is gone
                        return true;
                    }
                    PhaseState = global::AIKit.PhaseState.Done;
                    return true;
                case CRACK:
                    run = Crack(_head, h => _head = h);
                    break;
                case BURST:
                    run = Burst(_head);
                    break;
                case WATCH:
                    run = Idle();
                    break;
                case DIVE:
                    run = DiveAndGo();
                    break;
                default:
                    return false;
            }
            if (_phase != null)
                StopCoroutine(_phase);
            PhaseState = global::AIKit.PhaseState.Running;
            _phase = StartCoroutine(Play(run));
            return true;
        }

        private IEnumerator Play(IEnumerator phase)
        {
            yield return phase;
            _phase = null;
            PhaseState = global::AIKit.PhaseState.Done;
        }

        private IEnumerator DiveAndGo()
        {
            yield return Dive();
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (_body != null)
                SearchlightTargets.Remove(_body);
            if (_glow != null)
                SearchlightTargets.Remove(_glow.transform);
        }

        // The crack runs at the player, winding a little, biting the ground as it goes; it stops some way short of it.
        private IEnumerator Crack(Vector3 head, System.Action<Vector3> moved)
        {
            float travelled = 0f;
            float nextBite = 0f;
            float time = 0f;
            float phase = WormCrackUseCase.RollPhase();
            Vector3 line = head; // the crack's straight course; the head winds about it
            while (time < CRACK_TIMEOUT)
            {
                _player.Refresh();
                Transform player = _player.Transform;
                if (player == null)
                    break;
                if (!WormCrackUseCase.TryAdvance(ref line, ref travelled, player.position, phase, Time.deltaTime,
                        out Vector3 along, out Vector3 side, out Vector3 wound))
                    break;
                if (WormGroundUseCase.TryGetGround(wound, s_hits, out Vector3 ground))
                    head = ground;
                moved(head);
                Glow(head);

                while (travelled >= nextBite)
                {
                    nextBite += WormCrackUseCase.CRACK_STEP;
                    // A jagged rift, not round pits (the user: like broken asphalt): each step jumps a little to a side,
                    // the slit is cut along the jump in narrow bites, and slabs heave up along its edges.
                    Vector3 jag = WormCrackUseCase.Jag(head, side);
                    if (!_hasLast)
                    {
                        _last = jag;
                        _hasLast = true;
                    }
                    WormCrackUseCase.BiteStep(_last, jag, along, ref _slabSide, s_hits);
                    _last = jag;
                }

                time += Time.deltaTime;
                yield return null;
            }
        }

        private Vector3 _last;
        private bool _hasLast;
        private float _slabSide = 1f;

        // The ground bursts and the body tears up out of it.
        // A light in the rift at its head, glowing up out of the ground and flickering, as if something burns down there.
        private void Glow(Vector3 head)
        {
            if (_glow == null)
            {
                _glow = new GameObject("RiftGlow").AddComponent<Light>();
                _glow.transform.SetParent(transform, false);
                _glow.type = LightType.Point;
                _glow.color = new Color(1f, 0.42f, 0.12f);
                _glow.range = 7f;
                _glow.shadows = LightShadows.None;
                // The searchlight follows the rift's head as it runs under the ground, as it does the worm's body (the user).
                SearchlightTargets.Add(_glow.transform);
            }
            _glow.transform.position = head + Vector3.up * 0.6f;
            _glow.intensity = WormCrackUseCase.GlowIntensity(Time.time);
        }

        private IEnumerator GlowOut(Vector3 at)
        {
            if (_glow == null)
                yield break;
            _glow.transform.position = at + Vector3.up * 1f;
            _glow.range = 12f;
            for (float t = 0f; t < 1f && _glow != null; t += Time.deltaTime)
            {
                _glow.intensity = WormCrackUseCase.GlowOutIntensity(t);
                yield return null;
            }
            if (_glow != null)
            {
                SearchlightTargets.Remove(_glow.transform);
                Destroy(_glow.gameObject);
            }
        }

        private IEnumerator Burst(Vector3 at)
        {
            // Build-up: the ground shudders and splits round where it will come out.
            Shake(0.5f, 0.35f);
            for (int i = 0; i < 4; i++)
            {
                WormCrackUseCase.SplitAround(at);
                yield return new WaitForSeconds(0.12f);
            }

            // The burst (the user: epic): a wide bite, a big spray of earth, the ground left heaved up round the hole.
            WormCrackUseCase.BurstOpen(at);
            StartCoroutine(GlowOut(at)); // the rift's light flares with the burst and dies away
            WormCrackUseCase.BurstSpray(at);
            Shake(0.7f, 1.3f);

            _body = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            Destroy(_body.GetComponent<Collider>());
            _body.SetParent(transform, false);
            _body.localScale = BODY;
            SearchlightTargets.Add(_body); // the searchlight picks it out from far off while it is up (the user)
            Renderer skin = _body.GetComponent<Renderer>();
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit != null)
                skin.material = new Material(lit) { color = SKIN };
            else
                skin.material.color = SKIN;

            // It tears out and up (the user): flung high out of the hole, turning over a little, then falls and lands
            // beside it with a thump.
            Face(at);
            WormLeap leap = WormMoveUseCase.PlanLeap(at, _body.forward, _body.rotation, BODY, s_hits);

            const float up = 0.55f;    // s out of the hole to the top
            const float down = 0.45f;  // s down onto the ground
            for (float t = 0f; t < up; t += Time.deltaTime)
            {
                float k = t / up;
                _body.position = WormMoveUseCase.RisePosition(leap, k);
                _body.rotation = Quaternion.Slerp(leap.Facing, leap.Tumble, k);
                yield return null;
            }
            for (float t = 0f; t < down; t += Time.deltaTime)
            {
                float k = t / down;
                _body.position = WormMoveUseCase.FallPosition(leap, k); // speeding up as it falls
                _body.rotation = Quaternion.Slerp(leap.Tumble, leap.Facing, k);
                yield return null;
            }
            _body.position = leap.Stand;
            _body.rotation = leap.Facing;

            // The landing: the ground knocked in under it, crumbs up, the camera shaken; it squashes and springs back.
            WormCrackUseCase.Land(leap.LandAt);
            Shake(0.4f, 0.9f);
            const float squash = 0.25f;
            for (float t = 0f; t < squash; t += Time.deltaTime)
            {
                float s = WormMoveUseCase.Squash(t, squash);
                _body.localScale = WormMoveUseCase.SquashScale(BODY, s);
                _body.position = WormMoveUseCase.SquashPosition(leap.Stand, BODY, s);
                yield return null;
            }
            _body.localScale = BODY;
            _body.position = leap.Stand;
        }

        // It stands, breathing, turned to the player.
        private IEnumerator Idle()
        {
            Vector3 stand = _body.position;
            for (float t = 0f; t < IDLE_TIME; t += Time.deltaTime)
            {
                float breath = WormMoveUseCase.Breath(t);
                _body.localScale = WormMoveUseCase.BreathScale(BODY, breath);
                _body.position = WormMoveUseCase.BreathPosition(stand, BODY, breath);
                Face(stand);
                yield return null;
            }
            _body.localScale = BODY;
            _body.position = stand;
        }

        // A leap off to the side, nose over, into the ground: it breaks again where it goes in, and is gone.
        private IEnumerator Dive()
        {
            Vector3 from = _body.position;
            Vector3 land = WormMoveUseCase.PlanDive(from, _body.forward, BODY, s_hits, out Quaternion nose);

            Quaternion start = _body.rotation;
            const float flight = 0.9f;
            for (float t = 0f; t < flight; t += Time.deltaTime)
            {
                float k = t / flight;
                _body.position = WormMoveUseCase.DiveArc(from, land, k);
                _body.rotation = WormMoveUseCase.DiveTurn(start, nose, k);
                yield return null;
            }

            // The dive (the user: more epic): a deep, wide hole, a big throw of crumbs, the full lip of slabs.
            WormCrackUseCase.DiveHole(land);
            Shake(0.6f, 1.2f);
            Vector3 under = WormMoveUseCase.DiveUnder(land, BODY);
            Vector3 entry = _body.position;
            const float sink = 0.4f;
            for (float t = 0f; t < sink; t += Time.deltaTime)
            {
                _body.position = Vector3.Lerp(entry, under, t / sink);
                yield return null;
            }
        }

        private void Face(Vector3 from)
        {
            _player.Refresh();
            Transform player = _player.Transform;
            if (player == null || _body == null)
                return;
            if (WormMoveUseCase.TryFace(from, player.position, out Quaternion look))
                _body.rotation = look;
        }

        private static void Shake(float duration, float strength)
        {
            if (GameContext.TryGetInstance(out GameContext game) && game.TryGetPlayerContext(out PlayerContext player))
                CameraShakeUseCase.ShakePlayerCamera(player, new CameraShakeArgs(duration, strength));
        }
    }
}
