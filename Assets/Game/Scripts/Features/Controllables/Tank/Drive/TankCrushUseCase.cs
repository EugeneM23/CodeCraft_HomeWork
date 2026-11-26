using System.Collections.Generic;
using Atomic.Elements;
using Atomic.Entities;
using Game.Voxels;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// How the tank runs enemies down (TankCrushBehaviour): the box swept ahead of the hull, who counts as a
    /// victim, how fast a contact or a press closes, which knocked-down body lies under the hull, where the blood
    /// fans fly and how the crush's stain is queued and splashed onto the tank's voxel skin.
    /// </summary>
    public static class TankCrushUseCase
    {
        /// <summary>
        /// How far (m) past this step's travel the hull looks ahead, and how far below its collider:
        /// enough that the enemy dies a step before the hull would reach it.
        /// </summary>
        public const float LEAD = 0.5f;
        public const float BELOW = 0.4f;

        /// <summary>Tank speed (m/s) at which the fans fly at their fastest.</summary>
        public const float FULL_SPEED = 10f;

        /// <summary>More than any body has: a crush always kills.</summary>
        public const int CRUSH_DAMAGE = 100000;

        /// <summary>How far down (m) from the contact the ground is looked for: the fans start just above it.</summary>
        public const float GROUND_PROBE = 3f;

        /// <summary>Lift of the side fans and of the back one: low sheets out, a higher tail behind.</summary>
        public const float SIDE_LIFT = 0.25f;
        public const float BACK_LIFT = 0.6f;

        /// <summary>Share of the tank's own velocity the drops carry.</summary>
        public const float INHERIT = 0.3f;

        /// <summary>Tries per splash to find a spot of skin facing the burst and in reach of it.</summary>
        public const int STAIN_TRIES = 16;

        /// <summary>Splashes laid on the skin per physics step (about 0.15 ms each): see <see cref="EnqueueStain"/>.</summary>
        public const int STAINS_PER_STEP = 12;

        /// <summary>Crushes whose stain is still being laid; more at once and the oldest gives way.</summary>
        public const int PENDING_STAINS = 8;

        /// <summary>
        /// A pressed contact counts as ahead when its normal, which points back at the tank, is at
        /// least this much against the direction of travel (as TankRamBehaviour has it).
        /// </summary>
        public const float AHEAD = 0.3f;

        /// <summary>A knocked-down body pops when its middle is this far (m) inside the hull's footprint: under the tank.</summary>
        public const float COVERED = 0.3f;

        // The kill (damage, death, voxel gibs) and the tank's spray and stain, apart (perf debt of the crush frame).
        private static readonly Unity.Profiling.ProfilerMarker KillMarker = new("Crush.Kill");
        private static readonly Unity.Profiling.ProfilerMarker SprayMarker = new("Crush.SprayAndStain");

        /// <summary>A crush's stain still being laid: the burst in the tank's frame, its height over the ground, the next splash.</summary>
        public struct PendingStain
        {
            public Vector3 LocalBurst;
            public float Height;
            public int Next;
        }

        /// <summary>
        /// The hull's box stretched forward (or back, reversing) over this step's travel and a little more,
        /// and down to the ground under it; and the nose of that box, where the enemies' nearest points are taken.
        /// </summary>
        /// <param name="hullCentre">The hull box's centre in the world.</param>
        /// <param name="halfSize">The hull box's half size in the world (size × lossy scale × 0.5).</param>
        /// <param name="forwardSpeed">The hull's velocity along its own forward (negative reversing).</param>
        public static void SweepAhead(Vector3 hullCentre, Vector3 halfSize, Vector3 forward, Vector3 up, float forwardSpeed,
            float deltaTime, float widthFactor, out Vector3 centre, out Vector3 half, out Vector3 nose)
        {
            half = halfSize;
            float speed = Mathf.Abs(forwardSpeed);
            float lead = speed * deltaTime + LEAD;
            float sign = Mathf.Sign(forwardSpeed);
            centre = hullCentre + forward * (sign * lead * 0.5f) - up * (BELOW * 0.5f);
            half.z += lead * 0.5f;
            half.y += BELOW * 0.5f;
            half.x *= widthFactor;
            nose = hullCentre + forward * (sign * half.z);
        }

        /// <summary>The enemy colliders in a box: their count in <paramref name="hits"/>.</summary>
        public static int OverlapEnemies(Vector3 centre, Vector3 half, Quaternion rotation, Collider[] hits) =>
            Physics.OverlapBoxNonAlloc(centre, half, hits, rotation, 1 << PhysicsLayers.Enemy, QueryTriggerInteraction.Ignore);

        /// <summary>The object whose entity a collider belongs to: its rigidbody's, else its own.</summary>
        public static GameObject Owner(Collider collider) =>
            collider.attachedRigidbody != null ? collider.attachedRigidbody.gameObject : collider.gameObject;

        /// <summary>
        /// A living enemy: the body a touched collider belongs to. One with a crush mark (the elite) only once its
        /// health is down to the mark (CrushRuleUseCase); the speed is checked by the callers.
        /// </summary>
        public static bool TryGetVictim(GameObject other, out IEntity victim)
        {
            if (!other.TryGetEntity(out victim) && !other.FindEntityInParent(out victim))
                return false;

            return IsVictim(victim);
        }

        /// <summary>An enemy, not a vehicle, damageable, alive and down to its crush mark if it has one.</summary>
        public static bool IsVictim(IEntity victim)
        {
            if (!victim.HasEnemyTag() || victim.HasVehicleTag() || !victim.HasDamageableTag() ||
                !victim.TryGetHealth(out Health health) || health.IsEmpty())
                return false;

            float mark = victim.TryGetCrushBelowHealth(out IValue<float> crushBelow)
                ? crushBelow.Value
                : CrushRuleUseCase.NO_MARK;
            return CrushRuleUseCase.IsCrushable(health.GetPercent(), mark);
        }

        /// <summary>
        /// Running into the enemy: how fast the tank closes on it at the point of contact. The contact's normal
        /// points back at the tank: against it is the tank closing in.
        /// </summary>
        public static float ClosingSpeed(Vector3 pointVelocity, Vector3 theirVelocity, Vector3 contactNormal) =>
            Vector3.Dot(pointVelocity - theirVelocity, -contactNormal);

        /// <summary>The driver gives gas (forward or back): only then does pressing against an enemy count.</summary>
        public static bool IsThrottled(float throttle) => !(Mathf.Abs(throttle) < 0.1f);

        /// <summary>
        /// Pressing against an enemy too heavy to shove: the speed the driver asks for counts, while the enemy is
        /// ahead (as TankRamBehaviour does for walls). False with the stick near centre or the contact not ahead.
        /// </summary>
        public static bool TryGetPressingSpeed(float throttle, float maxSpeed, Vector3 hullForward, Vector3 contactNormal,
            out float speed)
        {
            speed = 0f;
            if (Mathf.Abs(throttle) < 0.1f)
                return false;

            Vector3 travel = hullForward * Mathf.Sign(throttle);
            if (Vector3.Dot(contactNormal, travel) > -AHEAD)
                return false;

            speed = Mathf.Abs(throttle) * maxSpeed;
            return true;
        }

        /// <summary>
        /// Run into: a body that can fall is knocked down first (the user); the hull rolling onto it pops it later.
        /// True when the victim is one that falls (knocked down now or already down): it is not killed.
        /// </summary>
        public static bool TryKnockDown(IEntity victim, Collider[] vehicle)
        {
            if (!victim.TryGetBehaviour(out KnockdownBehaviour knockdown))
                return false;
            if (!knockdown.IsDown)
                knockdown.Knock(vehicle);
            return true;
        }

        /// <summary>
        /// The crush itself: the body takes the crusher's blow (<paramref name="crush"/>); if it dies, the crush is
        /// announced (GameSignalsUseCase.Crushed), the blood bursts from under the tracks (<see cref="Spray"/>) and a stain on
        /// the side it burst on is queued for the skin (<see cref="EnqueueStain"/>).
        /// </summary>
        /// <param name="tank">The tank's body: its velocity and frame.</param>
        /// <returns>Whether the body died.</returns>
        public static bool Kill(IGameContext context, IEntity victim, TakeDamageArgs crush, Vector3 point, float speed, Rigidbody tank,
            VoxelizedModel skin, TankCrushConfig config, Color32[] blood, PendingStain[] pending, ref int pendingCount)
        {
            KillMarker.Begin();
            DamageUseCase.TakeDamage(victim, crush);
            KillMarker.End();
            if (HealthUseCase.IsAlive(victim))
                return false;
            GameSignalsUseCase.RaiseCrushed(context, point, speed);

            SprayMarker.Begin();
            Vector3 under = GroundUnder(point);
            Spray(under, speed, tank.linearVelocity, tank.transform.forward, config, blood);
            if (CanStain(skin, blood, config))
                EnqueueStain(pending, ref pendingCount, tank.transform.InverseTransformPoint(point), point.y - under.y);
            SprayMarker.End();
            return true;
        }

        /// <summary>Whether a crush stains the tank: it has a built skin, blood to lay and splashes to lay it in.</summary>
        public static bool CanStain(VoxelizedModel skin, Color32[] blood, TankCrushConfig config) =>
            skin != null && skin.Bodies.Count > 0 && blood.Length > 0 && config.splashes > 0;

        /// <summary>Blood bursts from under the tracks in three fans: out to either side and back along the tracks (<see cref="SprayFans"/>).</summary>
        /// <param name="under">Where the fans start: just above the ground (<see cref="GroundUnder"/>).</param>
        public static void Spray(Vector3 under, float speed, Vector3 tankVelocity, Vector3 hullForward, TankCrushConfig config,
            Color32[] blood)
        {
            SprayFans(tankVelocity, hullForward, speed, config.slowSpray, config.fastSpray,
                out Vector3 travel, out Vector3 side, out float slow, out float fast);
            Vector3 inherit = tankVelocity * INHERIT;
            float size = config.blood.dropSize;
            int drops = config.dropsPerFan;
            float spread = config.spread;

            VoxelSpray.Burst(under, side + Vector3.up * SIDE_LIFT, drops, slow, fast, spread, blood, size, inherit);
            VoxelSpray.Burst(under, -side + Vector3.up * SIDE_LIFT, drops, slow, fast, spread, blood, size, inherit);
            VoxelSpray.Burst(under, -travel + Vector3.up * BACK_LIFT, drops, slow, fast, spread, blood, size, inherit);
        }

        /// <summary>
        /// The knocked-down bodies (KnockdownBehaviour.Down) the hull is over now: popped from under the tracks, at the
        /// tank's speed (the blood fans as in a crush), however slowly it rolls onto them.
        /// </summary>
        /// <param name="down">The bodies lying knocked down; a death may take one off it.</param>
        /// <returns>Bodies popped.</returns>
        public static int CrushTheDown(IGameContext context, List<KnockdownBehaviour> down, BoxCollider hull, Rigidbody tank, float minSpeed,
            TakeDamageArgs crush, Color32[] blood)
        {
            if (down.Count == 0)
                return 0;

            int popped = 0;
            Transform frame = hull.transform;
            Vector3 half = Vector3.Scale(hull.size, frame.lossyScale) * 0.5f;
            float speed = DownSpeed(tank.linearVelocity, minSpeed);
            for (int i = down.Count - 1; i >= 0; i--)
            {
                if (i >= down.Count)
                    continue;
                KnockdownBehaviour body = down[i];
                if (!IsUnderHull(frame, hull.center, half, body.Position) || !HealthUseCase.IsAlive(body.Entity))
                    continue;
                // Its voxel death reads this at once (GibRules.ReadHit, KillingHit.UnderHull): flesh and blood out low, from under the tracks.
                KillingHit.CrushingUnderHull = true;
                try
                {
                    if (KillUnderHull(context, body.Entity, crush, body.Position, speed, frame.TransformPoint(hull.center), frame.rotation,
                            half, tank.linearVelocity, blood))
                        popped++;
                }
                finally
                {
                    KillingHit.CrushingUnderHull = false;
                }
            }

            return popped;
        }

        /// <summary>
        /// A knocked-down body popped under the hull: it dies (its voxel flesh stays out of sight, KillingHit.UnderHull), and
        /// its blood and bits burst out from under the belly to every side as hard as an HE shell's hit (VoxelSpray.UnderHull):
        /// from the footprint's edge, flat, so nothing comes up through the hull or lands on it. Only the tracks take blood.
        /// </summary>
        /// <returns>Whether the body died.</returns>
        public static bool KillUnderHull(IGameContext context, IEntity victim, TakeDamageArgs crush, Vector3 point, float speed, Vector3 hullCenter,
            Quaternion hullRotation, Vector3 half, Vector3 tankVelocity, Color32[] blood)
        {
            KillMarker.Begin();
            DamageUseCase.TakeDamage(victim, crush);
            KillMarker.End();
            if (HealthUseCase.IsAlive(victim))
                return false;
            GameSignalsUseCase.RaiseCrushed(context, point, speed);

            SprayMarker.Begin();
            Vector3 under = GroundUnder(point);
            VoxelSpray.UnderHull(point, hullCenter, hullRotation, half, under.y - 0.1f, VoxelSpray.UNDER_HULL_DROPS, VoxelSpray.UNDER_HULL_BITS,
                VoxelSpray.UNDER_HULL_SPEED, blood, blood, VoxelSpray.UNDER_HULL_DROP_SIZE, VoxelSpray.UNDER_HULL_BIT_SIZE,
                tankVelocity * INHERIT);
            TankBloodStains.Squash(point, 0.6f);
            SprayMarker.End();
            return true;
        }

        /// <summary>The speed a knocked-down body is popped at: the tank's along the ground, at least <paramref name="minSpeed"/>.</summary>
        public static float DownSpeed(Vector3 velocity, float minSpeed) =>
            Mathf.Max(minSpeed, Vector3.ProjectOnPlane(velocity, Vector3.up).magnitude);

        /// <summary>
        /// Whether <paramref name="position"/> lies under the hull: inside its footprint by <see cref="COVERED"/>,
        /// below its top and no further than a metre past the swept band under it.
        /// </summary>
        /// <param name="frame">The hull collider's transform.</param>
        /// <param name="hullCenter">The hull collider's local centre.</param>
        /// <param name="half">The hull box's half size in the world.</param>
        public static bool IsUnderHull(Transform frame, Vector3 hullCenter, Vector3 half, Vector3 position)
        {
            Vector3 local = frame.InverseTransformPoint(position) - hullCenter;
            local = Vector3.Scale(local, frame.lossyScale);
            return Mathf.Abs(local.x) < half.x - COVERED && Mathf.Abs(local.z) < half.z - COVERED &&
                   local.y < half.y && local.y > -half.y - BELOW - 1f;
        }

        /// <summary>Just above the ground under the contact, where the fans start; the contact itself if no ground is found.</summary>
        public static Vector3 GroundUnder(Vector3 contact)
        {
            if (PhysicsQueryUseCase.TryGetGroundBelow(contact, 0.5f, GROUND_PROBE, 1 << PhysicsLayers.Ground, out RaycastHit ground))
                return ground.point + Vector3.up * 0.1f;
            return contact;
        }

        /// <summary>
        /// The blood fans of a crush: <paramref name="travel"/> the way the tank goes along the ground (its forward
        /// when it barely moves), <paramref name="side"/> across it, and the fans' slowest and fastest drops, faster
        /// the faster the tank went.
        /// </summary>
        public static void SprayFans(Vector3 velocity, Vector3 hullForward, float speed, float slowSpray, float fastSpray,
            out Vector3 travel, out Vector3 side, out float slow, out float fast)
        {
            travel = Vector3.ProjectOnPlane(velocity, Vector3.up);
            if (travel.sqrMagnitude < 0.01f)
                travel = Vector3.ProjectOnPlane(hullForward, Vector3.up);
            travel.Normalize();
            side = Vector3.Cross(Vector3.up, travel);

            fast = Mathf.Lerp(slowSpray, fastSpray, Mathf.Clamp01(speed / FULL_SPEED));
            slow = fast * 0.6f;
        }

        /// <summary>Once the skin is built: every part reserves room for its stains, so the first crush allocates nothing.</summary>
        public static void ReserveStains(IReadOnlyList<VoxelBody> parts)
        {
            for (int i = 0; i < parts.Count; i++)
                if (parts[i] != null)
                    parts[i].ReserveStains();
        }

        /// <summary>
        /// Queues a crush's stain. A pile-up of crushes: past <see cref="PENDING_STAINS"/> the oldest stain gives way
        /// to the newest.
        /// </summary>
        /// <remarks>
        /// A splash costs about 0.15 ms (finding a spot of skin and laying voxels on it), so the
        /// <see cref="TankCrushConfig.splashes"/> of one crush, done at once, took 16–18 ms of the crush
        /// frame. They are queued instead and laid <see cref="STAINS_PER_STEP"/> a physics step
        /// (<see cref="StainStep"/>): the stain spreads over a fifth of a second. The burst is kept in the
        /// tank's own frame, so the blood lands where the body burst even as the tank drives on.
        /// </remarks>
        public static void EnqueueStain(PendingStain[] pending, ref int count, Vector3 localBurst, float height)
        {
            if (count == pending.Length)
            {
                System.Array.Copy(pending, 1, pending, 0, pending.Length - 1);
                count--;
            }

            pending[count++] = new PendingStain
            {
                LocalBurst = localBurst,
                Height = height,
                Next = 0
            };
        }

        /// <summary>Lays up to <see cref="STAINS_PER_STEP"/> queued splashes, oldest stain first.</summary>
        /// <param name="tank">The tank's transform: the bursts are kept in its frame.</param>
        /// <param name="parts">Buffer for <see cref="Splash"/>.</param>
        /// <param name="sizes">Buffer for <see cref="Splash"/>.</param>
        public static void StainStep(PendingStain[] pending, ref int count, Transform tank, IReadOnlyList<VoxelBody> skin,
            TankCrushConfig config, Color32[] blood, List<VoxelBody> parts, List<float> sizes)
        {
            int budget = STAINS_PER_STEP;
            while (budget > 0 && count > 0)
            {
                PendingStain stain = pending[0];
                Vector3 burst = tank.TransformPoint(stain.LocalBurst);
                int splashes = Mathf.Min(budget, config.splashes - stain.Next);
                Splash(skin, burst, burst.y - stain.Height, stain.Next, splashes, config, blood, parts, sizes);
                budget -= splashes;
                stain.Next += splashes;

                if (stain.Next < config.splashes)
                {
                    pending[0] = stain;
                    continue;
                }

                System.Array.Copy(pending, 1, pending, 0, count - 1);
                count--;
            }
        }

        /// <summary>
        /// Splashes <paramref name="first"/>..<paramref name="first"/>+<paramref name="count"/> of a burst.
        /// Blood from the burst body splashed onto the skin the way VoxelTrackRuts splashes mud:
        /// wet voxels laid on, the plate stained — on the side of the tank the body burst against,
        /// nowhere else. A spot of skin takes blood only if it faces the burst, thickest right at
        /// it and none past <see cref="TankCrushConfig.splashReach"/>, thinner high up. Parts in
        /// reach take splashes by their size (the 2/3 power of their voxels, about their surface),
        /// so a thin gun over the burst takes as much as its size says, not one part's share; and a
        /// splash sticks to the face it hits, not round the far side of a thin part.
        /// </summary>
        public static void Splash(IReadOnlyList<VoxelBody> skin, Vector3 burst, float groundY, int first, int count,
            TankCrushConfig config, Color32[] blood, List<VoxelBody> parts, List<float> sizes)
        {
            float reach = Mathf.Max(0.1f, config.splashReach);
            float total = CollectParts(skin, burst, reach, parts, sizes);
            if (parts.Count == 0)
                return;

            for (int i = first; i < first + count; i++)
            {
                for (int t = 0; t < STAIN_TRIES; t++)
                {
                    VoxelBody part = parts[PickIndex(sizes, Random.value * total)];
                    if (!part.TryGetSurfacePoint(2f, out Vector3 at, out Vector3 normal))
                        continue;

                    if (!TryGetStainChance(at, normal, burst, groundY, reach, config.thickBelow, out float keep))
                        continue;
                    if (Random.value > keep)
                        continue;

                    // The splash's middle stands off the face, so it covers this side only.
                    Vector3 middle = at + normal * (config.stainRadius * 0.6f);
                    Color32 colour = blood[i % blood.Length];
                    part.Deposit(middle, config.stainRadius, colour, config.stainFill);
                    part.Paint(middle, config.stainRadius * 1.4f, colour, 0.35f);
                    break;
                }
            }

            parts.Clear();
            sizes.Clear();
        }

        /// <summary>
        /// The skin's parts within <paramref name="reach"/> of the burst into <paramref name="parts"/>, with the
        /// running sum of their sizes (the 2/3 power of their voxels) into <paramref name="sizes"/>; returns the sum.
        /// </summary>
        public static float CollectParts(IReadOnlyList<VoxelBody> skin, Vector3 burst, float reach, List<VoxelBody> parts,
            List<float> sizes)
        {
            parts.Clear();
            sizes.Clear();
            float total = 0f;
            // Indexed: a foreach over the IReadOnlyList would box its enumerator.
            for (int b = 0; b < skin.Count; b++)
            {
                VoxelBody part = skin[b];
                if (part == null || !part.IsCreated || part.SolidCount == 0 ||
                    part.WorldBounds.SqrDistance(burst) > reach * reach)
                    continue;
                total += Mathf.Pow(part.SolidCount, 2f / 3f);
                parts.Add(part);
                sizes.Add(total);
            }

            return total;
        }

        /// <summary>The index of the part whose stretch of the running sum of sizes holds <paramref name="value"/>.</summary>
        public static int PickIndex(List<float> sizes, float value)
        {
            for (int i = 0; i < sizes.Count; i++)
                if (value < sizes[i])
                    return i;
            return sizes.Count - 1;
        }

        /// <summary>
        /// The chance (at most 1; zero or less means never) that a splash of the burst at
        /// <paramref name="burst"/> sticks to a spot of skin at <paramref name="at"/> facing
        /// <paramref name="normal"/>. False, with no chance at all, past <paramref name="reach"/>.
        /// </summary>
        public static bool TryGetStainChance(Vector3 at, Vector3 normal, Vector3 burst, float groundY, float reach,
            float thickBelow, out float chance)
        {
            chance = 0f;
            Vector3 toBurst = burst - at;
            float distance = toBurst.magnitude;
            if (distance >= reach)
                return false;

            // A face turned away from the burst stays clean; a part one voxel thin (no normal) and a
            // spot at the burst itself take it from any side.
            float facing = normal == Vector3.zero || distance < 0.2f
                ? 1f
                : Vector3.Dot(normal, toBurst / distance);
            // Falling off steeply: a face looking straight at the burst from the far side of the nose
            // must not outdo the near side, which meets it at a slant.
            float near = 1f - distance / reach;
            chance = near * near * facing * Thin(at.y - groundY, thickBelow);
            return true;
        }

        /// <summary>Share of splashes kept at a height: all below <paramref name="thick"/>, (thick / value)² above it.</summary>
        public static float Thin(float value, float thick)
        {
            thick = Mathf.Max(0.01f, thick);
            return value <= thick ? 1f : thick * thick / (value * value);
        }
    }
}
