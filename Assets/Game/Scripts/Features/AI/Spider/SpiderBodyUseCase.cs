using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The body of a spider (<see cref="SpiderBoss"/>): it turns towards where it wants to go, its up follows the surface and its
    /// planted feet, it keeps its height over them, off walls, out of houses, and sways a little as it walks.
    /// </summary>
    public static class SpiderBodyUseCase
    {
        public const float GRAVITY = 18f;
        public const float CROUCH = 0.6f;          // share of its height crouching
        public const float HEIGHT_SPEED = 4f;      // m/s the body moves up or down to its height at most
        public const float STAND_OFF = 1.1f;       // its body's height, times this: as near as its body comes to a wall in front
        public const float STAND_OFF_RATE = 3f;    // 1/s it is eased back off a wall in front
        public const float STEP_UP_RATE = 2.5f;    // m/s the body rises or sinks over a low thing at most

        // The body's capsule round its cephalothorax and its abdomen (SpiderLookUseCase's shapes).
        public const float BODY_RADIUS = 0.6f;
        public const float SWEEP_SKIN = 0.05f;

        // ---- The body's sway (the user: it should rock up and down a little as it walks) ----
        public const float BOB = 0.11f;            // m it rises mid-step, the stepping legs' push
        public const float BOB_ROLL = 3.5f;        // deg it leans away from the side whose legs are up
        public const float BOB_PITCH = 2.5f;       // deg it noses down while the front legs are up
        public const float BOB_EASE = 10f;         // 1/s

        public const float TILT_RUN = 2.2f;   // m it runs on past where it stands off a wall ahead while its body turns up onto it
        public const float FORESEE_RUN = FootholdUseCase.STRIDE * 1.5f;   // m it is foreseen to go at most

        /// <summary>
        /// Where the body will be <paramref name="ahead"/> s on (a foot's landing): turned on about its up as it turns now,
        /// gone on along its plane - and, with a wall ahead in that run (s.wallDistance), stopped short of it by its stand-off
        /// and turned up onto it over <see cref="TILT_RUN"/>, climbing it. At a run the body is up on the wall by the time a
        /// foot lands: a foot chosen for the level body's pose put the leg straight through the house's corner.
        /// </summary>
        public static void Foresee(SpiderBodyState s, float ahead, out Vector3 position, out Quaternion rotation)
        {
            Transform root = s.root;
            float yaw = Vector3.Dot(s.spin, s.up);
            float turn = Mathf.Clamp(yaw * ahead * Mathf.Rad2Deg, -45f, 45f);
            rotation = Quaternion.AngleAxis(turn, s.up) * root.rotation;
            Vector3 run = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(s.velocity, s.up) * ahead, FORESEE_RUN);
            position = root.position + run;
            if (s.wallDistance == float.MaxValue || Vector3.Dot(s.wallNormal, root.forward) > -0.5f)
                return;
            float along = Vector3.Dot(run, root.forward);
            float reach = Mathf.Max(0f, s.wallDistance - SpiderTuning.BodyHeight * STAND_OFF);
            float past = along - reach;
            if (past <= 0f)
                return;
            float k = Mathf.Clamp01(past / TILT_RUN);
            Vector3 upTo = Vector3.Slerp(s.up, s.wallNormal, k).normalized;
            rotation = Quaternion.FromToRotation(s.up, upTo) * rotation;
            Vector3 climb = Vector3.ProjectOnPlane(s.up, s.wallNormal);
            climb = climb.sqrMagnitude > 1e-4f ? climb.normalized : s.up;
            position = root.position + Vector3.ProjectOnPlane(run, root.forward) + root.forward * reach
                       + Vector3.Lerp(root.forward, climb, k).normalized * past;
        }

        public const float EDGE_TILT = 30f;    // deg/s its up turns at: it is rolling over an edge (ground → wall, wall → roof)
        public const float EDGE_RATE = 6f;     // share of its pace a second the edge's braking comes on and goes off at

        /// <summary>
        /// The share of its pace left this frame for rolling over an edge (the user allowed it): <see cref="SpiderTuning.EdgePace"/>
        /// while it <paramref name="rolls"/> over an edge (<see cref="RollsOverEdge"/>), back to all of it once over - eased by <see cref="EDGE_RATE"/>, so the braking lasts a
        /// moment: the feet get round the edge instead of the legs going through the house.
        /// </summary>
        public static float EdgePace(bool rolls, float edge, float dt) =>
            Mathf.MoveTowards(edge, rolls ? SpiderTuning.EdgePace : 1f, EDGE_RATE * dt);

        /// <summary>It is rolling over an edge (ground → wall, wall → roof): its up turns faster than <see cref="EDGE_TILT"/>.</summary>
        public static bool RollsOverEdge(float tilting) => tilting > EDGE_TILT;

        // The legs round the body in order (L1 L2 L3 L4 R4 R3 R2 R1).
        private static readonly int[] RING = { 0, 2, 4, 6, 7, 5, 3, 1 };

        /// <summary>
        /// One frame of the body (SpiderBodyBehaviour): its intent read (<see cref="SpiderSteerUseCase.ReadIntent"/>),
        /// the way it wants on its plane, what it feels round it and on its planted feet, the move and turn, swept out of
        /// walls, put on its root.
        /// </summary>
        public static void Walk(SpiderBodyState s, SpiderLeg[] legs, Atomic.Elements.IValue<Vector3> goal,
            Atomic.Elements.IValue<bool> halted, Vector2 mapMin, Vector2 mapMax, float dt)
        {
            if (dt <= 0f)
                return;
            Transform root = s.root;
            Vector3 start = root.position;
            SpiderSteerUseCase.ReadIntent(s, goal, halted);
            Vector3 p = root.position;

            Vector3 want = SpiderSteerUseCase.Desired(s, s.goal, p, mapMin, mapMax, out bool stop);
            Steer(s, want, dt);
            Vector3 upBefore = s.up;

            Vector3 normals = SpiderSurfaceUseCase.Sense(s, p, dt, out bool hasSurface, out Vector3 surface, out float ahead);
            LeanOnFeet(s, legs, RING, ahead, dt, ref normals, out int planted, out Vector3 onFeet);
            s.edge = EdgePace(RollsOverEdge(s.tilting), s.edge, dt);
            Move(s, ref p, normals, hasSurface, surface, ahead, planted, onFeet, stop, dt);

            Quaternion rotation = Rotate(s, upBefore, root.rotation, dt);
            p = Swept(s.sweep, start, p, rotation);
            root.SetPositionAndRotation(p, rotation);
            s.velocity = (p - start) / dt;
        }

        /// <summary>Its height over the surface: lower crouching (the crouch eased on by <paramref name="dt"/> each ask).</summary>
        public static float Height(SpiderBodyState s, float dt)
        {
            s.crouch = Mathf.MoveTowards(s.crouch, s.piloted && s.pilotCrouch ? 1f : 0f, dt * 2f);
            return SpiderTuning.BodyHeight * Mathf.Lerp(1f, CROUCH, s.crouch);
        }

        /// <summary>Its speed over the surface it stands on.</summary>
        public static float Speed(SpiderBodyState s) => Vector3.ProjectOnPlane(s.velocity, s.up).magnitude;

        /// <summary>How far ahead it looks for a wall: further the faster it goes (it turns up onto it in time).</summary>
        public static float Probe(SpiderBodyState s) => SpiderSurfaceUseCase.PROBE_AHEAD + Mathf.Min(Speed(s) * 0.45f, 3.5f);

        /// <summary>
        /// Turns the forward towards <paramref name="want"/> on the plane it stands on and sets its pace; the angle it
        /// is still off by.
        /// </summary>
        public static float Steer(SpiderBodyState s, Vector3 want, float dt)
        {
            // It speeds its turning up and down gently (a sudden swing the other way left the feet planted for the old
            // one far out of place); a goal right behind keeps the way it already turns.
            float signed = want.sqrMagnitude > 1e-4f ? Vector3.SignedAngle(s.forward, want, s.up) : 0f;
            if (Mathf.Abs(signed) > 150f && Mathf.Abs(s.turnRate) > 1f)
                signed = Mathf.Abs(signed) * Mathf.Sign(s.turnRate);
            float off = Mathf.Abs(signed);
            s.turnRate = Mathf.MoveTowards(s.turnRate, Mathf.Clamp(signed * 3f, -SpiderTuning.TurnSpeed, SpiderTuning.TurnSpeed), SpiderTuning.TurnAccel * dt);
            s.forward = Quaternion.AngleAxis(s.turnRate * dt, s.up) * s.forward;
            s.forward = Vector3.ProjectOnPlane(s.forward, s.up).normalized;
            // Turning hard it slows down (its long legs can only sweep so fast), easing into and out of it.
            // And going over onto a wall or a roof (its body tilting) too: the feet keep up with the tilt.
            float pace = Mathf.Lerp(1f, SpiderTuning.TurnPace, Mathf.Clamp01(off / 60f)) * Mathf.Lerp(1f, SpiderTuning.TiltPace, Mathf.Clamp01(s.tilting / 60f))
                         * Mathf.Lerp(SpiderTuning.WallPace, 1f, Mathf.Clamp01((s.up.y - 0.3f) / 0.5f)); // a little slower up a wall: the feet keep up
            s.pace = Mathf.MoveTowards(s.pace, pace, dt * 1.5f);
            return off;
        }

        /// <summary>The up turns towards the surface's; the forward goes round with it (on the ground into a wall becomes up the wall).</summary>
        public static void Turn(SpiderBodyState s, Vector3 up, float k) => SurfaceWalkUseCase.Turn(ref s.up, ref s.forward, up, k);

        /// <summary>
        /// The planted feet (the user: the body should follow its footholds, not only the surface under it): the plane
        /// through them tilts it - a foot set up a wall pitches the body towards the wall, so the others reach it easily -
        /// and their middle sets its height, with the surface under it. Adds their lean to <paramref name="normals"/>;
        /// <paramref name="onFeet"/>: where the body would be over them.
        /// </summary>
        internal static void LeanOnFeet(SpiderBodyState s, SpiderLeg[] legs, int[] ring, float ahead, float dt, ref Vector3 normals,
            out int planted, out Vector3 onFeet)
        {
            planted = 0;
            Vector3 centre = Vector3.zero, feetNormals = Vector3.zero;
            for (int i = 0; i < legs.Length; i++)
                if (legs[i].Planted)
                {
                    centre += legs[i].Foot;
                    feetNormals += legs[i].Normal;
                    planted++;
                }
            // The surfaces they stand on lean it too (a foot up a wall turns it up the wall).
            if (planted > 0)
                normals += feetNormals / planted * 1.2f;
            Vector3 feetUp = Vector3.zero;
            if (planted >= 3)
            {
                centre /= planted;
                // Newell's normal of the feet taken round the body in order.
                Vector3 first = default, last = default;
                bool any = false;
                foreach (int i in ring)
                {
                    if (!legs[i].Planted)
                        continue;
                    Vector3 q = legs[i].Foot - centre;
                    if (any)
                        feetUp += Vector3.Cross(last, q);
                    else
                        first = q;
                    last = q;
                    any = true;
                }
                feetUp += Vector3.Cross(last, first);
                if (Vector3.Dot(feetUp, s.up) < 0f)
                    feetUp = -feetUp;
                if (feetUp.sqrMagnitude > 1e-6f)
                {
                    feetUp.Normalize();
                    // Less so right at a wall it is turning up onto: there the wall leads.
                    normals += feetUp * (SpiderTuning.FeetLean * Mathf.Clamp01(ahead / SpiderSurfaceUseCase.PROBE_AHEAD));
                }
            }
            onFeet = centre + (feetUp.sqrMagnitude > 0f ? feetUp : s.up) * Height(s, dt);
        }

        /// <summary>
        /// Moves the body this frame: on a surface it turns its up to <paramref name="normals"/>, walks along its forward
        /// (unless <paramref name="stop"/> or jammed against a wall) and keeps its height over the surface and its feet,
        /// off a wall ahead and beside; clinging by its feet alone it creeps on; with nothing under it it falls. Sets the
        /// gap to the surface.
        /// </summary>
        public static void Move(SpiderBodyState s, ref Vector3 p, Vector3 normals, bool hasSurface, Vector3 surface, float ahead,
            int planted, Vector3 onFeet, bool stop, float dt)
        {
            if (hasSurface && normals.sqrMagnitude > 1e-4f)
            {
                s.fall = Vector3.zero;
                Turn(s, normals.normalized, SpringUseCase.SmoothRate(dt, SpiderTuning.UpRate));
                // Along the forward, unless jammed against a wall it is still turning up onto.
                if (!stop && ahead > SpiderTuning.BodyHeight * 0.55f)
                    p += s.forward * (SpiderSteerUseCase.Heading(s) * SpiderTuning.Speed * s.pace * s.edge * SpiderSteerUseCase.PilotPace(s) * dt);
                // The height: over the surface, and over its feet - only up and down by them (their middle is always
                // behind a walking body: taken whole it held the body back).
                // Over a low thing ahead (Low): the body rises to clear its top - eased up and down at STEP_UP_RATE, as
                // it flickered in and out of sight the body jerked (the user).
                float wantLift = s.stepUpFor > 0f ? Mathf.Max(0f, Vector3.Dot(s.stepUp - surface, s.up)) : 0f;
                s.lift = Mathf.MoveTowards(s.lift, wantLift, STEP_UP_RATE * dt);
                surface += s.up * s.lift;
                Vector3 move = surface + s.up * Height(s, dt) - p;
                if (planted >= 4)
                {
                    float rise = Mathf.Lerp(Vector3.Dot(move, s.up), Vector3.Dot(onFeet - p, s.up),
                        SpiderTuning.FeetHeight * Mathf.Clamp01(ahead / SpiderSurfaceUseCase.PROBE_AHEAD));
                    move += s.up * (rise - Vector3.Dot(move, s.up));
                }
                // Eased, and no faster than HEIGHT_SPEED along its up: a ray down that slips onto another face of a house
                // moved the body half a metre in a frame (the user: jerks).
                Vector3 heightStep = move * (SpringUseCase.SmoothRate(dt, SpiderTuning.HeightRate));
                float along = Vector3.Dot(heightStep, s.up), most = HEIGHT_SPEED * dt;
                if (Mathf.Abs(along) > most)
                    heightStep += s.up * (Mathf.Sign(along) * most - along);
                p += heightStep;
                // Kept off the wall in front: pushed back along its normal, so it turns up onto it instead of pressing its
                // body into it (the user: it ran its body into the house and its feet had nowhere to go).
                float standOff = SpiderTuning.BodyHeight * STAND_OFF;
                if (s.wallDistance < standOff && Vector3.Dot(s.up, s.wallNormal) < 0.5f) // not once it is turning up onto it: that held it stuck
                    p += s.wallNormal * ((standOff - s.wallDistance) * (SpringUseCase.SmoothRate(dt, STAND_OFF_RATE))); // gently: at the height's rate it jerked
                // And off a wall beside it, to give the legs on that side room (SideWalls).
                if (s.sideFor > 0f)
                    p += s.sidePush * (SpringUseCase.SmoothRate(dt, STAND_OFF_RATE));
            }
            else if (planted >= 3)
            {
                // Clinging on by the feet alone (an edge, an odd corner): it goes on slowly, held up by its feet.
                if (normals.sqrMagnitude > 1e-4f)
                    Turn(s, normals.normalized, SpringUseCase.SmoothRate(dt, SpiderTuning.UpRate));
                if (!stop)
                    p += s.forward * (SpiderSteerUseCase.Heading(s) * SpiderTuning.Speed * s.pace * s.edge * SpiderSteerUseCase.PilotPace(s) * 0.5f * dt);
                p += s.up * (Vector3.Dot(onFeet - p, s.up) * (SpringUseCase.SmoothRate(dt, SpiderTuning.HeightRate * 0.5f)));
            }
            else
            {
                // Lost the surface: it falls, turning upright.
                s.fall += Vector3.down * (GRAVITY * dt);
                p += s.fall * dt;
                Turn(s, Vector3.up, SpringUseCase.SmoothRate(dt, 3f));
            }

            s.gap = hasSurface ? Vector3.Dot(p - surface, s.up) : -1f;
        }

        /// <summary>
        /// The body's rotation for its forward and up now; sets how fast it tilted (from <paramref name="upBefore"/>) and
        /// its spin from the root's rotation to the new one.
        /// </summary>
        public static Quaternion Rotate(SpiderBodyState s, Vector3 upBefore, Quaternion current, float dt)
        {
            s.tilting = Vector3.Angle(upBefore, s.up) / dt;
            Quaternion rotation = Quaternion.LookRotation(s.forward, s.up);
            (rotation * Quaternion.Inverse(current)).ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f)
                angle -= 360f;
            s.spin = float.IsFinite(axis.x) && Mathf.Abs(angle) > 1e-3f ? axis * (angle * Mathf.Deg2Rad / dt) : Vector3.zero;
            return rotation;
        }

        /// <summary>
        /// The body does not go into houses (the user: it walked into the buildings and was pushed back out). The frame's
        /// move from start to wanted, swept as the body's capsule (cephalothorax to abdomen): what it meets stops it there
        /// and it slides along the face (a wall ahead it then turns up onto, as before). Loose debris and anything already
        /// overlapped at the start are passed through.
        /// </summary>
        public static Vector3 Swept(RaycastHit[] sweep, Vector3 start, Vector3 wanted, Quaternion rotation)
        {
            Vector3 move = wanted - start;
            for (int pass = 0; pass < 2 && move.sqrMagnitude > 1e-8f; pass++)
            {
                float length = move.magnitude;
                Vector3 dir = move / length;
                Vector3 head = start + rotation * new Vector3(0f, 0f, SpiderLookUseCase.THORAX_AT.z);
                Vector3 tail = start + rotation * new Vector3(0f, SpiderLookUseCase.ABDOMEN_AT.y, SpiderLookUseCase.ABDOMEN_AT.z);
                int count = Physics.CapsuleCastNonAlloc(head, tail, BODY_RADIUS, dir, sweep, length + SWEEP_SKIN, ~0, QueryTriggerInteraction.Ignore);
                float nearest = float.MaxValue;
                Vector3 normal = Vector3.zero;
                for (int i = 0; i < count; i++)
                {
                    RaycastHit hit = sweep[i];
                    if (hit.distance <= 0f || hit.distance >= nearest)
                        continue; // overlapped at the start: let it go (pushing out of it jerked)
                    Rigidbody body = hit.rigidbody;
                    if (body != null && !body.isKinematic)
                        continue;
                    nearest = hit.distance;
                    normal = hit.normal;
                }
                if (nearest == float.MaxValue)
                    return start + move;
                float free = Mathf.Max(0f, nearest - SWEEP_SKIN);
                start += dir * free;
                // What is left slides along the face it met.
                move = Vector3.ProjectOnPlane(dir * (length - free), normal);
            }
            return start;
        }

        /// <summary>
        /// Rises a little while a group of legs is in the air (the rest push it up), dips as they land; leans off the
        /// side lifting more legs and noses down with the front ones; breathing a little on top. Standing idle it shifts
        /// its weight slowly from side to side and back to front. The look's local pose.
        /// </summary>
        internal static void Bob(SpiderBodyState s, SpiderLeg[] legs, float dt, float time, out Vector3 localPosition, out Quaternion localRotation)
        {
            float lift = 0f, roll = 0f, pitch = 0f;
            int up = 0;
            for (int i = 0; i < legs.Length; i++)
            {
                SpiderLeg leg = legs[i];
                if (!leg.Stepping)
                    continue;
                float sin = Mathf.Sin(leg.Progress * Mathf.PI);
                lift += sin;
                roll += Mathf.Sign(leg.HipLocal.x) * sin;
                pitch += leg.HipLocal.z > 0.5f ? sin : 0f;
                up++;
            }
            if (up > 0)
            {
                lift /= up;
                roll /= up;
            }
            float k = SpringUseCase.SmoothRate(dt, BOB_EASE);
            s.bob = Mathf.Lerp(s.bob, lift * BOB - BOB * 0.35f, k); // and sinks a little between steps
            s.roll = Mathf.Lerp(s.roll, roll * BOB_ROLL, k);
            s.pitch = Mathf.Lerp(s.pitch, Mathf.Min(pitch, 1f) * BOB_PITCH, k);
            float breath = Mathf.Sin(time * 2.3f) * 0.03f;
            s.sway = Mathf.MoveTowards(s.sway, s.halted ? 1f : 0f, dt * 0.8f);
            float t = time;
            float swayRoll = Mathf.Sin(t * 0.9f) * 3f * s.sway, swayPitch = Mathf.Sin(t * 0.55f + 1f) * 2f * s.sway;
            float swayDip = (Mathf.Sin(t * 0.7f) * 0.5f - 0.5f) * 0.12f * s.sway;
            localPosition = new Vector3(0f, s.bob + breath + swayDip, 0f);
            localRotation = Quaternion.Euler(s.pitch + swayPitch, 0f, s.roll + swayRoll);
        }
    }
}
