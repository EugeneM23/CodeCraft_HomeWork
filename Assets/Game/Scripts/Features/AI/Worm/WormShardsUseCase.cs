using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The ground the worm breaks (the user, after a photo of an earthquake-broken road): how the slabs along its rift
    /// heave up, the ring of slabs round its hole, the lumps of earth in and round it, and how they sink away. The ray
    /// buffer is the caller's.
    /// </summary>
    public static class WormShardsUseCase
    {
        public const float THICK = 0.25f;     // m: two or three of the ground's voxels
        public const float HIGH_SIDE = 1f;         // the side of the rift that heaves higher (the step)

        // ---- Along the rift ----

        /// <summary>
        /// A slab beside the rift at <paramref name="at"/>, which runs along <paramref name="along"/>, on
        /// <paramref name="side"/> (+1 right, −1 left), sized by <paramref name="scale"/>.
        /// </summary>
        public static WormSlab PlanSlab(Vector3 at, Vector3 along, float side, float scale)
        {
            WormSlab slab;
            Vector3 dir = along.sqrMagnitude > 1e-4f ? along.normalized : Vector3.forward;
            slab.Across = Vector3.Cross(Vector3.up, dir) * side;
            bool high = side * HIGH_SIDE > 0f;

            // Flat and angular: longer along the rift than across, a little skewed off it.
            slab.Length = Random.Range(1f, 2.2f) * scale;
            slab.Width = Random.Range(0.7f, 1.4f) * scale;
            float skew = Random.Range(-25f, 25f);
            float tilt = Random.Range(high ? 18f : 8f, high ? 38f : 20f); // the rift's edge up, the far edge down

            // Hinged on its far edge, in the ground; the near edge, at the rift, lifts.
            slab.Flat = Quaternion.LookRotation(Quaternion.AngleAxis(skew, Vector3.up) * dir, Vector3.up);
            slab.Hinge = at + slab.Across * (slab.Width * 0.5f + 0.15f) + Vector3.down * (THICK * 0.5f);
            slab.FlatCentre = HingedCentre(slab.Hinge, slab.Flat, slab.Width, side);
            slab.Axis = slab.Flat * Vector3.forward;
            slab.Lifted = Quaternion.AngleAxis(tilt * -side, slab.Axis) * slab.Flat;
            return slab;
        }

        /// <summary>The slab's size, m (x across, y thick, z long).</summary>
        public static Vector3 SlabSize(WormSlab slab) => new(slab.Width, THICK, slab.Length);

        /// <summary>The slab's middle when it is turned <paramref name="rotation"/>: its far edge sits on the hinge.</summary>
        public static Vector3 HingedCentre(Vector3 hinge, Quaternion rotation, float width, float side) =>
            hinge + rotation * (Vector3.right * (-side * width * 0.5f));

        /// <summary>The slab heaving up, <paramref name="k"/> 0..1.</summary>
        public static Quaternion PopRotation(WormSlab slab, float k) => Quaternion.Slerp(slab.Flat, slab.Lifted, k);

        /// <summary>A corner knocked off now and then (three in ten).</summary>
        public static bool RollChip() => Random.value < 0.3f;

        /// <summary>The chip's size: a second, smaller piece of the slab.</summary>
        public static Vector3 ChipSize(WormSlab slab) => new(slab.Width * 0.4f, THICK, slab.Length * 0.35f);

        /// <summary>Where the chip stands on the slab and how it is turned.</summary>
        public static void ChipPose(WormSlab slab, Vector3 at, float side, out Vector3 position, out Quaternion rotation)
        {
            position = at + slab.Across * (slab.Width * 0.3f) + Vector3.up * 0.1f;
            rotation = Quaternion.AngleAxis(Random.Range(30f, 60f) * -side, slab.Axis) * slab.Flat *
                       Quaternion.Euler(0f, Random.Range(-40f, 40f), 0f);
        }

        /// <summary>A piece sinking 0.8 m into the ground, <paramref name="k"/> 0..1.</summary>
        public static Vector3 SinkPosition(Vector3 position, float k)
        {
            Vector3 down = position + Vector3.down * 0.8f;
            return Vector3.Lerp(position, down, k);
        }

        /// <summary>A piece of the crater sinking 1.5 m over <paramref name="duration"/> s, <paramref name="t"/> s in.</summary>
        public static Vector3 SinkAfterPosition(Vector3 from, float t, float duration) => from + Vector3.down * (t / duration * 1.5f);

        // ---- The burst (the user: epic, the ground left sticking up) ----

        /// <summary>How many slabs ring the hole: 8..12, fewer for a smaller <paramref name="scale"/>.</summary>
        public static int LipSlabCount(float scale) => Mathf.RoundToInt(Random.Range(8, 13) * Mathf.Lerp(0.6f, 1f, scale));

        /// <summary>Where round the ring its slabs start, degrees.</summary>
        public static float RollRingStart() => Random.value * 360f;

        /// <summary>Out from the hole to the <paramref name="i"/>-th of <paramref name="slabs"/> slabs of the ring, a little uneven.</summary>
        public static Vector3 LipOutward(float a0, int i, int slabs)
        {
            float a = a0 + i * 360f / slabs + Random.Range(-12f, 12f);
            return Quaternion.Euler(0f, a, 0f) * Vector3.forward;
        }

        /// <summary>
        /// A slab of the crater's lip out along <paramref name="outward"/>: its size, how steep it is thrown and its hinge
        /// on its outer edge, on the ground. False — a house stands there: no slab heaves up into it.
        /// </summary>
        public static bool TryPlanLip(Vector3 at, Vector3 outward, float radius, float scale, RaycastHit[] hits,
            out float length, out float width, out float tilt, out Vector3 hinge)
        {
            length = Random.Range(1.4f, 2.8f) * scale;   // across the ring
            width = Random.Range(1f, 1.8f) * scale;      // round it
            tilt = Random.Range(35f, 75f);
            hinge = at + outward * (radius + length * Random.Range(0.6f, 0.9f));
            if (WormGroundUseCase.TryGetGround(hinge, hits, out Vector3 g) && Mathf.Abs(g.y - at.y) < 1.5f)
                hinge = g;
            if (WormGroundUseCase.IsCovered(hinge, hits))
                return false; // a house stands there: no slab heaves up into it
            hinge += Vector3.down * 0.15f;
            return true;
        }

        /// <summary>The lip slab lying flat, facing in: its length runs from the hinge towards the hole.</summary>
        public static Quaternion LipFlat(Vector3 outward) =>
            Quaternion.LookRotation(-outward, Vector3.up) * Quaternion.Euler(0f, Random.Range(-15f, 15f), 0f);

        /// <summary>The lip slab's size, m: thicker than the rift's.</summary>
        public static Vector3 LipSize(float width, float length, float scale) => new(width, THICK * 1.6f * scale, length);

        /// <summary>The lip slab's middle when it is turned <paramref name="rotation"/> about its hinge.</summary>
        public static Vector3 LipCentre(Vector3 hinge, Quaternion rotation, float length) =>
            hinge + rotation * (Vector3.forward * (length * 0.5f));

        /// <summary>
        /// Out of the ground (the burst) the inner edge is thrown up by <paramref name="tilt"/>; caving in (the dive, the
        /// user) it drops into the hole.
        /// </summary>
        public static Quaternion LipRaised(Quaternion flat, float tilt, bool inward)
        {
            float lean = inward ? Random.Range(25f, 55f) : -tilt;
            return flat * Quaternion.Euler(lean, 0f, Random.Range(-10f, 10f));
        }

        /// <summary>The lip slab swinging up, <paramref name="k"/> 0..1: overshooting a little before it settles.</summary>
        public static Quaternion LipSwing(Quaternion flat, Quaternion up, float k) =>
            Quaternion.SlerpUnclamped(flat, up, 1f + 0.25f * Mathf.Sin(k * Mathf.PI) - (1f - k) * (1f - k));

        /// <summary>How many boulders lie in and round the hole.</summary>
        public static int BoulderCount(float scale) => Mathf.RoundToInt(Random.Range(6, 10) * scale);

        /// <summary>A boulder's spot in or round the hole.</summary>
        public static Vector3 BoulderSpot(Vector3 at, float radius) =>
            at + Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward * Random.Range(0f, radius * 1.1f);

        /// <summary>A boulder's size, m.</summary>
        public static float BoulderSize(float scale) => Random.Range(0.35f, 0.9f) * scale;

        /// <summary>How many chunks are thrown up out of the hole.</summary>
        public static int ThrownCount(float scale) => Mathf.RoundToInt(Random.Range(5, 9) * scale);

        /// <summary>A thrown chunk's size, m.</summary>
        public static float ThrownSize(float scale) => Random.Range(0.3f, 0.7f) * scale;

        /// <summary>
        /// Where a lump of earth comes to rest: where it lies, or (<paramref name="thrown"/>) 3..8 m off, on the ground.
        /// False — it would land in a house.
        /// </summary>
        public static bool TryLandBoulder(Vector3 at, float size, bool thrown, RaycastHit[] hits, out Vector3 land)
        {
            land = at;
            if (thrown)
                land = at + Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward * Random.Range(3f, 8f);
            if (WormGroundUseCase.TryGetGround(land, hits, out Vector3 g) && Mathf.Abs(g.y - at.y) < 3f)
                land = g;
            if (WormGroundUseCase.IsCovered(land, hits))
                return false; // it would land in a house
            land += Vector3.up * (size * 0.3f);
            return true;
        }

        /// <summary>A thrown chunk's flight: how long, how high and how fast it spins.</summary>
        public static void RollThrow(out float flight, out float height, out Quaternion spin)
        {
            flight = Random.Range(0.7f, 1.2f);
            height = Random.Range(4f, 9f);
            spin = Quaternion.Euler(Random.Range(-400f, 400f), Random.Range(-400f, 400f), 0f);
        }

        /// <summary>A thrown chunk's arc, <paramref name="k"/> 0..1: <paramref name="height"/> m up at the middle.</summary>
        public static Vector3 ThrowArc(Vector3 at, Vector3 land, float height, float k) =>
            Vector3.Lerp(at, land, k) + Vector3.up * (4f * height * k * (1f - k));

        /// <summary>The chunk's rotation spun on by <paramref name="spin"/> per second for <paramref name="deltaTime"/> s.</summary>
        public static Quaternion Spin(Quaternion rotation, Quaternion spin, float deltaTime) =>
            Quaternion.SlerpUnclamped(Quaternion.identity, spin, deltaTime) * rotation;
    }
}
