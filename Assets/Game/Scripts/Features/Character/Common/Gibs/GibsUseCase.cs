using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// A body cut into ragdolled pieces (<see cref="Gibs"/>, the Maya-cut gibs) coming apart: the pieces take the body's
    /// pose, the seams roll whether they hold (GibRules) and the ones that hold are jointed, each cluster is thrown away
    /// from the killing hit, and after a while the pieces freeze and sink. Everything comes in as parameters; the gibs
    /// object only holds its pieces and settings.
    /// </summary>
    public static class GibsUseCase
    {
        /// <summary>Three bodies make a lone limb: a cluster's weight for its spin is its bodies / this.</summary>
        private const float BODIES_PER_LIMB = 3f;

        /// <summary>
        /// Each piece's bones take the world pose of the body's bone of the same name (<paramref name="skeleton"/>'s
        /// hierarchy). Both torso halves have a pelvis and a spine; they take the pose of the one body bone so named.
        /// </summary>
        public static void CopyPose(Transform skeleton, IReadOnlyList<Gibs.Piece> pieces)
        {
            var bones = new Dictionary<string, Transform>();
            foreach (Transform bone in skeleton.GetComponentsInChildren<Transform>())
                bones.TryAdd(bone.name, bone);

            // Parents come before their children in this list, so setting the world pose top-down
            // leaves every bone exactly where its namesake is.
            foreach (Gibs.Piece piece in pieces)
            foreach (Transform bone in piece.root.GetComponentsInChildren<Transform>())
            {
                if (bones.TryGetValue(bone.name, out Transform source))
                    bone.SetPositionAndRotation(source.position, source.rotation);
            }
        }

        /// <summary>
        /// Rolls every seam (<paramref name="roll"/>: 0..1, held under its holdChance) and returns each piece's cluster id;
        /// <paramref name="held"/> gets the indices of the seams that held. At least two clusters always come out.
        /// </summary>
        public static int[] RollSeams(IReadOnlyList<Gibs.Seam> seams, int pieces, Func<float> roll, List<int> held)
        {
            int count = seams?.Count ?? 0;
            var links = new SeamLink[count];
            for (int i = 0; i < count; i++)
                links[i] = new SeamLink(seams[i].pieceA, seams[i].pieceB, seams[i].holdChance);
            return GibRules.RollClusters(pieces, links, roll, held);
        }

        /// <summary>Joints a seam that held: welded when rigid (the torso halves), else a limited character joint.</summary>
        public static void JoinSeam(Gibs.Seam seam)
        {
            if (seam.bodyA == null || seam.bodyB == null)
                return;

            if (seam.rigid)
            {
                FixedJoint weld = seam.bodyB.gameObject.AddComponent<FixedJoint>();
                weld.connectedBody = seam.bodyA;
                return;
            }

            CharacterJoint joint = seam.bodyB.gameObject.AddComponent<CharacterJoint>();
            joint.connectedBody = seam.bodyA;
            joint.axis = Vector3.right;
            joint.swingAxis = Vector3.forward;
            joint.lowTwistLimit = new SoftJointLimit { limit = -25f };
            joint.highTwistLimit = new SoftJointLimit { limit = 25f };
            joint.swing1Limit = new SoftJointLimit { limit = 35f };
            joint.swing2Limit = new SoftJointLimit { limit = 25f };
            joint.enableProjection = true;
        }

        /// <summary>The pieces of each cluster (<paramref name="cluster"/>: a cluster id per piece), by cluster id.</summary>
        public static Dictionary<int, List<int>> PiecesByCluster(int[] cluster)
        {
            var members = new Dictionary<int, List<int>>();
            for (int i = 0; i < cluster.Length; i++)
            {
                if (!members.TryGetValue(cluster[i], out List<int> pieces))
                    members[cluster[i]] = pieces = new List<int>();
                pieces.Add(i);
            }

            return members;
        }

        /// <summary>The middle of <paramref name="points"/> (zero for none).</summary>
        public static Vector3 Centre(IReadOnlyList<Vector3> points)
        {
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < points.Count; i++)
                sum += points[i];
            return sum / Mathf.Max(1, points.Count);
        }

        /// <summary>
        /// Every cluster is thrown away from the killing <paramref name="hit"/>: its bodies come loose (not kinematic) and
        /// all take the cluster's one velocity and spin (GibRules: speed by damage or blast, lift, scatter; a bigger cluster
        /// spins slower).
        /// </summary>
        public static void Throw(IReadOnlyList<Gibs.Piece> pieces, int[] cluster, in KillingHit hit, GibSpeeds speeds)
        {
            GibRules.Throw(speeds, hit, out float speed, out float lift, out float spinSpeed);
            var bodies = new List<Rigidbody>();
            var centres = new List<Vector3>();
            foreach (List<int> members in PiecesByCluster(cluster).Values)
            {
                bodies.Clear();
                foreach (int piece in members)
                    bodies.AddRange(pieces[piece].bodies);
                centres.Clear();
                foreach (Rigidbody body in bodies)
                    centres.Add(body.worldCenterOfMass);

                Vector3 velocity = GibRules.ClusterVelocity(Centre(centres), hit.Origin, speed, lift, speeds);
                Vector3 spin = GibRules.ClusterSpin(spinSpeed, bodies.Count / BODIES_PER_LIMB);
                foreach (Rigidbody body in bodies)
                {
                    body.isKinematic = false;
                    body.linearVelocity = velocity;
                    body.angularVelocity = spin;
                }
            }
        }

        /// <summary>The pieces freeze where they lie, with nothing to bump into: kinematic, colliders off.</summary>
        public static void Freeze(IReadOnlyList<Gibs.Piece> pieces)
        {
            foreach (Gibs.Piece piece in pieces)
            foreach (Rigidbody body in piece.bodies)
            {
                body.isKinematic = true;
                foreach (Collider collider in body.GetComponents<Collider>())
                    collider.enabled = false;
            }
        }

        /// <summary>
        /// How far down (a negative y offset) the frozen pieces are <paramref name="elapsed"/> s into sinking
        /// <paramref name="depth"/> m over <paramref name="sinkTime"/> s; all of it from then on.
        /// </summary>
        public static Vector3 SinkOffset(float elapsed, float sinkTime, float depth)
        {
            float share = sinkTime > 0f ? Mathf.Clamp01(elapsed / sinkTime) : 1f;
            return Vector3.down * (depth * share);
        }
    }
}
