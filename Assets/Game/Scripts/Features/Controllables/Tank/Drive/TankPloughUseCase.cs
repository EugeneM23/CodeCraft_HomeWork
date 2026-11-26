using Atomic.Elements;
using Atomic.Entities;
using Game.Voxels;
using Unity.Profiling;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// How the tank's nose ploughs ground it hits at speed (TankPloughBehaviour): the sweep for ground ahead, whether a
    /// hit is one the nose bounces off, the bounce itself and the climb cap after it, the chunk ripped out and thrown,
    /// and the warm-up dig. The plain sums are TankPloughMath's.
    /// </summary>
    public static class TankPloughUseCase
    {
        public const int GROUND_MASK = 1 << PhysicsLayers.Ground;
        public const float SHRINK = 0.02f;
        public const float SKIN = 0.05f;
        public const float MISSED_LOSS = 0.4f;
        public const float MISSED_REACH = 0.4f;
        public const float BITE_ACROSS = 0.6f;
        // Voxels below a hit the chunk's colour is looked for.
        public const int COLOR_DEPTH = 24;
        // The chunk's colour when the ground has none to give where it was hit: plain earth.
        public static readonly Color32 EarthColor = new(110, 80, 52, 255);
        // How far (m) off the slope the chunk starts: clear of the notch's floor.
        public const float THROW_OFF = 0.3f;
        // How far (m) above the top of the ground's bounds the warm-up dig is made: nothing there to take.
        public const float WARM_UP_ABOVE = 10f;

        private static readonly ProfilerMarker BiteMarker = new("TankPlough.Bite");
        private static readonly ProfilerMarker WarmUpMarker = new("TankPlough.WarmUp");

        /// <summary>The tank's plough preset in use (TankAPI.PloughPresets, PloughPresetIndex), or null without presets.</summary>
        public static TankPloughConfig Preset(IEntity tank) =>
            tank.TryGetPloughPresets(out TankPloughConfig[] presets) && tank.TryGetPloughPresetIndex(out IReactiveVariable<int> index)
                ? CycleUseCase.At(presets, index.Value)
                : null;

        /// <summary>The tank's next plough preset, round and round; its plough (if it has one) ploughs with it. For the sandbox.</summary>
        public static void NextPreset(IEntity tank)
        {
            if (!tank.TryGetPloughPresets(out TankPloughConfig[] presets) || presets.Length == 0 ||
                !tank.TryGetPloughPresetIndex(out IReactiveVariable<int> index))
                return;
            index.Value = CycleUseCase.Next(index.Value, presets.Length);
            if (tank.TryGetBehaviour(out TankPloughBehaviour plough))
                plough.Config = Preset(tank);
        }

        /// <summary>
        /// A plough's own clock and counters, kept by its behaviour: the game time it has run, when it may next bite and
        /// next bounce, the climb cap after a bounce, what the last chunk dug, and the tallies the tests read.
        /// </summary>
        public struct PloughState
        {
            public float Time;
            public float NextBite;
            public float NextResponse;
            // After a bounce: the most the hull may climb at (m/s), until when, and whether it has been off the
            // ground since (once it lands again the jump is over, and the cap with it).
            public float Climb;
            public float ClimbUntil;
            public bool ClimbAirborne;
            // Voxels the last chunk dug out: a hit that dug nothing bounces nothing.
            public int LastDug;
            public int Impacts;
            public int ThrownCubes;
            public int Throws;
        }

        /// <summary>
        /// The nose meets ground: if it is a nose hit (<see cref="TryGetBounce"/>) on terrain, a chunk is ripped out at
        /// most every BiteInterval (<see cref="RipChunk"/>), and — if the last chunk took anything and the impact cooldown
        /// is up (<see cref="TryRespond"/>) — the hull bounces (<see cref="Bounce"/>, <see cref="HoldClimb"/>). A bounce
        /// hard enough (<see cref="Impact"/>) shakes the driver's camera (<see cref="ShouldShake"/>) and is announced
        /// (TankPloughEventsUseCase.Ploughed).
        /// </summary>
        /// <param name="driven">Somebody drives the tank: their camera shakes.</param>
        /// <returns>The impact, 0..1; 0 when nothing bounced or the bounce was too soft to feel.</returns>
        public static float Hit(IGameContext context, ref PloughState state, IEarthThrow earth, Rigidbody body, BoxCollider hull, RaycastHit hit,
            Vector3 velocity, TankPloughConfig config, bool driven)
        {
            Transform frame = hull.transform;
            Vector3 local = frame.InverseTransformPoint(hit.point) - hull.center;
            if (!TryGetBounce(local, hit.normal, frame.forward, velocity, config, out Vector3 ramp, out float strength))
                return 0f;
            VoxelBody ground = FindGround(hit.point);
            if (ground == null)
                return 0f;

            if (TimerUseCase.TryFire(ref state.NextBite, state.Time, config.BiteInterval))
            {
                state.LastDug = RipChunk(earth, ground, hull, hit.point, hit.normal, velocity, ramp, strength, config,
                    out int cubes, out bool thrown);
                state.ThrownCubes += cubes;
                if (thrown)
                    state.Throws++;
            }

            if (!TryRespond(ref state, config.ImpactCooldown))
                return 0f;
            float climb = Bounce(body, hull, velocity, ramp, strength, config);
            HoldClimb(state.Time, climb, config.ClimbTime, ref state.Climb, ref state.ClimbUntil, ref state.ClimbAirborne);

            // A hit at IMPACT_MIN_CLOSING or below bounces the hull but makes no impact: no sound, no shake.
            float impact = Impact(velocity, config);
            if (impact <= 0f)
                return 0f;
            if (ShouldShake(driven, config))
                CameraShakeUseCase.ShakePlayerCamera(new CameraShakeArgs(config.ShakeDuration, config.ShakeStrength * impact)); // perf-ok: once per impact (at most one per ImpactCooldown), not per step
            TankPloughEventsUseCase.RaisePloughed(context, hit.point, impact);
            return impact;
        }

        /// <summary>
        /// Whether the hull answers a hit with a bounce: the last chunk took something (nothing ripped out of bedrock or a
        /// sliver of ground: nothing to push off, no bounce, no sound) and <paramref name="cooldown"/> has passed since
        /// the last bounce. A bounce is counted.
        /// </summary>
        public static bool TryRespond(ref PloughState state, float cooldown)
        {
            if (state.LastDug <= 0 || !TimerUseCase.TryFire(ref state.NextResponse, state.Time, cooldown))
                return false;
            state.Impacts++;
            return true;
        }

        /// <summary>An impact shakes the camera of a driver, when the preset shakes at all.</summary>
        public static bool ShouldShake(bool driven, TankPloughConfig config) => driven && config.ShakeStrength > 0f;

        /// <summary>
        /// While a climb cap is on: the hull climbs no faster than the bounce sent it, until it has been off the ground and
        /// landed again (<see cref="HasLanded"/>; then the cap is over) or ClimbTime is up.
        /// </summary>
        /// <param name="suspension">The tank's suspension; none: the cap runs out only with time.</param>
        public static void CapClimb(ref PloughState state, Rigidbody body, TankSuspension suspension)
        {
            if (HasLanded(suspension != null, suspension != null ? suspension.GroundedCount : 0, ref state.ClimbAirborne))
            {
                state.ClimbUntil = 0f;
                return;
            }

            if (TryCapClimb(body.linearVelocity, state.Climb, out Vector3 capped))
                body.linearVelocity = capped;
        }

        /// <summary>The nearest ground the hull's box meets along <paramref name="velocity"/> within <paramref name="reach"/> m.</summary>
        /// <param name="hits">The cast's buffer.</param>
        public static bool Sweep(BoxCollider hull, Vector3 velocity, float reach, RaycastHit[] hits, out RaycastHit nearest)
        {
            nearest = default;
            float speed = velocity.magnitude;
            if (speed < 1e-3f)
                return false;

            Transform frame = hull.transform;
            Vector3 centre = frame.TransformPoint(hull.center);
            Vector3 half = Vector3.Scale(hull.size, frame.lossyScale) * 0.5f - Vector3.one * SHRINK;
            int count = Physics.BoxCastNonAlloc(centre, half, velocity / speed, hits, frame.rotation, reach, GROUND_MASK,
                QueryTriggerInteraction.Ignore);

            // Ground the box already overlaps at the start of the cast is no hit; the missed-hit check covers it.
            return PhysicsQueryUseCase.NearestHit(hits, count, false, out nearest);
        }

        /// <summary>
        /// Missed: the solver stopped the hull against ground the sweep did not see — at speed last step, and this step
        /// lost more than <see cref="MISSED_LOSS"/> of it.
        /// </summary>
        public static bool IsMissedHit(bool hasLast, Vector3 lastVelocity, float speed, float minSpeed) =>
            hasLast && lastVelocity.magnitude >= minSpeed && speed < lastVelocity.magnitude * (1f - MISSED_LOSS);

        /// <summary>
        /// Whether ground met at <paramref name="localFromHullCentre"/> with <paramref name="normal"/> is a nose hit
        /// the hull bounces off: hit hard enough by the nose, a face standing across the way the hull goes, and not
        /// glancing off the ramp of MaxRamp it would cut. Then <paramref name="ramp"/> is that ramp — the hull pushes
        /// off along it, not along whichever facet of the voxel staircase the box met first — and
        /// <paramref name="strength"/> how hard, 0..1.
        /// </summary>
        public static bool TryGetBounce(Vector3 localFromHullCentre, Vector3 normal, Vector3 hullForward, Vector3 velocity,
            TankPloughConfig config, out Vector3 ramp, out float strength)
        {
            ramp = default;
            strength = 0f;
            float closing = -Vector3.Dot(velocity, normal);
            if (!TankPloughMath.IsNoseHit(localFromHullCentre, normal, hullForward, closing, config.MinClosing))
                return false;

            // Brushing a rut's wall or a crater's side is no nose hit: the face must stand across the way the hull goes.
            if (!TankPloughMath.FacesTravel(normal, velocity))
                return false;

            ramp = TankPloughMath.RampAhead(velocity, config.MaxRamp);
            strength = TankPloughMath.Strength(-Vector3.Dot(velocity, ramp), config.MinClosing, config.FullClosing);
            // Into the face hard enough, but glancing off the ramp it would cut (already pushing off up it):
            // no hit at all, not even a chunk.
            return strength > 0f;
        }

        /// <summary>
        /// How hard the hit felt (sound, shake): against a slope of IMPACT_RAMP, on the scale all presets share.
        /// The bounce's strength is against the ramp the preset cuts, so it is no measure of the hit. Zero or less:
        /// no sound, no shake.
        /// </summary>
        public static float Impact(Vector3 velocity, TankPloughConfig config) =>
            TankPloughMath.ImpactStrength(TankPloughMath.ImpactClosing(velocity), config.ImpactScale);

        /// <summary>
        /// The hull pushes off the spot it hit, at once: part of the speed kept, turned up the ramp, the bow lifted
        /// and the nose spinning up.
        /// </summary>
        /// <returns>The most the hull may climb at (m/s) after it: never below the hop itself.</returns>
        public static float Bounce(Rigidbody body, BoxCollider hull, Vector3 velocity, Vector3 ramp, float strength,
            TankPloughConfig config)
        {
            Transform frame = hull.transform;
            body.linearVelocity = TankPloughMath.Deflect(velocity, ramp, strength, config.SpeedLoss, config.Deflect);
            // The nose comes up: at least this pitch rate, whatever the hull was spinning before.
            body.angularVelocity = TankPloughMath.NoseUpSpin(body.angularVelocity, frame.right, config.PitchKick * strength);
            // The hop lifts the bow, not the middle: Hop · strength m/s up, and the nose comes up with it.
            Vector3 bow = frame.TransformPoint(hull.center + new Vector3(0f, -hull.size.y * 0.5f, hull.size.z * 0.5f));
            body.AddForceAtPosition(Vector3.up * (config.Hop * strength * body.mass), bow, ForceMode.Impulse);
            // The jump is the bounce's: riding up the rest of a steeper slope, the hull would be thrown
            // off its rim as off a ski jump, as high as the slope happens to be steep there.
            // Never below the hop itself: a steep, slow landing nose down would turn the cap into a push down.
            return Mathf.Max(body.linearVelocity.y + config.Hop * strength, config.Hop * strength);
        }

        /// <summary>
        /// A bounce's climb cap: a new one for ClimbTime, or — while one is on — only raised, not made to last longer.
        /// </summary>
        public static void HoldClimb(float time, float climb, float climbTime, ref float cap, ref float until, ref bool airborne)
        {
            if (time < until)
                cap = Mathf.Max(cap, climb);
            else
            {
                cap = climb;
                until = time + climbTime;
                airborne = false;
            }
        }

        /// <summary>
        /// Whether the jump is over: the hull has been off the ground and landed again. A tank without suspension
        /// never lands this way (the cap runs out with ClimbTime).
        /// </summary>
        public static bool HasLanded(bool hasSuspension, int groundedWheels, ref bool airborne)
        {
            if (!hasSuspension)
                return false;
            if (groundedWheels == 0)
            {
                airborne = true;
                return false;
            }

            return airborne;
        }

        /// <summary>
        /// The hull climbs no faster than <paramref name="cap"/>. Only the climb is cut: the ground still stops it,
        /// so where the slope is steeper it gives up speed along it rather than going up faster.
        /// </summary>
        public static bool TryCapClimb(Vector3 velocity, float cap, out Vector3 capped)
        {
            capped = velocity;
            if (!(velocity.y > cap))
                return false;
            capped = new Vector3(velocity.x, cap, velocity.z);
            return true;
        }

        /// <summary>
        /// The nose rips a chunk out where it hit: three digs across it, ahead and down into the slope
        /// (the notch is there before the hull is), and the earth they took flies up and ahead.
        /// </summary>
        /// <param name="ramp">The ramp the bounce cuts (<see cref="TryGetBounce"/>).</param>
        /// <param name="thrownCubes">Debris cubes the throw made; 0 with no throw.</param>
        /// <param name="thrown">Whether any earth was thrown.</param>
        /// <returns>Voxels dug out.</returns>
        public static int RipChunk(IEarthThrow earth, VoxelBody ground, BoxCollider hull, Vector3 point, Vector3 hitNormal,
            Vector3 velocity, Vector3 ramp, float strength, TankPloughConfig config, out int thrownCubes, out bool thrown)
        {
            thrownCubes = 0;
            thrown = false;
            using (BiteMarker.Auto())
            {
                // Across the whole nose, wherever along it the ground was met: the middle dig on the hull's centre line.
                Transform frame = hull.transform;
                point -= frame.right * Vector3.Dot(point - frame.TransformPoint(hull.center), frame.right);
                float radius = Mathf.Lerp(config.BiteRadiusMin, config.BiteRadiusMax, strength);
                Vector3 heading = velocity.normalized;
                Vector3 centre = point + heading * (radius * 0.4f) - ramp * (radius * config.BiteDepth);
                Vector3 across = frame.right * (Vector3.Scale(hull.size, frame.lossyScale).x * 0.5f * BITE_ACROSS);

                // The colours before the digs take them: turf on top, the earth under it at the notch's floor.
                float voxel = ground.VoxelSize * Mathf.Abs(ground.transform.lossyScale.x);
                Color32 top = ColorAt(ground, point, hitNormal, voxel, EarthColor);
                Color32 body = ColorAt(ground, centre, Vector3.zero, voxel, top);

                int dug = earth.Dig(ground, centre, radius) +
                          earth.Dig(ground, centre + across, radius * 0.85f) +
                          earth.Dig(ground, centre - across, radius * 0.85f);

                float volume = TankPloughMath.ChunkVolume(dug, voxel, config.ThrowVolume);
                if (volume <= 0f)
                    return dug;
                var chunk = new EarthThrow
                {
                    Point = point + ramp * THROW_OFF,
                    Velocity = TankPloughMath.ChunkThrow(velocity, config.ThrowLift, config.ThrowScale),
                    Volume = volume,
                    Spread = Mathf.Lerp(config.SpreadMin, config.SpreadMax, strength),
                    Top = top,
                    Body = body
                };
                thrownCubes = earth.Throw(chunk);
                thrown = true;
                return dug;
            }
        }

        /// <summary>
        /// The colour of the ground at <paramref name="point"/>: half a voxel into the face it lies on
        /// (<paramref name="normal"/>), else the first solid voxel below it within COLOR_DEPTH voxels (a riser's
        /// face has air under it down to the tread below), else <paramref name="fallback"/>.
        /// </summary>
        public static Color32 ColorAt(VoxelBody ground, Vector3 point, Vector3 normal, float voxel, Color32 fallback)
        {
            if (normal != Vector3.zero && ground.TryGetColor(point - normal * (voxel * 0.5f), out Color32 color))
                return color;
            // TryGetColor looks 4 voxels down from where it is asked.
            for (int i = 0; i * 4 < COLOR_DEPTH; i++)
                if (ground.TryGetColor(point + Vector3.up * (voxel * (1 - 4 * i)), out color))
                    return color;
            return fallback;
        }

        /// <summary>
        /// At the first physics step a terrain body is ready (level load): one dig through
        /// IEarthThrow well above the ground, where there is nothing to take. It removes nothing and rebuilds
        /// nothing, but the carve job runs for the first time here and not in the first chunk mid-drive: its
        /// first schedule (job reflection data and, in the editor, Burst's options and compile) and the dig
        /// code's JIT. Then a throw of no earth: ThrowEarth returns at once and throws nothing, but its own
        /// code is JIT-compiled here (not what it calls, which only a real throw reaches).
        /// </summary>
        /// <returns>False while no terrain body is ready: nothing was done.</returns>
        public static bool WarmUp(IEarthThrow earth, float radius)
        {
            var bodies = VoxelWorld.Bodies;
            for (int i = 0; i < bodies.Count; i++)
            {
                VoxelBody body = bodies[i];
                if (body == null || !body.IsTerrain || !body.IsCreated || body.SolidCount == 0)
                    continue;

                Bounds bounds = body.WorldBounds;
                var above = new Vector3(bounds.center.x, bounds.max.y + WARM_UP_ABOVE, bounds.center.z);
                using (WarmUpMarker.Auto())
                {
                    earth.Dig(body, above, radius);
                    earth.Throw(new EarthThrow { Point = above });
                }

                return true;
            }

            return false;
        }

        /// <summary>The terrain body whose bounds hold <paramref name="point"/>, or null.</summary>
        public static VoxelBody FindGround(Vector3 point)
        {
            var bodies = VoxelWorld.Bodies;
            for (int i = 0; i < bodies.Count; i++)
            {
                VoxelBody body = bodies[i];
                if (body != null && body.IsTerrain && body.IsCreated && body.WorldBounds.SqrDistance(point) < 0.01f)
                    return body;
            }

            return null;
        }
    }
}
