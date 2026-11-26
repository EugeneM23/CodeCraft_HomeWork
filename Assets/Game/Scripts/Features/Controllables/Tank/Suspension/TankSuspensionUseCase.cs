using UnityEngine;

namespace Game
{
    /// <summary>
    /// The tank's raycast suspension (TankSuspensionBehaviour): the springs tuned to the hull, the ground a wheel
    /// finds and how deep it sinks into mud, the spring forces of a step, the righting torque past the soft tilt, and
    /// when a parked tank is put to sleep and woken again. The spring sums are SuspensionMath's.
    /// </summary>
    public static class TankSuspensionUseCase
    {
        /// <summary>
        /// What a wheel can stand on: not the tank itself or the player (9 Character), not enemies
        /// (8) or dummies (7) — the hull shoves those, it does not climb them — and not layer 6 (Interactable)
        /// or anything flying (11 ThrowItem, 12 Bullet, 13 Weapon). Floor, walls and platforms
        /// count; of debris and floor chips only what is not loose (see FindGround).
        /// Layer names: ProjectSettings/TagManager.asset.
        /// </summary>
        public const int GROUND_MASK = ~((1 << PhysicsLayers.Interactable) | (1 << PhysicsLayers.Dummy) | (1 << PhysicsLayers.Enemy) | (1 << PhysicsLayers.Character) | (1 << PhysicsLayers.ThrowItem) | (1 << PhysicsLayers.Bullet) | (1 << PhysicsLayers.Weapon));

        /// <summary>Lean (degrees) the hull may take freely; past it, it is pulled back up.</summary>
        public const float SOFT_TILT = 30f;

        /// <summary>
        /// How far (m) above a wheel's mount its ground cast starts. More than a puddle sinks the
        /// tank (a mud thickness, 0.32 m), so the cast never starts inside the floor.
        /// </summary>
        public const float CAST_LIFT = 0.4f;

        /// <summary>Righting acceleration (rad/s²) per radian past the soft limit.</summary>
        public const float UPRIGHT_STIFFNESS = 60f;

        /// <summary>Damping (1/s) of the lean's angular speed while it is being righted.</summary>
        public const float UPRIGHT_DAMPING = 8f;

        /// <summary>Same cap as the character's: an overlap must not launch the hull.</summary>
        public const float MAX_DEPENETRATION = 1f;

        /// <summary>Slower than this (m/s) the hull counts as standing still.</summary>
        public const float REST_SPEED = 0.01f;

        /// <summary>Slower than this (rad/s) the hull counts as not turning.</summary>
        public const float REST_SPIN = 0.01f;

        /// <summary>How long (s) a tank nobody drives has to stand still before it is put to sleep.</summary>
        public const float REST_DELAY = 0.5f;

        /// <summary>How often (s) a sleeping tank looks under its wheels again: a crater blown under it wakes it.</summary>
        public const float REST_PROBE_INTERVAL = 0.2f;

        /// <summary>A wheel's ground counts as changed once it is this much (m) nearer or further.</summary>
        public const float REST_PROBE_TOLERANCE = 0.002f;

        /// <summary>
        /// The last collider looked up for mud, and its MudSurface (null for none): the wheels nearly always stand on
        /// the same floor, so this spares a GetComponent per wheel per step. The behaviour keeps it.
        /// </summary>
        public struct MudCache
        {
            public Collider Collider;
            public MudSurface Mud;
        }

        /// <summary>Springs that carry the hull's weight at the static sag, critically damped by the ratio; no launching overlaps.</summary>
        public static void Tune(Rigidbody body, TankSuspension suspension)
        {
            body.maxDepenetrationVelocity = MAX_DEPENETRATION;

            int wheels = suspension.Wheels.Length;
            float gravity = Mathf.Abs(Physics.gravity.y);
            suspension.Stiffness = SuspensionMath.Stiffness(body.mass, gravity, wheels, suspension.SagDistance);
            suspension.Damping = SuspensionMath.Damping(suspension.Stiffness, body.mass, wheels, suspension.DampingRatio);
        }

