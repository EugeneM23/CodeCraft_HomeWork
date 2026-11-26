using Game.Horde;
using Game.Voxels;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Rules of the horde's blood and slime (<see cref="HordeGoreView"/> throws it): which spill a death gets and how many a
    /// frame, how big a torn body's chunks are and which way they fly, which way a run-over corpse's goo goes, how many
    /// acid splashes a frame. Allocates nothing.
    /// </summary>
    public static class HordeGoreUseCase
    {
        /// <summary>A death's goo has at least this many drops, whatever the options say.</summary>
        public const int GOO_MIN_DROPS = 48;

        /// <summary>The horde spills its own goo (the cockroaches: a pale yellowish goo, the user): its deaths splat.</summary>
        public static bool HasOwnGoo(Color[] palette) => palette != null && palette.Length > 0;

        /// <summary>Drops in a death's goo: the options' <paramref name="bloodDrops"/>, at least <see cref="GOO_MIN_DROPS"/>.</summary>
        public static int GooDrops(int bloodDrops) => Mathf.Max(bloodDrops, GOO_MIN_DROPS);

        /// <summary>The frame has thrown <paramref name="sprays"/> deaths' goo: one more fits in its <paramref name="budget"/>.</summary>
        public static bool HasSprayLeft(int sprays, int budget) => sprays < budget;

        /// <summary>
        /// What spills from a death: popped under the hull (not torn), blood from under the tracks; knocked down and left
        /// lying, nothing; a horde with its own goo, a splat; else goo now while the frame's budget lasts, past it later.
        /// </summary>
        public static HordeSpill PickSpill(bool torn, HordeDeathCause cause, bool ownGoo, int sprays, int budget)
        {
            if (!torn && cause == HordeDeathCause.Crushed)
            {
                // Popped under the hull (knocked down, then rolled onto): blood out from under the tracks, low and to
                // every side, the tracks bloodied; no corpse, no upward pop (that is a shell's).
                return HordeSpill.UnderHull;
            }

            if (cause == HordeDeathCause.Fell)
            {
                // Knocked down and left lying: it just stays there (a corpse), no burst.
                return HordeSpill.None;
            }

            if (ownGoo)
            {
                // Their own goo (the cockroaches, the user): a splat - a puddle with rays ending in drops.
                return HordeSpill.Splat;
            }

            return HasSprayLeft(sprays, budget) ? HordeSpill.Goo : HordeSpill.Queued;
        }

        /// <summary>Height of a torn body (its chunks are cut from it) of a kind drawn at <paramref name="renderScale"/>, the art at <paramref name="bodyScale"/>.</summary>
        public static float TornHeight(float renderScale, float bodyScale) =>
            HordeTargets.BODY_HEIGHT * 2f * renderScale * bodyScale;

        /// <summary>
        /// Which way a torn body's chunks fly from <paramref name="at"/> (flat; zero: they just drop): on the way the shell
        /// flew when it is known (<paramref name="shot"/>), else away from the tank (<paramref name="tank"/>, the player's
        /// vehicle's root; none: nowhere). <paramref name="push"/>: how hard the shell throws them («Мощный фугас»:
        /// <paramref name="power"/>, 1 without it), 0 when its way is not known.
        /// </summary>
        public static Vector3 TearThrow(Vector3 at, Vector3 shot, float power, Transform tank, out float push)
        {
            // On the way the shell flew when it is known (VoxelSpray.SHOT_PUSH), else away from the tank.
            Vector3 flat = new(shot.x, 0f, shot.z);
            bool along = flat.sqrMagnitude > 1e-4f;
            Vector3 away = along ? flat : tank != null ? at - tank.position : Vector3.zero;
            away.y = 0f;
            push = along ? VoxelSpray.SHOT_PUSH * power : 0f; // «Мощный фугас»: power 1 without it
            return away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.zero;
        }

        /// <summary>
        /// The goo of a corpse run over at <paramref name="squashed"/>: it comes from <paramref name="at"/>, just over it, and
        /// is thrown up and out to the side of the hull the corpse lay on (the returned direction).
        /// </summary>
        public static Vector3 SquashThrow(Vector3 squashed, in HordeSquash squash, out Vector3 at)
        {
            at = squashed + Vector3.up * 0.3f;
            Vector3 side = squash.Right * Mathf.Sign(Vector3.Dot(at - squash.Centre, squash.Right));
            return Vector3.up + side * 0.7f;
        }

        /// <summary>
        /// The bits from under the hull take the torso's skin of the art's torn skins (<paramref name="tornSkins"/>, by
        /// chunk), <paramref name="fallback"/> when it has none.
        /// </summary>
        public static Color32[] FleshOf(Color32[][] tornSkins, Color32[] fallback) =>
            tornSkins != null && tornSkins.Length > 1 && tornSkins[1] != null && tornSkins[1].Length > 0 ? tornSkins[1] : fallback;

        /// <summary>A shot that ended on the ground gets a small acid splash while the frame's <paramref name="budget"/> lasts (<paramref name="splashes"/> so far).</summary>
        public static bool SplashesAcid(HordeShotEventType type, int splashes, int budget) =>
            type == HordeShotEventType.HitGround && splashes < budget;

        /// <summary>
        /// The next queued death's goo to throw now (a burst of sixty spreads its goo over frames, but every death gets it): the
        /// ring's oldest (<paramref name="head"/>, <paramref name="count"/> of <paramref name="capacity"/>) while the frame's
        /// <paramref name="budget"/> lasts (<paramref name="sprays"/> so far); it leaves the ring.
        /// </summary>
        public static bool TryTakeQueued(ref int head, ref int count, int capacity, int sprays, int budget, out int slot)
        {
            if (count <= 0 || !HasSprayLeft(sprays, budget))
            {
                slot = -1;
                return false;
            }

            slot = head;
            head = (head + 1) % capacity;
            count--;
            return true;
        }

        /// <summary>The ring's slot for a death's goo put off to a later frame: after the last one; the oldest gives way when the ring is full.</summary>
        public static int QueueSlot(ref int head, ref int count, int capacity)
        {
            if (count == capacity)
            {
                head = (head + 1) % capacity;
                count--;
            }

            int slot = (head + count) % capacity;
            count++;
            return slot;
        }
    }
}
