using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// A body cut into ragdolled pieces, ready to be thrown apart. Sits on the root of a gibs
    /// prefab such as Regax_Gibs, which RegaxGibsBuilder puts together.
    /// </summary>
    /// <remarks>
    /// Each piece is a skinned mesh with a skeleton of its own, cut from the body's model in
    /// Maya. Its bones keep the body's bone names, which is how <see cref="Burst"/> puts every
    /// piece where the matching part of the body stood. Both halves of the torso have a pelvis
    /// and a spine; they take the same pose from the one body bone of that name.
    ///
    /// The body does not always come apart along every cut. Each seam between two pieces holds
    /// with its own chance, so a burst throws a few clusters: sometimes the chest with both arms,
    /// sometimes one half of it with its arm and leg, now and then just a leg on its own.
    /// </remarks>
    public sealed class Gibs : MonoBehaviour
    {
        [SerializeField] private Piece[] _pieces;

        [Tooltip("Where two pieces meet. A seam that holds keeps them together in one cluster.")]
        [SerializeField] private Seam[] _seams;

        [Header("Burst")]
        [Tooltip("Speed (m/s) a cluster leaves at from the weakest hit.")]
        [SerializeField] private float _minSpeed = 1.5f;

        [Tooltip("Speed (m/s) a cluster leaves at from the strongest hit.")]
        [SerializeField] private float _maxSpeed = 4f;

        [Tooltip("Damage of a hit that throws at full speed; weaker hits scale down to the minimum.")]
        [SerializeField] private float _fullSpeedDamage = 100f;

        [Tooltip("Share of the speed added straight up, so pieces arc instead of skimming the floor.")]
        [SerializeField] private float _lift = 0.35f;

        [Tooltip("Random spin (rad/s) per axis, for a lone piece; bigger clusters turn slower.")]
        [SerializeField] private float _spin = 3f;

        [Tooltip("Each cluster's speed is scaled by a random factor within 1 ± this.")]
        [SerializeField] private float _speedJitter = 0.4f;

        [Tooltip("How far (share of the speed) a cluster's direction may stray from straight away.")]
        [SerializeField] private float _scatter = 0.4f;

        [Header("Blast (tank shell, rocket)")]
        [Tooltip("Speed (m/s) a cluster leaves at from the edge of a blast.")]
        [SerializeField] private float _blastMinSpeed = 2f;

        [Tooltip("Speed (m/s) a cluster leaves at from the centre of a blast.")]
        [SerializeField] private float _blastMaxSpeed = 4f;

        [SerializeField] private float _blastLift = 0.4f;
        [SerializeField] private float _blastSpin = 5f;

        [Header("Cleanup")]
        [SerializeField] private float _lifetime = 10f;
        [SerializeField] private float _sinkTime = 2f;
        [SerializeField] private float _sinkDepth = 1f;

        [System.Serializable]
        public sealed class Piece
        {
            public Transform root;
            public Rigidbody[] bodies;
        }

        /// <summary>
        /// Two pieces that meet, and the bodies on either side of the cut. When the seam holds,
        /// <see cref="bodyB"/> is jointed to <see cref="bodyA"/>.
        /// </summary>
        [System.Serializable]
        public sealed class Seam
        {
            public int pieceA;
            public int pieceB;
            public Rigidbody bodyA;
            public Rigidbody bodyB;

            [Tooltip("Welded rather than hinged: the two torso halves are one block of flesh.")]
            public bool rigid;

            [Range(0f, 1f)] public float holdChance = 0.35f;
        }

        public IReadOnlyList<Piece> Pieces => _pieces;

        private GibSpeeds Speeds => new()
        {
            minSpeed = _minSpeed, maxSpeed = _maxSpeed, fullSpeedDamage = _fullSpeedDamage, lift = _lift, spin = _spin,
            speedJitter = _speedJitter, scatter = _scatter, blastMinSpeed = _blastMinSpeed,
            blastMaxSpeed = _blastMaxSpeed, blastLift = _blastLift, blastSpin = _blastSpin
        };

        /// <summary>
        /// Takes the pose of <paramref name="skeleton"/>, decides which seams hold, and throws
        /// each resulting cluster away from <paramref name="origin"/>.
        /// </summary>
        /// <param name="skeleton">The body's animated hierarchy, holding bones by the same names.</param>
        /// <param name="origin">Where the killing hit came from; a piece right on top of it flies up.</param>
        /// <param name="damage">The killing hit's damage, after its falloff.</param>
        /// <param name="blast">
        /// Killed by an explosion. Its clusters get the blast's own kick, scaled by
        /// <paramref name="blastShare"/> (1 at the centre, less towards the edge) rather than by
        /// damage.
        /// </param>
        public void Burst(Transform skeleton, Vector3 origin, float damage, bool blast = false, float blastShare = 1f)
        {
            // Posed while switched off: the joints are made when the object comes on, and a joint
            // takes the pose it is made in as its rest. Posed while on, every joint would measure
            // its limits from the model's T-pose and yank the limbs back towards it.
            gameObject.SetActive(false);
            transform.SetPositionAndRotation(skeleton.position, skeleton.rotation);
            transform.localScale = skeleton.lossyScale;
            GibsUseCase.CopyPose(skeleton, _pieces);
            gameObject.SetActive(true);

            // After the pose and the switch-on, so the seam joints also rest in the death pose.
            var held = new List<int>();
            int[] cluster = GibsUseCase.RollSeams(_seams, _pieces.Length, () => Random.value, held);
            foreach (int i in held)
                GibsUseCase.JoinSeam(_seams[i]);

            GibsUseCase.Throw(_pieces, cluster, new KillingHit(origin, damage, blast, blastShare), Speeds);
            StartCoroutine(Cleanup());
        }

        private IEnumerator Cleanup()
        {
            // Game time: the pieces lie still and do not sink while the game is paused
            float lain = 0f;
            float last = GameTicks.Time;
            while (!TimerUseCase.Elapse(ref lain, GameTicks.Time - last, _lifetime))
            {
                last = GameTicks.Time;
                yield return null;
            }

            GibsUseCase.Freeze(_pieces);
            Vector3 start = transform.position;
            float sunk = 0f;
            last = GameTicks.Time;
            bool sank = _sinkTime <= 0f;
            while (!sank)
            {
                transform.position = start + GibsUseCase.SinkOffset(sunk, _sinkTime, _sinkDepth);
                yield return null;
                float now = GameTicks.Time;
                sank = TimerUseCase.Elapse(ref sunk, now - last, _sinkTime);
                last = now;
            }

            Destroy(gameObject);
        }
    }
}
