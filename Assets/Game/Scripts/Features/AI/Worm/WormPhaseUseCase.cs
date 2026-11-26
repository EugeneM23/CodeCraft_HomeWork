using System.Collections;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The worm's phases, as its agent begins them (<see cref="WormPrototype.Graph"/>): Surface — a spot off the player;
    /// Crack — the rift runs at the player; Burst — it tears out; Watch — it stands turned to the player; Dive — a leap
    /// into the ground, and it is gone. Each phase is a run of steps over frames, stepped from the worm's tick
    /// (<see cref="Step"/>, so the pause stands it still); where it goes and what it breaks is <see cref="WormCrackUseCase"/>'s,
    /// <see cref="WormMoveUseCase"/>'s and <see cref="WormGroundUseCase"/>'s.
    /// </summary>
    public static class WormPhaseUseCase
    {
        private const float CRACK_TIMEOUT = 12f;
        private const float IDLE_TIME = 3f;
        private const float SPLIT_WAIT = 0.12f;   // s between the build-up's splits
        private static readonly Vector3 BODY = new(1.6f, 4f, 1.6f);
        private static readonly Color SKIN = new(0.35f, 0.12f, 0.22f);

        /// <summary>Starts a phase of the worm (its graph's Run Phase). False — no such phase.</summary>
        public static bool Begin(WormState w, string phase)
        {
            IEnumerator run;
            switch (phase)
            {
                case WormPrototype.SURFACE:
                    w.player.Refresh();
                    Transform player = w.player.Transform;
                    // A random side, inside the map, over ground.
                    if (player == null || !WormCrackUseCase.TryPickStart(player.position, WormPrototype.MapMin, WormPrototype.MapMax,
                            w.hits, out w.head))
                    {
                        w.phaseState = global::AIKit.PhaseState.Failed;
                        Object.Destroy(w.root.gameObject);   // nowhere to come up: it is gone
                        return true;
                    }
                    w.phaseState = global::AIKit.PhaseState.Done;
                    return true;
                case WormPrototype.CRACK:
                    run = Crack(w);
                    break;
                case WormPrototype.BURST:
                    run = Burst(w, w.head);
                    break;
                case WormPrototype.WATCH:
                    run = Idle(w);
                    break;
                case WormPrototype.DIVE:
                    run = DiveAndGo(w);
                    break;
                default:
                    return false;
            }
            w.phaseState = global::AIKit.PhaseState.Running;
            w.dt = Time.deltaTime;
            w.phase = run;
            w.phaseFrame = Time.frameCount;
            if (!run.MoveNext())
                Finish(w);
            return true;
        }

        /// <summary>One tick of the worm: the phase running and the rift's light dying away each take a step.</summary>
        public static void Step(WormState w, float dt)
        {
            w.dt = dt;
            int frame = Time.frameCount;
            if (w.phase != null && w.phaseFrame != frame && !w.phase.MoveNext())
                Finish(w);
            if (w.glowOut != null && w.glowOutFrame != frame && !w.glowOut.MoveNext())
                w.glowOut = null;
        }

        private static void Finish(WormState w)
        {
            w.phase = null;
            w.phaseState = global::AIKit.PhaseState.Done;
        }

        // The crack runs at the player, winding a little, biting the ground as it goes; it stops some way short of it.
        private static IEnumerator Crack(WormState w)
        {
            Vector3 head = w.head;
            float travelled = 0f;
            float nextBite = 0f;
            float time = 0f;
            float phase = WormCrackUseCase.RollPhase();
            Vector3 line = head; // the crack's straight course; the head winds about it
            while (time < CRACK_TIMEOUT)
            {
                w.player.Refresh();
                Transform player = w.player.Transform;
                if (player == null)
                    break;
                if (!WormCrackUseCase.TryAdvance(ref line, ref travelled, player.position, phase, w.dt,
                        out Vector3 along, out Vector3 side, out Vector3 wound))
                    break;
                if (WormGroundUseCase.TryGetGround(wound, w.hits, out Vector3 ground))
                    head = ground;
                w.head = head;
                Glow(w, head);

                while (travelled >= nextBite)
                {
                    nextBite += WormCrackUseCase.CRACK_STEP;
                    // A jagged rift, not round pits (the user: like broken asphalt): each step jumps a little to a side,
                    // the slit is cut along the jump in narrow bites, and slabs heave up along its edges.
                    Vector3 jag = WormCrackUseCase.Jag(head, side);
                    if (!w.hasLast)
                    {
                        w.last = jag;
                        w.hasLast = true;
                    }
                    WormCrackUseCase.BiteStep(w.last, jag, along, ref w.slabSide, w.hits);
                    w.last = jag;
                }

                time += w.dt;
                yield return null;
            }
        }

        // A light in the rift at its head, glowing up out of the ground and flickering, as if something burns down there.
        private static void Glow(WormState w, Vector3 head)
        {
            if (w.glow == null)
            {
                w.glow = new GameObject("RiftGlow").AddComponent<Light>();
                w.glow.transform.SetParent(w.root, false);
                w.glow.type = LightType.Point;
                w.glow.color = new Color(1f, 0.42f, 0.12f);
                w.glow.range = 7f;
                w.glow.shadows = LightShadows.None;
                // The searchlight follows the rift's head as it runs under the ground, as it does the worm's body (the user).
                SearchlightTargets.Add(w.glow.transform);
            }
            w.glow.transform.position = head + Vector3.up * 0.6f;
            w.glow.intensity = WormCrackUseCase.GlowIntensity(Time.time);
        }

        private static IEnumerator GlowOut(WormState w, Vector3 at)
        {
            if (w.glow == null)
                yield break;
            w.glow.transform.position = at + Vector3.up * 1f;
            w.glow.range = 12f;
            for (float t = 0f; t < 1f && w.glow != null; t += w.dt)
            {
                w.glow.intensity = WormCrackUseCase.GlowOutIntensity(t);
                yield return null;
            }
            if (w.glow != null)
            {
                SearchlightTargets.Remove(w.glow.transform);
                Object.Destroy(w.glow.gameObject);
            }
        }

        // The ground bursts and the body tears up out of it.
        private static IEnumerator Burst(WormState w, Vector3 at)
        {
            // Build-up: the ground shudders and splits round where it will come out.
            Shake(0.5f, 0.35f);
            for (int i = 0; i < 4; i++)
            {
                WormCrackUseCase.SplitAround(at);
                for (float waited = 0f; waited < SPLIT_WAIT; waited += w.dt)
                    yield return null;
            }

            // The burst (the user: epic): a wide bite, a big spray of earth, the ground left heaved up round the hole.
            WormCrackUseCase.BurstOpen(at);
            StartGlowOut(w, at); // the rift's light flares with the burst and dies away
            WormCrackUseCase.BurstSpray(at);
            Shake(0.7f, 1.3f);

            w.body = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            Object.Destroy(w.body.GetComponent<Collider>());
            w.body.SetParent(w.root, false);
            w.body.localScale = BODY;
            SearchlightTargets.Add(w.body); // the searchlight picks it out from far off while it is up (the user)
            Renderer skin = w.body.GetComponent<Renderer>();
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit != null)
                skin.material = new Material(lit) { color = SKIN };
            else
                skin.material.color = SKIN;

            // It tears out and up (the user): flung high out of the hole, turning over a little, then falls and lands
            // beside it with a thump.
            Face(w, at);
            WormLeap leap = WormMoveUseCase.PlanLeap(at, w.body.forward, w.body.rotation, BODY, w.hits);

            const float up = 0.55f;    // s out of the hole to the top
            const float down = 0.45f;  // s down onto the ground
            for (float t = 0f; t < up; t += w.dt)
            {
                float k = t / up;
                w.body.position = WormMoveUseCase.RisePosition(leap, k);
                w.body.rotation = Quaternion.Slerp(leap.Facing, leap.Tumble, k);
                yield return null;
            }
            for (float t = 0f; t < down; t += w.dt)
            {
                float k = t / down;
                w.body.position = WormMoveUseCase.FallPosition(leap, k); // speeding up as it falls
                w.body.rotation = Quaternion.Slerp(leap.Tumble, leap.Facing, k);
                yield return null;
            }
            w.body.position = leap.Stand;
            w.body.rotation = leap.Facing;

            // The landing: the ground knocked in under it, crumbs up, the camera shaken; it squashes and springs back.
            WormCrackUseCase.Land(leap.LandAt);
            Shake(0.4f, 0.9f);
            const float squash = 0.25f;
            for (float t = 0f; t < squash; t += w.dt)
            {
                float s = WormMoveUseCase.Squash(t, squash);
                w.body.localScale = WormMoveUseCase.SquashScale(BODY, s);
                w.body.position = WormMoveUseCase.SquashPosition(leap.Stand, BODY, s);
                yield return null;
            }
            w.body.localScale = BODY;
            w.body.position = leap.Stand;
        }

        // The rift's light flares and dies away beside the phase (its first step at once, as a coroutine's).
        private static void StartGlowOut(WormState w, Vector3 at)
        {
            w.glowOut = GlowOut(w, at);
            w.glowOutFrame = Time.frameCount;
            if (!w.glowOut.MoveNext())
                w.glowOut = null;
        }

        // It stands, breathing, turned to the player.
        private static IEnumerator Idle(WormState w)
        {
            Vector3 stand = w.body.position;
            for (float t = 0f; t < IDLE_TIME; t += w.dt)
            {
                float breath = WormMoveUseCase.Breath(t);
                w.body.localScale = WormMoveUseCase.BreathScale(BODY, breath);
                w.body.position = WormMoveUseCase.BreathPosition(stand, BODY, breath);
                Face(w, stand);
                yield return null;
            }
            w.body.localScale = BODY;
            w.body.position = stand;
        }

        // A leap off to the side, nose over, into the ground: it breaks again where it goes in, and is gone.
        private static IEnumerator DiveAndGo(WormState w)
        {
            Vector3 from = w.body.position;
            Vector3 land = WormMoveUseCase.PlanDive(from, w.body.forward, BODY, w.hits, out Quaternion nose);

            Quaternion start = w.body.rotation;
            const float flight = 0.9f;
            for (float t = 0f; t < flight; t += w.dt)
            {
                float k = t / flight;
                w.body.position = WormMoveUseCase.DiveArc(from, land, k);
                w.body.rotation = WormMoveUseCase.DiveTurn(start, nose, k);
                yield return null;
            }

            // The dive (the user: more epic): a deep, wide hole, a big throw of crumbs, the full lip of slabs.
            WormCrackUseCase.DiveHole(land);
            Shake(0.6f, 1.2f);
            Vector3 under = WormMoveUseCase.DiveUnder(land, BODY);
            Vector3 entry = w.body.position;
            const float sink = 0.4f;
            for (float t = 0f; t < sink; t += w.dt)
            {
                w.body.position = Vector3.Lerp(entry, under, t / sink);
                yield return null;
            }
            Object.Destroy(w.root.gameObject);
        }

        private static void Face(WormState w, Vector3 from)
        {
            w.player.Refresh();
            Transform player = w.player.Transform;
            if (player == null || w.body == null)
                return;
            if (WormMoveUseCase.TryFace(from, player.position, out Quaternion look))
                w.body.rotation = look;
        }

        private static void Shake(float duration, float strength)
        {
            if (GameContext.TryGetInstance(out GameContext game) && game.TryGetPlayerContext(out PlayerContext player))
                CameraShakeUseCase.ShakePlayerCamera(player, new CameraShakeArgs(duration, strength));
        }

        /// <summary>The worm taken apart: its body and the rift's light off the searchlight's targets.</summary>
        public static void Release(WormState w)
        {
            if (w.body != null)
                SearchlightTargets.Remove(w.body);
            if (w.glow != null)
                SearchlightTargets.Remove(w.glow.transform);
        }
    }
}