        /// <summary>
        /// One step of the springs: every wheel finds its ground, and its spring pushes the hull up at the mount.
        /// The suspension's grounded count, contact centre and ground normal are set from the wheels on the ground.
        /// </summary>
        /// <param name="up">The hull's up.</param>
        /// <param name="hits">The casts' buffer.</param>
        public static void Spring(Rigidbody body, TankSuspension suspension, Vector3 up, float deltaTime, RaycastHit[] hits,
            ref MudCache mud)
        {
            int grounded = 0;
            Vector3 contactSum = Vector3.zero;
            Vector3 normalSum = Vector3.zero;

            foreach (TankWheel wheel in suspension.Wheels)
            {
                Vector3 mount = wheel.Mount.position;
                wheel.PreviousLength = wheel.Length;

                bool hit = FindGround(mount, -up, suspension.WheelRadius, suspension.MaxLength, hits, out RaycastHit ground);
                float sink = hit ? SinkUnder(ground, ref mud) : 0f;

                wheel.Grounded = hit;
                wheel.Length = hit ? ground.distance + sink : suspension.MaxLength;
                wheel.Ground = hit ? ground.collider : null;

                if (!hit)
                    continue;

                wheel.Contact = ground.point - up * sink;
                wheel.Normal = ground.normal;

                float force = SuspensionMath.Force(wheel.Length, wheel.PreviousLength, deltaTime,
                    suspension.MaxLength, suspension.MinLength, suspension.Stiffness, suspension.Damping);

                body.AddForceAtPosition(up * force, mount, ForceMode.Force);

                grounded++;
                contactSum += ground.point;
                normalSum += ground.normal;
            }

            suspension.GroundedCount = grounded;
            suspension.ContactCentre = grounded > 0 ? contactSum / grounded : body.worldCenterOfMass;
            suspension.GroundNormal = grounded > 0 ? normalSum.normalized : Vector3.up;
        }

        /// <summary>
        /// The nearest thing under the wheel that can carry it. Loose bodies — wall pieces knocked
        /// out, floor chips, casings, a crate — are not ground: a wheel standing on a brick would
        /// lift the hull onto a pile of rubble, tip it and hang it up. The hull shoves loose things
        /// aside instead, and the wheels roll on the floor beneath them.
        /// </summary>
        /// <param name="hits">The cast's buffer.</param>
        public static bool FindGround(Vector3 mount, Vector3 down, float wheelRadius, float maxLength, RaycastHit[] hits,
            out RaycastHit ground)
        {
            // Cast from above the mount: sunk into a puddle the mount comes down to the floor's
            // collider, and a sphere starting inside the floor would not find it at all. Distances
            // are then measured from the mount again.
            int count = Physics.SphereCastNonAlloc(mount - down * CAST_LIFT, wheelRadius, down, hits,
                maxLength + CAST_LIFT, GROUND_MASK, QueryTriggerInteraction.Ignore);

            ground = default;
            float nearest = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];

                // Something the sphere already overlaps at the mount: SphereCast left these out too.
                if (hit.distance <= 0f && hit.point == Vector3.zero)
                    continue;

                Rigidbody body = hit.rigidbody;
                if (body != null && !body.isKinematic)
                    continue;

                if (hit.distance < nearest)
                {
                    nearest = hit.distance;
                    ground = hit;
                }
            }

            if (nearest == float.MaxValue)
                return false;

