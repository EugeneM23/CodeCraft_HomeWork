using UnityEngine;

namespace Game
{
    /// <summary>
    /// The gun's nod on its trunnion (<see cref="TankGunSwayBehaviour"/>): a damped spring the hull's motion drives.
    /// The gun lags behind part of the hull's change of pitch, lifts when the tank speeds up, nods when it brakes,
    /// tips against a jolt up or down, and bounces off the cradle stops at ±limit. Stateless: the behaviour keeps the
    /// gun's angle, rate and the smoothed motion and passes them in.
    /// </summary>
    public static class TankGunSwayUseCase
    {
        /// <summary>Below this (rad, rad/s) the gun counts as resting and is left alone.</summary>
        public const float REST = 1e-4f;

        /// <summary>Share of its swing the gun keeps when it bounces off the cradle stop.</summary>
        public const float BOUNCE = 0.4f;

        /// <summary>Most acceleration (m/s²) the gun feels: a driven start or stop, not a shot's kick or a crash.</summary>
        public const float MAX_ACCELERATION = 9f;

        /// <summary>Most angular acceleration (rad/s²) of the hull's pitch the gun feels.</summary>
        public const float MAX_PITCH_ACCELERATION = 12f;

        /// <summary>Seconds over which the hull's motion reaches the gun.</summary>
        public const float SMOOTHING = 0.12f;

        /// <summary>The spring's stiffness (1/s²) and damping (1/s) for its own swing (Hz) and damping ratio.</summary>
        public static void Spring(float frequency, float dampingRatio, out float stiffness, out float damping)
        {
            float w = 2f * Mathf.PI * frequency;
            stiffness = w * w;
            damping = 2f * dampingRatio * w;
        }

        /// <summary>The hull sleeps and the gun is still: nothing to move but the elevation.</summary>
        public static bool IsResting(bool hullSleeping, float angle, float rate) =>
            hullSleeping && Mathf.Abs(angle) < REST && Mathf.Abs(rate) < REST;

        /// <summary>
        /// The trunnion's acceleration up (<paramref name="jolt"/>) and along the barrel (<paramref name="shove"/>),
        /// m/s², capped. The velocity only changes on a physics step, so it is taken over the steps themselves (frame
        /// by frame it would read zero, then twice the real value); between steps the last values stay.
        /// </summary>
        public static void ReadAcceleration(Vector3 velocity, ref Vector3 lastVelocity, float fixedTime,
            ref float lastFixedTime, Vector3 up, Vector3 forward, ref float jolt, ref float shove)
        {
            if (fixedTime <= lastFixedTime)
                return;
            Vector3 change = (velocity - lastVelocity) / (fixedTime - lastFixedTime);
            jolt = Mathf.Clamp(Vector3.Dot(change, up), -MAX_ACCELERATION, MAX_ACCELERATION);
            shove = Mathf.Clamp(Vector3.Dot(change, forward), -MAX_ACCELERATION, MAX_ACCELERATION);
            lastVelocity = velocity;
            lastFixedTime = fixedTime;
        }

        /// <summary>Share of the way to the new value this frame's smoothing goes.</summary>
        public static float Smoothing(float deltaTime) => 1f - Mathf.Exp(-deltaTime / SMOOTHING);

        /// <summary>The felt lift and push follow the trunnion's jolt and shove by <paramref name="smooth"/>.</summary>
        public static void Follow(ref float lift, ref float push, float jolt, float shove, float smooth)
        {
            lift = Mathf.Lerp(lift, jolt, smooth);
            push = Mathf.Lerp(push, shove, smooth);
        }

        /// <summary>
        /// Angular acceleration (rad/s², capped) of the hull's pitch, nose up positive, from its smoothed pitch rate:
        /// about the turret's right axis a positive turn dips the nose. Smoothed: voxel ground knocks the hull's pitch
        /// rate about from step to step.
        /// </summary>
        public static float HullPitchAcceleration(ref float hullRate, Vector3 angularVelocity, Vector3 right,
            float smooth, float deltaTime)
        {
            float rate = Mathf.Lerp(hullRate, -Vector3.Dot(angularVelocity, right), smooth);
            float acceleration = Mathf.Clamp((rate - hullRate) / deltaTime, -MAX_PITCH_ACCELERATION,
                MAX_PITCH_ACCELERATION);
            hullRate = rate;
            return acceleration;
        }

        /// <summary>
        /// One step of the gun's pitch off its rest (rad, up positive) and its rate (rad/s), for a hull whose
        /// pitch (nose up positive) speeds up at <paramref name="hullAcceleration"/> (rad/s²), a tank speeding up
        /// along the barrel at <paramref name="push"/> (m/s²) and a trunnion accelerating up at
        /// <paramref name="lift"/> (m/s²). At ±limit it hits the cradle stop and bounces back off it, losing most
        /// of its swing.
        /// </summary>
        public static void Step(ref float angle, ref float rate, float hullAcceleration, float lift, float push,
            float stiffness, float damping, float inertia, float heave, float surge, float limit, float deltaTime)
        {
            rate += (-stiffness * angle - damping * rate - inertia * hullAcceleration - heave * lift + surge * push) *
                    deltaTime;
            angle += rate * deltaTime;
            if (angle > limit || angle < -limit)
            {
                angle = Mathf.Clamp(angle, -limit, limit);
                rate = -rate * BOUNCE;
            }
        }

        /// <summary>The gun's local rotation: its rest, nodded by <paramref name="angle"/> (rad) and laid by
        /// <paramref name="elevation"/> (degrees, up positive).</summary>
        public static Quaternion Pose(Quaternion rest, float angle, float elevation) =>
            rest * Quaternion.Euler(-(angle * Mathf.Rad2Deg + elevation), 0f, 0f);
    }
}
