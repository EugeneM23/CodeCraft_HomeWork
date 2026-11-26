using UnityEngine;

namespace Game
{
    /// <summary>
    /// What every pooled voxel effect does the same way (blood, exhaust, track clumps, muzzle smoke and fire, sparks, hot
    /// points): which slot of a fixed pool a new cube takes, a random direction in a cone, a surface's normal and the
    /// ricochet off it, how a spark falls and is drawn, and a ring of flash lights — which one a new flash takes, how they
    /// age and fade. Stateless: pools, counts and rings belong to the effect and come in by ref.
    /// </summary>
    public static class VfxUseCase
    {
        /// <summary>How fast (m/s²) sparks fall: a touch over real gravity, they read as heavy and hot.</summary>
        public const float SPARK_GRAVITY = 14f;

        /// <summary>
        /// A ring of flash lights: each burns from its <see cref="Peak"/> for its <see cref="Life"/>, and a new flash takes
        /// the <see cref="Next"/> one, so under constant fire the oldest is reused and no more than the ring burn at once.
        /// The lights are the effect's own objects; the arrays are made once (<see cref="NewFlashRing"/>).
        /// </summary>
        public struct FlashRing
        {
            public Light[] Lights;
            public float[] Age;
            public float[] Life;
            public float[] Peak;
            public int Next;
        }

        /// <summary>
        /// The slot a new particle takes in a pool of <paramref name="capacity"/>: the next free one, or a random old one
        /// when the pool is full.
        /// </summary>
        public static int TakeSlot(ref int count, int capacity) => count < capacity ? count++ : Random.Range(0, capacity);

        /// <summary>A random direction within <paramref name="spread"/> of an axis (one Random.insideUnitSphere).</summary>
        public static Vector3 Cone(Vector3 axis, float spread) => (axis.normalized + Random.insideUnitSphere * spread).normalized;

        /// <summary>A surface's normal, straight up when there is none.</summary>
        public static Vector3 SurfaceNormal(Vector3 normal) => normal.sqrMagnitude > 1e-6f ? normal.normalized : Vector3.up;

        /// <summary>
        /// The surface's normal and the ricochet off it for a hit struck along <paramref name="direction"/> (either may be
        /// zero: straight up, straight back).
        /// </summary>
        public static void Ricochet(Vector3 normal, Vector3 direction, out Vector3 n, out Vector3 bounce)
        {
            n = SurfaceNormal(normal);
            Vector3 d = direction.sqrMagnitude > 1e-6f ? direction.normalized : -n;
            bounce = Vector3.Reflect(d, n);
        }

        /// <summary>A spark's frame in the air: its velocity keeps <paramref name="damp"/>, it falls, and moves on.</summary>
        public static void Fall(ref Vector3 position, ref Vector3 velocity, float damp, float gravity, float deltaTime)
        {
            Vector3 v = velocity * damp;
            v.y -= gravity * deltaTime;
            velocity = v;
            position += v * deltaTime;
        }

        /// <summary>A flash fading from <paramref name="peak"/> to nothing over <paramref name="life"/>, quadratically.</summary>
        public static float FadeQuadratic(float peak, float age, float life)
        {
            float f = 1f - Mathf.Clamp01(age / life);
            return peak * f * f;
        }

        /// <summary>
        /// A spark drawn at <paramref name="t"/> of its life: stretched along its flight by <paramref name="stretch"/> per
        /// m/s (a streak, not a dot), thinning, white-hot to yellow to orange-red, <paramref name="brightness"/> times
        /// bright at birth (enough to bloom) and 3 at the end.
        /// </summary>
        public static void Streak(Vector3 position, Vector3 velocity, float size, float t, float stretch, float brightness,
            out Matrix4x4 matrix, out Vector4 colour)
        {
            float speed = velocity.magnitude;
            float length = size + speed * stretch;
            Quaternion look = speed > 0.01f ? Quaternion.LookRotation(velocity / speed) : Quaternion.identity;
            float width = size * (1f - 0.5f * t);
            matrix = Matrix4x4.TRS(position, look, new Vector3(width, width, length));
            Color hot = Color.Lerp(new Color(1f, 0.95f, 0.75f), new Color(1f, 0.55f, 0.12f), Mathf.Clamp01(t * 1.6f));
            Color c = Color.Lerp(hot, new Color(0.9f, 0.18f, 0.04f), Mathf.Clamp01(t * 2f - 1f)) * Mathf.Lerp(brightness, 3f, t);
            colour = new Vector4(c.r, c.g, c.b, 1f);
        }

        /// <summary>A ring of <paramref name="count"/> flashes, all out (aged <paramref name="life"/>); its lights still to fill.</summary>
        public static FlashRing NewFlashRing(int count, float life)
        {
            var ring = new FlashRing
            {
                Lights = new Light[count], Age = new float[count], Life = new float[count], Peak = new float[count]
            };
            for (int i = 0; i < count; i++)
            {
                ring.Age[i] = life;
                ring.Life[i] = life;
            }
            return ring;
        }

        /// <summary>
        /// A new flash burning from <paramref name="peak"/> for <paramref name="life"/> s: the ring's next light, which the
        /// effect then places and lights. Returns its index.
        /// </summary>
        public static int TakeFlash(ref FlashRing ring, float life, float peak)
        {
            int i = ring.Next;
            ring.Age[i] = 0f;
            ring.Life[i] = life;
            ring.Peak[i] = peak;
            ring.Next = (ring.Next + 1) % ring.Lights.Length;
            return i;
        }

        /// <summary>Ages flash <paramref name="i"/> by <paramref name="deltaTime"/>; false (and untouched) once it is out.</summary>
        public static bool AgeFlash(in FlashRing ring, int i, float deltaTime)
        {
            if (ring.Age[i] >= ring.Life[i])
                return false;
            ring.Age[i] += deltaTime;
            return true;
        }

        /// <summary>The ring's frame for flashes that fade quadratically (<see cref="FadeQuadratic"/>), each off once out.</summary>
        public static void StepFadingFlashes(in FlashRing ring, float deltaTime)
        {
            for (int i = 0; i < ring.Lights.Length; i++)
            {
                if (!AgeFlash(ring, i, deltaTime))
                    continue;
                ring.Lights[i].intensity = FadeQuadratic(ring.Peak[i], ring.Age[i], ring.Life[i]);
                ring.Lights[i].enabled = ring.Age[i] < ring.Life[i];
            }
        }

        /// <summary>Lights of the ring burning now.</summary>
        public static int CountLit(in FlashRing ring)
        {
            int n = 0;
            for (int i = 0; i < ring.Lights.Length; i++)
                if (ring.Lights[i] != null && ring.Lights[i].enabled)
                    n++;
            return n;
        }
    }
}
