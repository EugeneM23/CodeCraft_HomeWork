using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The player driving a spider (<see cref="SpiderPilot"/>): which spider is taken, where a new one is put, the keys
    /// along the camera's view, the third-person orbit camera kept out of walls, the readout.
    /// </summary>
    public static class SpiderPilotUseCase
    {
        public const float SPAWN_AHEAD = 12f;    // m in front of the tank a new spider is put
        public const float LOOK_SENSITIVITY = 0.12f; // deg per pixel of mouse
        public const float MIN_PITCH = -10f, MAX_PITCH = 75f;
        public const float MIN_DISTANCE = 6f, MAX_DISTANCE = 40f;
        public const float PIVOT_UP = 1.2f;      // m over the body's middle the camera looks at
        public const float CAMERA_RADIUS = 0.3f;
        public const float FOLLOW = 12f;         // how fast the camera's centre catches up, 1/s

        /// <summary>The spider nearest the tank (any, when there is no tank).</summary>
        public static T Nearest<T>(System.Collections.Generic.IReadOnlyList<T> spiders, Vector3 from, bool hasTank) where T : Component
        {
            T best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < spiders.Count; i++)
            {
                T spider = spiders[i];
                float d = hasTank ? (spider.transform.position - from).sqrMagnitude : 0f;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = spider;
                }
            }
            return best;
        }

        /// <summary>The tank's heading on the flat a new spider faces along (world forward when it points straight up or down).</summary>
        public static Vector3 SpawnFacing(Vector3 tankForward)
        {
            tankForward.y = 0f;
            return tankForward.sqrMagnitude > 0.01f ? tankForward.normalized : Vector3.forward;
        }

        /// <summary>The camera's yaw (deg) looking along <paramref name="forward"/>.</summary>
        public static float YawOf(Vector3 forward) => Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;

        /// <summary>The mouse turns the look round: yaw free, pitch kept between <see cref="MIN_PITCH"/> and <see cref="MAX_PITCH"/>.</summary>
        public static void Look(ref float yaw, ref float pitch, Vector2 delta)
        {
            yaw += delta.x * LOOK_SENSITIVITY;
            pitch = Mathf.Clamp(pitch - delta.y * LOOK_SENSITIVITY, MIN_PITCH, MAX_PITCH);
        }

        /// <summary>The wheel moves the camera nearer or further, in steps.</summary>
        public static float Zoom(float distance, float wheel) =>
            Mathf.Abs(wheel) > 0.01f ? Mathf.Clamp(distance * (wheel > 0f ? 0.88f : 1.12f), MIN_DISTANCE, MAX_DISTANCE) : distance;

        /// <summary>
        /// The keys (<paramref name="stick"/>: WASD, y forward) along the camera's view on the flat: the push, at most 1;
        /// S without W backs it up, still facing ahead (S+A / S+D: back and to the side).
        /// </summary>
        public static Vector3 Drive(Vector2 stick, float yaw, out bool reverse)
        {
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            Vector3 move = turn * new Vector3(stick.x, 0f, stick.y);
            reverse = stick.y < -0.1f;
            return Vector3.ClampMagnitude(move, 1f);
        }

        /// <summary>
        /// Where the orbit camera stands: <paramref name="distance"/> back from the pivot along its look, pulled in by walls
        /// and roofs (the spider's own parts have no colliders); pulled in close (a narrow street, the spider up a house) it
        /// rises over the spider instead and looks down at it, so it never ends up in the bricks - the rise eased in
        /// <paramref name="rise"/>.
        /// </summary>
        public static Vector3 Orbit(RaycastHit[] hits, Vector3 pivot, float pitch, float yaw, float distance, ref float rise, float dt)
        {
            Quaternion look = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 back = look * Vector3.back;
            float reach = distance;
            int count = Physics.SphereCastNonAlloc(pivot, CAMERA_RADIUS, back, hits, distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Rigidbody body = hits[i].rigidbody;
                if (body != null && !body.isKinematic)
                    continue;
                if (hits[i].distance > 0f)
                    reach = Mathf.Min(reach, hits[i].distance);
            }
            float squeeze = Mathf.Clamp01((MIN_DISTANCE - reach) / MIN_DISTANCE);
            if (squeeze > 0f)
            {
                float up = MIN_DISTANCE * 1.5f * squeeze;
                if (Physics.SphereCast(pivot, CAMERA_RADIUS, Vector3.up, out RaycastHit roof, up, ~0, QueryTriggerInteraction.Ignore))
                    up = Mathf.Max(0f, roof.distance - CAMERA_RADIUS);
                rise = Mathf.Lerp(rise, up, SpringUseCase.SmoothRate(dt, 6f));
            }
            else
                rise = Mathf.Lerp(rise, 0f, SpringUseCase.SmoothRate(dt, 6f));
            return pivot + back * reach + Vector3.up * rise;
        }

        /// <summary>The camera's centre catching up with the spider's middle.</summary>
        public static Vector3 Follow(Vector3 pivot, Vector3 spider, float dt) => Vector3.Lerp(pivot, spider + Vector3.up * PIVOT_UP, SpringUseCase.SmoothRate(dt, FOLLOW));

        /// <summary>The readout of a driven spider from its walking state and legs.</summary>
        public static string Readout(SpiderBodyState s, SpiderLeg[] legs)
        {
            LegGaitUseCase.CountLegs(legs, out int planted, out int stepping, out int hanging);
            return Readout(SpiderBodyUseCase.Speed(s), s.turnRate, s.pilotReverse, s.pilotCrouch, s.pilotRun, planted, stepping,
                hanging, s.gap, Vector3.Angle(s.up, Vector3.up), s.up.y < 0.6f,
                SpiderSteerUseCase.OnHouse(s.root.position.y, s.groundY, s.up));
        }

        /// <summary>The readout: its speed, feet, height and tilt.</summary>
        public static string Readout(float speed, float turnRate, bool reverse, bool crouch, bool run, int planted, int stepping, int hanging,
            float gap, float tilt, bool onWall, bool onHouse)
        {
            string where = onWall ? "на стене" : onHouse ? "на доме" : "на земле";
            string mode = (reverse ? "назад, " : "") + (crouch ? "низко" : run ? "бег" : "шаг");
            string height = gap >= 0f ? $"{gap:0.00} м" : "нет опоры под телом";
            return $"Скорость {speed:0.0} м/с ({mode}), поворот {turnRate:0}°/с\n"
                   + $"Лапы: на опоре {planted}, в шаге {stepping}, висят {hanging}\n"
                   + $"Высота над поверхностью {height}, наклон {tilt:0}°, {where}";
        }
    }
}
