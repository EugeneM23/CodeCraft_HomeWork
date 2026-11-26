using UnityEngine;

namespace Game
{
    /// <summary>
    /// How the tracks drive the hull (TankDriveBehaviour): the stick, the way along the ground, the speeds wanted
    /// and how they ramp, the push the tracks give with its sideways grip and traction caps, the extra squat and dip,
    /// and the spin about the hull's own up. The speed ramp itself is TankDriveMath's.
    /// </summary>
    public static class TankDriveUseCase
    {
        /// <summary>How far (m/s) the wanted speed may stay above the speed the hull makes against an obstacle.</summary>
        public const float STALL_MARGIN = 2f;

        /// <summary>Most the tracks pull along the hull (m/s²): enough to climb out of a crater or onto a ramp.</summary>
        public const float TRACTION = 16f;

        /// <summary>The stick as the tracks take it: each axis within -1..1; centred when nobody can drive.</summary>
        public static Vector2 Stick(bool canDrive, Vector2 stick)
        {
            Vector2 input = canDrive ? stick : Vector2.zero;
            input.x = Mathf.Clamp(input.x, -1f, 1f);
            input.y = Mathf.Clamp(input.y, -1f, 1f);
            return input;
        }

        /// <summary>The hull's forward along the ground; its own forward where that is undefined (standing on end).</summary>
        public static Vector3 Forward(Quaternion rotation, Vector3 groundNormal)
        {
            Vector3 forward = Vector3.ProjectOnPlane(rotation * Vector3.forward, groundNormal);
            return forward.sqrMagnitude > 1e-6f ? forward.normalized : rotation * Vector3.forward;
        }

        /// <summary>
        /// A speed the hull is not making (nosed into a ramp, a crater wall) is dropped to what it makes plus a
        /// margin: the tracks keep pulling against the obstacle instead of starting from rest every step,
        /// which left a tank in a crater pushing with almost nothing and stuck for good.
        /// Reared up past 35° (nosed up a house wall) the margin fades out by 50°: tanks climb ramps and craters,
        /// not walls.
        /// </summary>
        /// <param name="speed">The speed wanted so far (m/s along the hull).</param>
        /// <param name="actual">The speed the hull makes along its way on the ground.</param>
        public static float HoldStall(float speed, float actual, Quaternion rotation)
        {
            float pitch = Vector3.Angle(rotation * Vector3.up, Vector3.up);
            float margin = STALL_MARGIN * Mathf.InverseLerp(50f, 35f, pitch);
            if (Mathf.Abs(actual) < Mathf.Abs(speed))
                speed = actual + Mathf.Clamp(speed - actual, -margin, margin);
            return speed;
        }

        /// <summary>
        /// Shift: a stronger engine, not a shove. Whatever the stick asks for comes quicker and goes
        /// further — the speed and the turn rate both, and how fast each is reached — so a boosted
        /// turn traces the same arc, only faster. With the stick centred Shift asks for nothing.
        /// </summary>
        public static float Boost(bool held, Vector2 input, float multiplier) =>
            held && input != Vector2.zero ? multiplier : 1f;

        /// <summary>The wanted speed one step on: towards the throttle's share of top speed, braking with the brakes'.</summary>
        public static float Speed(float speed, float throttle, float maxSpeed, float boost, float acceleration, float braking,
            float deltaTime) =>
            TankDriveMath.Approach(speed, throttle * maxSpeed * boost, acceleration * boost, braking, deltaTime);

        /// <summary>The wanted turn rate (°/s) one step on: towards the stick's share of the top turn rate.</summary>
        public static float TurnRate(float turnRate, float turn, float turnSpeed, float boost, float turnAcceleration,
            float deltaTime) =>
            Mathf.MoveTowards(turnRate, turn * turnSpeed * boost, turnAcceleration * boost * deltaTime);

        /// <summary>
        /// The change of velocity the tracks give this step, along the ground: the wanted velocity, minus what the
        /// hull already has in that plane, by the grip.
        /// At high speed the tracks hold sideways only up to <paramref name="sideGrip"/>: a sharp turn slides out by the
        /// excess (<paramref name="drifting"/>). Below the drift speed the limit climbs with (driftSpeed / speed)², so a
        /// drift that slows past it grips back smoothly instead of snapping straight in one step.
        /// The pull along the hull is an engine's, not a wall's: capped at <see cref="TRACTION"/>.
        /// </summary>
        /// <param name="speed">The speed wanted along <paramref name="forward"/>.</param>
        /// <param name="planar">The hull's velocity in the ground's plane.</param>
        /// <param name="actual">The speed the hull makes along <paramref name="forward"/>.</param>
        public static Vector3 TrackChange(Vector3 forward, Vector3 ground, float speed, Vector3 planar, float actual, float grip,
            float driftSpeed, float sideGrip, float deltaTime, out bool drifting)
        {
            Vector3 change = (forward * speed - planar) * grip;

            drifting = false;
            Vector3 side = Vector3.Cross(ground, forward);
            float moving = Mathf.Abs(actual);
            if (!float.IsPositiveInfinity(sideGrip) && moving > 0.5f * driftSpeed && side.sqrMagnitude > 1e-6f)
            {
                side.Normalize();
                float lateral = Vector3.Dot(change, side);
                float ratio = Mathf.Max(1f, driftSpeed / moving);
                float hold = sideGrip * ratio * ratio * grip * deltaTime;
                if (Mathf.Abs(lateral) > hold)
                {
                    drifting = true;
                    change += side * (Mathf.Clamp(lateral, -hold, hold) - lateral);
                }
            }

            // Normal driving asks far less; against an obstacle the stall margin asks a lot, and this is what it gets.
            float pull = Vector3.Dot(change, forward);
            float maxPull = TRACTION * grip * deltaTime;
            if (Mathf.Abs(pull) > maxPull)
                change -= forward * (pull - Mathf.Clamp(pull, -maxPull, maxPull));
            return change;
        }

        /// <summary>
        /// The rest of the squat and the dip: the same push along the hull, from a lever (pitchLean - 1) times as
        /// long again below the centre of mass. None with the centre of mass not above the contact or a lean of 1.
        /// </summary>
        /// <param name="drop">Height (m) of the centre of mass over the tracks' contact centre, along the hull's up.</param>
        public static bool TryGetPitchLean(Vector3 push, Vector3 forward, Vector3 up, float drop, float pitchLean,
            out Vector3 torque)
        {
            torque = Vector3.zero;
            if (!(drop > 0f && !Mathf.Approximately(pitchLean, 1f)))
                return false;
            Vector3 along = forward * Vector3.Dot(push, forward);
            torque = Vector3.Cross(-up * (drop * (pitchLean - 1f)), along);
            return true;
        }

        /// <summary>Spin about the hull's own up towards the turn rate (°/s), by the grip; pitch and roll stay the springs' business.</summary>
        public static Vector3 Spin(Vector3 angularVelocity, Vector3 up, float turnRate, float grip)
        {
            float yaw = Vector3.Dot(angularVelocity, up);
            return angularVelocity + up * ((turnRate * Mathf.Deg2Rad - yaw) * grip);
        }
    }
}
