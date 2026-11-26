using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// The Maya-cut gibs coming apart (GibsUseCase): the pose taken from the body's bones by name, the seams rolled and
    /// jointed, the clusters thrown as one, the pieces frozen and sunk.
    /// </summary>
    public sealed class GibsUseCaseTests
    {
        private readonly List<GameObject> _objects = new();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _objects)
                if (go != null)
                    Object.DestroyImmediate(go);
            _objects.Clear();
        }

        private GameObject Make(string name, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null)
                go.transform.SetParent(parent, false);
            else
                _objects.Add(go);
            return go;
        }

        private Gibs.Piece Piece(string bone, Vector3 at)
        {
            GameObject root = Make("Piece_" + bone);
            GameObject b = Make(bone, root.transform);
            b.AddComponent<BoxCollider>();
            var body = b.AddComponent<Rigidbody>();
            body.isKinematic = true;
            root.transform.position = at;
            return new Gibs.Piece { root = root.transform, bodies = new[] { body } };
        }

        [Test]
        public void CopyPose_EveryBoneTakesItsNamesakesWorldPose()
        {
            GameObject skeleton = Make("Skeleton");
            GameObject head = Make("Head", skeleton.transform);
            head.transform.position = new Vector3(1f, 2f, 3f);
            head.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            Gibs.Piece piece = Piece("Head", Vector3.zero);

            GibsUseCase.CopyPose(skeleton.transform, new[] { piece });

            Transform bone = piece.root.GetChild(0);
            Assert.That(Vector3.Distance(bone.position, head.transform.position), Is.LessThan(1e-4f));
            Assert.That(Quaternion.Angle(bone.rotation, head.transform.rotation), Is.LessThan(0.01f));
        }

        [Test]
        public void CopyPose_ABoneWithNoNamesakeStaysWhereItWas()
        {
            GameObject skeleton = Make("Skeleton");
            Gibs.Piece piece = Piece("Tail", new Vector3(5f, 0f, 0f));

            GibsUseCase.CopyPose(skeleton.transform, new[] { piece });

            Assert.That(piece.root.GetChild(0).position, Is.EqualTo(new Vector3(5f, 0f, 0f)));
        }

        [Test]
        public void RollSeams_NothingHolds_EveryPieceIsItsOwnCluster()
        {
            var seams = new[] { new Gibs.Seam { pieceA = 0, pieceB = 1, holdChance = 0.5f }, new Gibs.Seam { pieceA = 1, pieceB = 2, holdChance = 0.5f } };
            var held = new List<int>();

            int[] cluster = GibsUseCase.RollSeams(seams, 3, () => 0.99f, held);

            Assert.That(held, Is.Empty);
            Assert.That(new HashSet<int>(cluster), Has.Count.EqualTo(3));
        }

        [Test]
        public void RollSeams_EverythingWouldHold_StillComesApartInTwo()
        {
            var seams = new[] { new Gibs.Seam { pieceA = 0, pieceB = 1, holdChance = 1f }, new Gibs.Seam { pieceA = 1, pieceB = 2, holdChance = 1f } };
            var held = new List<int>();

            int[] cluster = GibsUseCase.RollSeams(seams, 3, () => 0f, held);

            Assert.That(held, Has.Count.EqualTo(1));
            Assert.That(new HashSet<int>(cluster), Has.Count.EqualTo(2));
        }

        [Test]
        public void RollSeams_NoSeams_EachPieceAlone()
        {
            int[] cluster = GibsUseCase.RollSeams(null, 2, () => 0f, new List<int>());

            Assert.That(cluster[0], Is.Not.EqualTo(cluster[1]));
        }

        [Test]
        public void JoinSeam_RigidSeamWelds_OtherHinges_MissingBodyDoesNothing()
        {
            Rigidbody a = Make("A").AddComponent<Rigidbody>();
            Rigidbody b = Make("B").AddComponent<Rigidbody>();
            Rigidbody c = Make("C").AddComponent<Rigidbody>();

            GibsUseCase.JoinSeam(new Gibs.Seam { bodyA = a, bodyB = b, rigid = true });
            GibsUseCase.JoinSeam(new Gibs.Seam { bodyA = a, bodyB = c });
            GibsUseCase.JoinSeam(new Gibs.Seam { bodyA = a, bodyB = null });

            Assert.That(b.GetComponent<FixedJoint>().connectedBody, Is.SameAs(a));
            Assert.That(c.GetComponent<CharacterJoint>().connectedBody, Is.SameAs(a));
            Assert.That(a.GetComponent<Joint>(), Is.Null);
        }

        [Test]
        public void PiecesByCluster_GroupsThePiecesOfEachCluster()
        {
            Dictionary<int, List<int>> members = GibsUseCase.PiecesByCluster(new[] { 4, 7, 4 });

            Assert.That(members, Has.Count.EqualTo(2));
            Assert.That(members[4], Is.EqualTo(new[] { 0, 2 }));
            Assert.That(members[7], Is.EqualTo(new[] { 1 }));
        }

        [Test]
        public void Centre_IsTheMean_ZeroForNone()
        {
            Assert.That(GibsUseCase.Centre(new[] { new Vector3(0f, 0f, 0f), new Vector3(2f, 4f, 0f) }), Is.EqualTo(new Vector3(1f, 2f, 0f)));
            Assert.That(GibsUseCase.Centre(new Vector3[0]), Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void Throw_EveryBodyComesLoose_AClusterMovesAsOne()
        {
            Gibs.Piece a = Piece("A", new Vector3(0f, 1f, 0f));
            Gibs.Piece b = Piece("B", new Vector3(0.2f, 1f, 0f));
            Gibs.Piece c = Piece("C", new Vector3(-3f, 1f, 0f));
            var hit = new KillingHit(new Vector3(0f, 1f, -5f), 100f, false, 0f);

            GibsUseCase.Throw(new[] { a, b, c }, new[] { 0, 0, 1 }, hit, new GibSpeeds());

            Assert.That(a.bodies[0].isKinematic || b.bodies[0].isKinematic || c.bodies[0].isKinematic, Is.False);
            Assert.That(a.bodies[0].linearVelocity, Is.EqualTo(b.bodies[0].linearVelocity));
            Assert.That(a.bodies[0].angularVelocity, Is.EqualTo(b.bodies[0].angularVelocity));
            Assert.That(a.bodies[0].linearVelocity.sqrMagnitude, Is.GreaterThan(0f));
        }

        [Test]
        public void Freeze_BodiesStop_AndTheirCollidersGoOff()
        {
            Gibs.Piece piece = Piece("A", Vector3.zero);
            piece.bodies[0].isKinematic = false;

            GibsUseCase.Freeze(new[] { piece });

            Assert.That(piece.bodies[0].isKinematic, Is.True);
            Assert.That(piece.bodies[0].GetComponent<Collider>().enabled, Is.False);
        }

        [Test]
        public void SinkOffset_GoesDownEvenly_AndStopsAtTheDepth()
        {
            Assert.That(GibsUseCase.SinkOffset(0f, 2f, 1f), Is.EqualTo(Vector3.zero));
            Assert.That(GibsUseCase.SinkOffset(1f, 2f, 1f).y, Is.EqualTo(-0.5f).Within(1e-5f));
            Assert.That(GibsUseCase.SinkOffset(5f, 2f, 1f).y, Is.EqualTo(-1f).Within(1e-5f));
            Assert.That(GibsUseCase.SinkOffset(0f, 0f, 1f).y, Is.EqualTo(-1f).Within(1e-5f));
        }
    }
}
