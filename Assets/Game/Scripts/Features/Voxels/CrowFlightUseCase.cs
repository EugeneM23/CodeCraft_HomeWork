using UnityEngine;

namespace Game
{
    /// <summary>
    /// How one sandbox crow moves (SandboxCrows): its flight to a point with banking and flapping, its place on the
    /// flock's wheel, its landing on a perch and its head turning while it sits.
    /// </summary>
    public static class CrowFlightUseCase
    {
        public const float SPEED = 7f;             // m/s cruising
        public const float SCARED_SPEED = 11f;
        public const float TURN = 3f;              // how fast a crow swings its heading (1/s)

        /// <summary>Up into the air at <paramref name="speed"/> m/s, a little off straight up.</summary>
        public static void Lift(Crow crow, float speed)
        {
            crow.Away = false;
            crow.State = CrowState.Flying;
            crow.Velocity = Vector3.up * speed + Random.insideUnitSphere * 1.5f;
        }

        public static void FoldWings(Crow crow)
        {
            crow.WingL.localRotation = Quaternion.Euler(0f, 30f, -70f);
            crow.WingR.localRotation = Quaternion.Euler(0f, -30f, 70f);
        }

        /// <summary>A sitting crow: its head turns, each its own way; a small shuffle now and then.</summary>
        public static void LookAround(Crow crow, float t)
        {
            float look = (Mathf.PerlinNoise(crow.Look, t * 0.7f) - 0.5f) * 140f;
            crow.Head.localRotation = Quaternion.Euler(0f, Mathf.Round(look / 25f) * 25f, 0f);
            if (Random.value < 0.002f)
                crow.Body.rotation *= Quaternion.Euler(0f, Random.Range(-60f, 60f), 0f);
        }

        /// <summary>Its place on the flock's wheel round <paramref name="middle"/>, which turns: they keep together and swirl.</summary>
        public static Vector3 WheelSlot(Crow crow, Vector3 middle, float spin, float t)
        {
            float a = crow.Phase + t * spin * (SPEED / Mathf.Max(crow.Radius, 1f));
            return middle + new Vector3(Mathf.Cos(a) * crow.Radius, crow.Lift + Mathf.Sin(a * 2f) * 0.6f, Mathf.Sin(a) * crow.Radius);
        }

        /// <summary>Alone, its place on a small circle round its own point over the house.</summary>
        public static Vector3 SoloSpot(Crow crow, float spin, float t)
        {
            float sa = crow.Phase + t * 1.3f * spin;
            return crow.SoloMiddle + new Vector3(Mathf.Cos(sa) * 3f, Mathf.Sin(sa * 2f) * 0.5f, Mathf.Sin(sa) * 3f);
        }

        /// <summary>
        /// A crow coming down on its perch: slows as it nears and sits down there, wings folded, facing level.
        /// True once it sits.
        /// </summary>
        public static bool StepLanding(Crow crow, float t, float dt)
        {
            Vector3 to = crow.Perch - crow.Body.position;
            float d = to.magnitude;
            if (d < 0.15f)
            {
                crow.Body.position = crow.Perch;
                crow.Velocity = Vector3.zero;
                crow.State = CrowState.Perched;
                crow.NextAct = t + Random.Range(4f, 15f);
                Vector3 flat = crow.Body.forward;
                flat.y = 0f;
                crow.Body.rotation = Quaternion.LookRotation(flat.sqrMagnitude > 1e-4f ? flat : Vector3.forward);
                FoldWings(crow);
                return true;
            }
            Fly(crow, crow.Perch, Mathf.Lerp(1.2f, SPEED, Mathf.Clamp01(d / 6f)), dt, true);
            return false;
        }

        public static void Fly(Crow crow, Vector3 target, float speed, float dt, bool landing)
        {
            crow.Velocity = SteerToward(crow.Velocity, crow.Body.position, target, speed, TURN, dt);
            crow.Body.position += crow.Velocity * dt;

            Vector3 heading = crow.Velocity;
            if (heading.sqrMagnitude > 0.04f)
            {
                // Banks into its turns a little.
                Vector3 flat = new(heading.x, heading.y * 0.4f, heading.z);
                Quaternion face = Quaternion.LookRotation(flat.normalized);
                float bank = Vector3.SignedAngle(crow.Body.forward, flat, Vector3.up) * -1.5f;
                crow.Body.rotation = Quaternion.Slerp(crow.Body.rotation,
                    face * Quaternion.Euler(0f, 0f, Mathf.Clamp(bank, -35f, 35f)), SmoothFactor(6f, dt));
            }

            // Flaps climbing, landing and fast; glides going down.
            bool flapping = landing || crow.Velocity.y > -0.5f || crow.Velocity.magnitude > SPEED * 1.1f;
            crow.Flap += dt * (flapping ? 14f : 2f);
            float angle = flapping ? Mathf.Sin(crow.Flap) * 45f : 8f;
            crow.WingL.localRotation = Quaternion.Euler(0f, 0f, angle);
            crow.WingR.localRotation = Quaternion.Euler(0f, 0f, -angle);
        }

        #region Generic

        /// <summary>
        /// The share of the way to a target an exponential smoothing at <paramref name="rate"/> (1/s) covers in
        /// <paramref name="dt"/>: frame-rate independent Lerp factor.
        /// </summary>
        public static float SmoothFactor(float rate, float dt) => 1f - Mathf.Exp(-rate * dt);

        /// <summary>
        /// A velocity swung toward <paramref name="target"/>: it wants <paramref name="speed"/> m/s straight at it (slower
        /// within a third of a second of it) and turns to that at <paramref name="turn"/> (1/s).
        /// </summary>
        public static Vector3 SteerToward(Vector3 velocity, Vector3 position, Vector3 target, float speed, float turn, float dt)
        {
            Vector3 to = target - position;
            Vector3 want = to.sqrMagnitude > 1e-4f ? to.normalized * Mathf.Min(speed, to.magnitude * 3f) : Vector3.zero;
            return Vector3.Lerp(velocity, want, SmoothFactor(turn, dt));
        }

        #endregion
    }
}
