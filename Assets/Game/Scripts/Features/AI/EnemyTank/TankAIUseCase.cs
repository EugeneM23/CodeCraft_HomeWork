using Atomic.Entities;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The AI tank's rules (<see cref="TankAIBrain"/>): where the gun is, the aim, the sticks for a hold and a drive, when it
    /// is stuck and backs off, when the cannon is on its target and what lies in the line of fire. Stateless: the brain keeps
    /// its timers and the hit buffer and passes them in.
    /// </summary>
    public static class TankAIUseCase
    {
        public const float FIRE_ANGLE = 4f;     // the turret is this close to the aim, degrees
        public const float FULL_TURN = 35f;     // hull angle off that gives a full stick, degrees
        public const float STUCK_SPEED = 0.6f;  // under this while throttling it is stuck, m/s
        public const float STUCK_TIME = 1.5f;
        public const float BACKUP_TIME = 1.6f;
        public const float AIM_HEIGHT = 1.2f;
        public const float CRANK_TIME = 3f;     // the engine cranks two seconds after it gets its driver
        public const float ENEMY_HUE = 0.28f;   // enemies are painted green (the user)

        /// <summary>The hull's nose on the ground (flat, normalized); straight up or down — world forward.</summary>
        public static Vector3 FlatForward(Vector3 forward)
        {
            forward.y = 0f;
            return forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector3.forward;
        }

        /// <summary>The turret's pivot; without one a point <see cref="AIM_HEIGHT"/> over the hull.</summary>
        public static Vector3 GunPosition(Transform pivot, Vector3 hullPosition) =>
            pivot != null ? pivot.position : hullPosition + Vector3.up * AIM_HEIGHT;

        /// <summary>A direction to turn the turret along; false — too short to tell.</summary>
        public static bool TryAimDirection(Vector3 direction, out Vector3 aim)
        {
            if (direction.sqrMagnitude > 0.01f)
            {
                aim = direction.normalized;
                return true;
            }

            aim = default;
            return false;
        }

        /// <summary>Where to aim at <paramref name="target"/>: the player's tank at its aim point, anything else at its position.</summary>
        public static Vector3 AimPointOf(Transform target, PlayerTank player) =>
            target != null && target == player.Transform ? player.AimPoint
                : target != null ? target.position : Vector3.zero;

        /// <summary>The stick (−1 … 1) that turns the hull from <paramref name="forward"/> to <paramref name="flat"/>.</summary>
        public static float Turn(Vector3 forward, Vector3 flat) =>
            Mathf.Clamp(Vector3.SignedAngle(forward, flat, Vector3.up) / FULL_TURN, -1f, 1f);

        /// <summary>The sticks standing still, the hull turned to <paramref name="face"/> (flat); zero — just stands.</summary>
        public static Vector2 HoldStick(Vector3 forward, Vector3 face)
        {
            face.y = 0f;
            float turn = face.sqrMagnitude > 0.01f ? Turn(forward, face) : 0f;
            // Small turns are left alone: the tank does not twitch on the spot.
            return new Vector2(Mathf.Abs(turn) < 0.15f ? 0f : turn, 0f);
        }

        /// <summary>
        /// The sticks driving along <paramref name="flat"/> with <paramref name="throttle"/> (−1 back … 1 ahead): ahead it
        /// turns first when the goal is well off the nose; boost only when roughly facing it.
        /// </summary>
        public static Vector2 DriveStick(Vector3 forward, Vector3 flat, float throttle, bool boost, out bool boostOn)
        {
            flat.y = 0f;
            float angle = Vector3.SignedAngle(forward, flat, Vector3.up);
            float turn = Mathf.Clamp(angle / FULL_TURN, -1f, 1f);
            if (throttle > 0f)
                // Ahead at full only when roughly facing it; turn on the spot when it is behind.
                throttle *= Mathf.Abs(angle) < 60f ? 1f : Mathf.Abs(angle) < 110f ? 0.3f : 0f;
            boostOn = boost && Mathf.Abs(angle) < 30f;
            return new Vector2(turn, throttle);
        }

        /// <summary>
        /// Throttling and not moving: up against a wall or a house. After <see cref="STUCK_TIME"/> of it the tank backs off
        /// for <see cref="BACKUP_TIME"/>, turning to a random side. True — it starts backing off now.
        /// </summary>
        public static bool TickStuck(ref float stuck, ref float backup, ref float backupTurn, float now, float startedAt,
            float throttle, float speed, float dt)
        {
            if (now > startedAt + CRANK_TIME && Mathf.Abs(throttle) > 0.5f && Mathf.Abs(speed) < STUCK_SPEED)
            {
                stuck += dt;
                if (stuck > STUCK_TIME)
                {
                    stuck = 0f;
                    backup = BACKUP_TIME;
                    backupTurn = Random.value < 0.5f ? -1f : 1f;
                    return true;
                }
            }
            else
                stuck = 0f;

            return false;
        }

        /// <summary>A frame of backing off: true while there is some left (it is used up by <paramref name="dt"/>).</summary>
        public static bool TickBackup(ref float backup, float dt)
        {
            if (backup <= 0f)
                return false;
            backup -= dt;
            return true;
        }

        /// <summary>The engine is still cranking: no shots yet.</summary>
        public static bool IsCranking(float now, float startedAt) => now < startedAt + CRANK_TIME;

        /// <summary>The barrel is within <see cref="FIRE_ANGLE"/> of <paramref name="target"/> on the ground.</summary>
        public static bool IsOnTarget(Vector3 barrel, Vector3 pivot, Vector3 target)
        {
            Vector3 want = target - pivot;
            barrel.y = 0f;
            want.y = 0f;
            return !(Vector3.Angle(barrel, want) > FIRE_ANGLE);
        }

        /// <summary>
        /// What lies between <paramref name="from"/> and <paramref name="to"/>, past <paramref name="self"/>, loose debris and
        /// <paramref name="through"/> (the target's own body). Voxel walls are no cover — a shell goes through them or blows
        /// them open; anything else solid blocks, <paramref name="block"/> (a friend in the way) too. <paramref name="hits"/>
        /// is the caller's buffer.
        /// </summary>
        public static TankAIBrain.LineOfFire Line(Vector3 from, Vector3 to, Transform self, Transform through,
            Transform block, RaycastHit[] hits)
        {
            Vector3 dir = to - from;
            float length = dir.magnitude;
            if (length < 0.01f)
                return TankAIBrain.LineOfFire.Clear;
            int count = Physics.RaycastNonAlloc(from, dir / length, hits, length, ~0, QueryTriggerInteraction.Ignore);
            TankAIBrain.LineOfFire line = TankAIBrain.LineOfFire.Clear;
            for (int i = 0; i < count; i++)
            {
                Transform hit = hits[i].transform;
                if (block != null && hit.IsChildOf(block))
                    return TankAIBrain.LineOfFire.Blocked;
                if (hit.IsChildOf(self) || (through != null && hit.IsChildOf(through)))
                    continue;
                if (hits[i].rigidbody != null && !hits[i].rigidbody.isKinematic)
                {
                    // Another tank is solid; loose debris is not.
                    if (hits[i].rigidbody.GetComponent<TankAIBrain>() != null)
                        return TankAIBrain.LineOfFire.Blocked;
                    continue;
                }
                if (!Game.Voxels.VoxelDamage.IsVoxel(hits[i].collider))
                    return TankAIBrain.LineOfFire.Blocked;
                line = TankAIBrain.LineOfFire.ThroughVoxels;
            }
            return line;
        }

        /// <summary>
        /// A tank just put down made an AI tank driven by <typeparamref name="T"/>: enemies in green (the user), the player
        /// and allies keep the steel blue-grey; lamps for all, a searchlight for allies.
        /// </summary>
        public static T Equip<T>(MonoEntity tank) where T : TankAIBrain
        {
            bool enemy = typeof(T) == typeof(EnemyTankBrain);
            // Painted before the skin is built.
            if (enemy)
                Paint(tank, ENEMY_HUE);
            // Lamps (the user): enemies headlights and brake lights, allies a searchlight too.
            tank.gameObject.AddComponent<TankLamps>().Init(!enemy);
            return tank.gameObject.AddComponent<T>();
        }

        /// <summary>Every voxel model of <paramref name="tank"/> (inactive too) repainted to <paramref name="hue"/>.</summary>
        public static void Paint(MonoEntity tank, float hue)
        {
            foreach (Game.Voxels.VoxelizedModel model in tank.GetComponentsInChildren<Game.Voxels.VoxelizedModel>(true))
                model.RepaintHue = hue;
        }
    }
}
