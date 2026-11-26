using UnityEngine;

namespace Game
{
    /// <summary>
    /// The rules of the voxel fire at a gun's muzzle (VoxelMuzzleFire): what a shot throws (the cannon's tongue, its
    /// muzzle brake's side jets and sparks; the machine gun's small tongue), and how flame and sparks fly, cool and are
    /// drawn. The pool's slots, the flash's fade and the spark's streak are VfxUseCase. Stateless: the arrays belong to the component.
    /// </summary>
    public static class VoxelMuzzleFireUseCase
    {
        /// <summary>Cubes of each kind a cannon shot throws.</summary>
        public const int CANNON_FLAMES = 44;
        public const int BRAKE_FLAMES = 16;
        public const int CANNON_SPARKS = 26;

        public const float GRAVITY = 14f;

        /// <summary>Drag (1/s): flame brakes hard, sparks keep going.</summary>
        public const float FLAME_DRAG = 9f;
        public const float SPARK_DRAG = 1.2f;

        public const byte FLAME = 0;
        public const byte SPARK = 1;

        public static readonly Color WhiteHot = new(1f, 0.92f, 0.62f);
        public static readonly Color Orange = new(1f, 0.45f, 0.08f);
        public static readonly Color Red = new(0.75f, 0.1f, 0.02f);
        public static readonly Color Dark = new(0.12f, 0.06f, 0.05f);

        /// <summary>One cube a shot throws: its velocity (the gun's own included), life and size.</summary>
        public struct Puff
        {
            public Vector3 Velocity;
            public float Life;
            public float Size;
        }

        /// <summary>A random direction within <paramref name="spread"/> of an axis.</summary>
        public static Vector3 Cone(Vector3 axis, float spread) => (axis.normalized + Random.insideUnitSphere * spread).normalized;

        private static Puff Make(Vector3 axis, float spread, float minSpeed, float maxSpeed, Vector3 carry, float minLife,
            float maxLife, float minSize, float maxSize)
        {
            Vector3 velocity = Cone(axis, spread) * Random.Range(minSpeed, maxSpeed);
            float life = Random.Range(minLife, maxLife);
            float size = Random.Range(minSize, maxSize);
            return new Puff { Velocity = velocity + carry, Life = life, Size = size };
        }

        /// <summary>The cannon's main tongue: a cone out along the barrel, the core fastest.</summary>
        public static Puff CannonFlame(Vector3 forward, Vector3 carry) => Make(forward, 0.28f, 7f, 22f, carry, 0.15f, 0.3f, 0.09f, 0.2f);

        /// <summary>The muzzle brake's <paramref name="k"/>-th puff: two short jets out sideways, a little forward.</summary>
        public static Puff BrakeFlame(int k, Vector3 forward, Vector3 right, Vector3 carry)
        {
            Vector3 side = (k & 1) == 0 ? right : -right;
            return Make(side * 0.9f + forward * 0.45f, 0.3f, 4f, 9f, carry, 0.12f, 0.22f, 0.08f, 0.15f);
        }

        public static Puff CannonSpark(Vector3 forward, Vector3 carry) => Make(forward, 0.4f, 14f, 32f, carry, 0.25f, 0.6f, 0.025f, 0.045f);

        /// <summary>A machine-gun round's flames (5–8) and sparks (2–4).</summary>
        public static int MachineGunFlames() => Random.Range(5, 9);

        public static int MachineGunSparks() => Random.Range(2, 5);

        public static Puff MachineGunFlame(Vector3 forward, Vector3 carry) => Make(forward, 0.18f, 4f, 10f, carry, 0.07f, 0.13f, 0.07f, 0.12f);

        public static Puff MachineGunSpark(Vector3 forward, Vector3 carry) => Make(forward, 0.35f, 10f, 22f, carry, 0.12f, 0.3f, 0.015f, 0.025f);

        /// <summary>
        /// Colour of a flame cube at <paramref name="t"/> (0 just out, 1 gone): white-yellow, orange, red, dark.
        /// The alpha is how bright it glows (0..1).
        /// </summary>
        public static Color FlameColor(float t)
        {
            t = Mathf.Clamp01(t);
            Color c = t < 0.25f ? Color.Lerp(WhiteHot, Orange, t / 0.25f)
                : t < 0.6f ? Color.Lerp(Orange, Red, (t - 0.25f) / 0.35f)
                : Color.Lerp(Red, Dark, (t - 0.6f) / 0.4f);
            c.a = 1f - t * t;
            return c;
        }

        /// <summary>Velocity kept a frame: flame brakes hard in the air, sparks keep going.</summary>
        public static float FlameDamp(float deltaTime) => SpringUseCase.Decay(deltaTime, FLAME_DRAG);

        public static float SparkDamp(float deltaTime) => SpringUseCase.Decay(deltaTime, SPARK_DRAG);

        /// <summary>
        /// A flame cube's frame at <paramref name="t"/> of its life: it brakes, lifts a little, swells a moment as it
        /// leaves the muzzle, then shrinks away as it cools; its pose and glowing colour.
        /// </summary>
        public static void StepFlame(ref Vector3 position, ref Vector3 velocity, float size, float t, float damp, float deltaTime,
            out Matrix4x4 matrix, out Vector4 colour)
        {
            Vector3 v = velocity * damp;
            v.y += 2f * deltaTime;
            velocity = v;
            position += v * deltaTime;
            Color c = FlameColor(t);
            float scale = size * (t < 0.2f ? Mathf.Lerp(0.6f, 1.2f, t / 0.2f) : Mathf.Lerp(1.2f, 0.2f, (t - 0.2f) / 0.8f));
            float glow = Mathf.Lerp(0.3f, 4.5f, c.a);
            matrix = Matrix4x4.TRS(position, Quaternion.identity, new Vector3(scale, scale, scale));
            colour = new Vector4(c.r * glow, c.g * glow, c.b * glow, Mathf.Clamp01(c.a * 1.5f));
        }

        /// <summary>
        /// A spark's frame at <paramref name="t"/> of its life: it keeps going and falls, drawn as a streak along its
        /// flight that thins and cools from white to red.
        /// </summary>
        public static void StepSpark(ref Vector3 position, ref Vector3 velocity, float size, float t, float damp, float deltaTime,
            out Matrix4x4 matrix, out Vector4 colour)
        {
            Vector3 v = velocity * damp;
            v.y -= GRAVITY * deltaTime;
            velocity = v;
            position += v * deltaTime;
            VfxUseCase.Streak(position, v, size, t, 0.014f, 10f, out matrix, out colour);
        }
    }
}
