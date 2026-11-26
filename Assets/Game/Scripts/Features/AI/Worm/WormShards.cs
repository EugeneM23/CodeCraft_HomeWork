using System.Collections;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Prototype (the user, after a photo of an earthquake-broken road): the worm's rift breaks the ground into flat,
    /// angular slabs. Along the rift they heave up, the edge at the rift lifted and the far edge still in the ground,
    /// one side of the rift higher than the other (a step).
    /// The pieces pop up as the rift passes and sink away after a while, so they do not pile up.
    /// Their shapes and moves are <see cref="WormShardsUseCase"/>'s; here they are built and moved over time.
    /// </summary>
    public sealed class WormShards : MonoBehaviour
    {
        private const float LIFE = 20f;             // s a slab stays before it sinks
        private const float SINK = 3f;
        private const float POP = 0.12f;            // s it takes to heave up

        private static WormShards s_root;
        private static Material[] s_slabs;
        private static readonly RaycastHit[] s_hits = new RaycastHit[16];

        /// <summary>
        /// A slab heaved up beside the rift at <paramref name="at"/>, which runs along <paramref name="along"/>, on
        /// <paramref name="side"/> (+1 right, −1 left), sized by <paramref name="scale"/>.
        /// </summary>
        public static void Heave(Vector3 at, Vector3 along, float side, float scale = 1f)
        {
            if (WormGroundUseCase.IsCovered(at, s_hits))
                return; // under a house: the crack runs on beneath it, nothing heaves up
            Root().StartCoroutine(s_root.Slab(at, along, side, scale));
        }

        private static WormShards Root()
        {
            if (s_root != null)
                return s_root;
            s_root = new GameObject("[WormShards]").AddComponent<WormShards>();
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Material Make(Color c) => lit != null ? new Material(lit) { color = c } : new Material(Shader.Find("Standard")) { color = c };
            s_slabs = new[]
            {
                Make(new Color(0.30f, 0.29f, 0.28f)), // asphalt
                Make(new Color(0.36f, 0.34f, 0.31f)),
                Make(new Color(0.33f, 0.27f, 0.21f)), // packed earth
                Make(new Color(0.26f, 0.25f, 0.25f))
            };
            return s_root;
        }

        private IEnumerator Slab(Vector3 at, Vector3 along, float side, float scale)
        {
            // Flat and angular, hinged on its far edge in the ground; the near edge, at the rift, lifts.
            WormSlab plan = WormShardsUseCase.PlanSlab(at, along, side, scale);

            // Our own ground (the user): built of its voxels, coloured as it lay there flat.
            Transform slab = VoxelChunkMesh.SlabBody(WormShardsUseCase.SlabSize(plan), plan.FlatCentre, plan.Flat, transform);
            // A corner knocked off now and then: a second, smaller piece standing on the first.
            if (WormShardsUseCase.RollChip())
            {
                Transform chip = VoxelChunkMesh.SlabBody(WormShardsUseCase.ChipSize(plan), plan.FlatCentre, plan.Flat, transform);
                WormShardsUseCase.ChipPose(plan, at, side, out Vector3 chipAt, out Quaternion chipTurn);
                StartCoroutine(Sink(chip, chipAt, chipTurn));
            }

            for (float t = 0f; t < POP; t += Time.deltaTime)
            {
                Place(slab, plan.Hinge, WormShardsUseCase.PopRotation(plan, t / POP), plan.Width, side);
                yield return null;
            }
            Place(slab, plan.Hinge, plan.Lifted, plan.Width, side);
            yield return Sink(slab, slab.position, slab.rotation);
        }

        // The slab's far edge sits on the hinge; it swings up about it.
        private static void Place(Transform slab, Vector3 hinge, Quaternion rotation, float width, float side)
        {
            slab.SetPositionAndRotation(WormShardsUseCase.HingedCentre(hinge, rotation, width, side), rotation);
        }

        private IEnumerator Sink(Transform piece, Vector3 position, Quaternion rotation)
        {
            piece.SetPositionAndRotation(position, rotation);
            yield return new WaitForSeconds(LIFE);
            for (float t = 0f; t < SINK; t += Time.deltaTime)
            {
                if (piece == null)
                    yield break;
                piece.position = WormShardsUseCase.SinkPosition(position, t / SINK);
                yield return null;
            }
            if (piece != null)
                Destroy(piece.gameObject);
        }

        // ---- The burst (the user: epic, the ground left sticking up) ----

        private const float ERUPT_LIFE = 40f;       // s the crater's lip stays

        /// <summary>
        /// The ground torn open round a hole of <paramref name="radius"/>: a ring of big slabs heaved up steeply, their
        /// inner edges up and the outer ones still in the ground; boulders of earth in and round the hole; chunks thrown
        /// up that come down about it. <paramref name="scale"/> 1 — the worm coming out. <paramref name="inward"/> — the
        /// lip caves in (the dive): its slabs lean down into the hole instead of up out of it.
        /// </summary>
        public static void Erupt(Vector3 at, float radius, float scale = 1f, bool inward = false)
        {
            WormShards root = Root();
            int slabs = WormShardsUseCase.LipSlabCount(scale);
            float a0 = WormShardsUseCase.RollRingStart();
            for (int i = 0; i < slabs; i++)
            {
                Vector3 outward = WormShardsUseCase.LipOutward(a0, i, slabs);
                root.StartCoroutine(root.LipSlab(at, outward, radius, scale, inward));
            }

            int rocks = WormShardsUseCase.BoulderCount(scale);
            for (int i = 0; i < rocks; i++)
            {
                Vector3 p = WormShardsUseCase.BoulderSpot(at, radius);
                root.StartCoroutine(root.Boulder(p, WormShardsUseCase.BoulderSize(scale), false));
            }

            int thrown = WormShardsUseCase.ThrownCount(scale);
            for (int i = 0; i < thrown; i++)
                root.StartCoroutine(root.Boulder(at, WormShardsUseCase.ThrownSize(scale), true));
        }

        // A slab of the crater's lip: hinged on its outer edge, its inner edge thrown up steeply over the hole.
        private IEnumerator LipSlab(Vector3 at, Vector3 outward, float radius, float scale, bool inward)
        {
            if (!WormShardsUseCase.TryPlanLip(at, outward, radius, scale, s_hits, out float length, out float width,
                    out float tilt, out Vector3 hingePoint))
                yield break; // a house stands there: no slab heaves up into it

            // Facing in: its length runs from the hinge towards the hole; it swings up about its right axis.
            Quaternion flat = WormShardsUseCase.LipFlat(outward);
            // Our own ground, coloured as it lay flat there before the burst.
            Transform slab = VoxelChunkMesh.SlabBody(WormShardsUseCase.LipSize(width, length, scale),
                WormShardsUseCase.LipCentre(hingePoint, flat, length), flat, transform);
            // Out of the ground (the burst) the inner edge is thrown up; caving in (the dive, the user) it drops into the hole.
            Quaternion up = WormShardsUseCase.LipRaised(flat, tilt, inward);
            const float pop = 0.18f;
            for (float t = 0f; t < pop; t += Time.deltaTime)
            {
                // Overshooting a little before it settles.
                Quaternion r = WormShardsUseCase.LipSwing(flat, up, t / pop);
                slab.SetPositionAndRotation(WormShardsUseCase.LipCentre(hingePoint, r, length), r);
                yield return null;
            }
            slab.SetPositionAndRotation(WormShardsUseCase.LipCentre(hingePoint, up, length), up);
            yield return SinkAfter(slab, ERUPT_LIFE);
        }

        // A lump of earth: lying in the hole, or thrown up out of it to come down a few metres off.
        private IEnumerator Boulder(Vector3 at, float size, bool thrown)
        {
            Transform rock = VoxelChunkMesh.LumpBody(size, at, transform);
            rock.rotation = Random.rotation;

            if (!WormShardsUseCase.TryLandBoulder(at, size, thrown, s_hits, out Vector3 land))
            {
                Destroy(rock.gameObject); // it would land in a house
                yield break;
            }

            if (thrown)
            {
                WormShardsUseCase.RollThrow(out float flight, out float height, out Quaternion spin);
                for (float t = 0f; t < flight; t += Time.deltaTime)
                {
                    rock.position = WormShardsUseCase.ThrowArc(at, land, height, t / flight);
                    rock.rotation = WormShardsUseCase.Spin(rock.rotation, spin, Time.deltaTime);
                    yield return null;
                }
            }
            rock.position = land;
            yield return SinkAfter(rock, ERUPT_LIFE);
        }

        private IEnumerator SinkAfter(Transform piece, float life)
        {
            yield return new WaitForSeconds(life);
            Vector3 from = piece != null ? piece.position : default;
            for (float t = 0f; t < SINK && piece != null; t += Time.deltaTime)
            {
                piece.position = WormShardsUseCase.SinkAfterPosition(from, t, SINK);
                yield return null;
            }
            if (piece != null)
                Destroy(piece.gameObject);
        }
    }
}