            ground.distance = Mathf.Max(0f, ground.distance - CAST_LIFT);
            return true;
        }

        /// <summary>
        /// How far below <paramref name="ground"/> the wheel really stands: in mud, under a puddle,
        /// the bottom is deeper than the floor's collider (MudSurface.SinkAt) and the track sinks
        /// into it. Nothing elsewhere.
        /// </summary>
        public static float SinkUnder(RaycastHit ground, ref MudCache mud)
        {
            if (ground.collider != mud.Collider)
            {
                mud.Collider = ground.collider;
                mud.Collider.TryGetComponent(out mud.Mud);
            }

            return mud.Mud != null ? mud.Mud.SinkAt(ground.point) : 0f;
        }

        /// <summary>
        /// Nobody inside, upright, and slower than <see cref="REST_SPEED"/> and <see cref="REST_SPIN"/> for
        /// <see cref="REST_DELAY"/> on end (counted in <paramref name="stillFor"/>). Upright, because past
        /// <see cref="SOFT_TILT"/> the righting torque is still at work. A tank with no driver slot never rests.
        /// </summary>
        /// <param name="driverSlot">The tank has a driver slot.</param>
        /// <param name="driven">Somebody is inside.</param>
        public static bool StoodStillLongEnough(bool driverSlot, bool driven, bool kinematic, Vector3 velocity,
            Vector3 angularVelocity, Vector3 up, float deltaTime, ref float stillFor)
        {
            bool still = driverSlot && !driven && !kinematic
                         && velocity.sqrMagnitude < REST_SPEED * REST_SPEED
                         && angularVelocity.sqrMagnitude < REST_SPIN * REST_SPIN
                         && Vector3.Angle(up, Vector3.up) <= SOFT_TILT;

            stillFor = still ? stillFor + deltaTime : 0f;
            return stillFor >= REST_DELAY;
        }

        /// <summary>
        /// The parked tank goes to sleep, gravity off with it (the springs that carried the weight stop):
        /// a step that wakes it drops it no more than it lifts it.
        /// </summary>
        /// <returns>Whether the body had gravity, to give it back on waking.</returns>
        public static bool Rest(Rigidbody body, TankSuspension suspension)
        {
            bool gravity = body.useGravity;
            body.useGravity = false;
            body.Sleep();
            suspension.Resting = true;
            return gravity;
        }

        /// <summary>The rest is over: gravity back as it was, the body awake.</summary>
        public static void Wake(Rigidbody body, TankSuspension suspension, bool gravity)
        {
            suspension.Resting = false;
            body.useGravity = gravity;
            body.WakeUp();
        }

        /// <summary>Every <see cref="REST_PROBE_INTERVAL"/> (counted in <paramref name="sinceProbe"/>) a sleeping tank looks under its wheels.</summary>
        public static bool IsProbeDue(float deltaTime, ref float sinceProbe)
        {
            sinceProbe += deltaTime;
            if (sinceProbe < REST_PROBE_INTERVAL)
                return false;
            sinceProbe = 0f;
            return true;
        }

        /// <summary>
        /// Whether any wheel would now find other ground than it stood on when the tank went to sleep — a crater
        /// blown under it, the piece it stood on knocked loose. Nothing touches the hull then, so nothing else would wake it.
        /// </summary>
        /// <param name="down">The hull's down.</param>
        public static bool GroundChanged(TankSuspension suspension, Vector3 down, RaycastHit[] hits, ref MudCache mud)
        {
            foreach (TankWheel wheel in suspension.Wheels)
            {
                bool hit = FindGround(wheel.Mount.position, down, suspension.WheelRadius, suspension.MaxLength, hits,
                    out RaycastHit ground);

                if (hit != wheel.Grounded)
                    return true;

                if (hit && (ground.collider != wheel.Ground ||
                            Mathf.Abs(ground.distance + SinkUnder(ground, ref mud) - wheel.Length) > REST_PROBE_TOLERANCE))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Past <see cref="SOFT_TILT"/> a righting torque (an acceleration) grows with the excess, damped, strong enough
        /// that no blast or wall tips the hull much further. None within it.
        /// </summary>
        public static bool TryGetRighting(Vector3 up, Quaternion rotation, Vector3 angularVelocity, out Vector3 torque)
        {
            torque = Vector3.zero;
            float tilt = Vector3.Angle(up, Vector3.up);
            if (tilt <= SOFT_TILT)
                return false;

            Vector3 axis = Vector3.Cross(up, Vector3.up);
            if (axis.sqrMagnitude < 1e-8f)
                axis = rotation * Vector3.right; // upside down: any horizontal axis rights it

            axis.Normalize();

            float excess = (tilt - SOFT_TILT) * Mathf.Deg2Rad;
            float righting = Vector3.Dot(angularVelocity, axis);
            torque = axis * (UPRIGHT_STIFFNESS * excess - UPRIGHT_DAMPING * righting);
            return true;
        }
    }
}
