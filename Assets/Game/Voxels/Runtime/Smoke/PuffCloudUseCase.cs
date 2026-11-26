using Unity.Mathematics;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Game.Voxels
{
    /// <summary>
    /// A puff cloud of see-through cubes (the blood mist, the exhaust, the cannon's smoke): cubes puffed out of a point,
    /// braked by the air, drifting, swelling and thinning away. Two layers:
    /// <list type="bullet">
    /// <item>one cube at a time on plain values (<see cref="NewCube"/>, <see cref="StepCube"/>, <see cref="Edge"/>,
    /// <see cref="Alpha"/>, <see cref="Snap"/>, <see cref="CubeLook"/>): no managed types, the randomness comes in, so a
    /// Burst job can call them;</item>
    /// <item>the same over a <see cref="PuffCubes"/> buffer (<see cref="Puff"/>, <see cref="Step"/>, <see cref="Look"/>)
    /// for plain C# views.</item>
    /// </list>
    /// Stateless; the look comes in as <see cref="PuffLook"/>. In Game.Voxels so the smoke jobs here can call it.
    /// </summary>
    public static class PuffCloudUseCase
    {
        /// <summary>How much a puff leans on its way (the rest is all round).</summary>
        public const float AIM_SHARE = 0.6f;

        /// <summary>A cube's edge from 40 % of its full size swells to all of it over the first fifth of its life.</summary>
        private const float GROW_TIME = 0.2f;

        /// <summary>It shrinks by half over the last 40 % of its life, and thins from 35 % of it.</summary>
        private const float SHRINK_FROM = 0.6f;
        private const float FADE_FROM = 0.35f;

        // ---------- One cube on plain values ----------

        /// <summary>
        /// A new cube of a puff at <paramref name="at"/> leaning along <paramref name="aim"/> (normalized). The randomness
        /// comes in: <paramref name="inSphereA"/> and <paramref name="inSphereB"/> are points in the unit sphere (the
        /// heading's scatter, the start's), <paramref name="r"/> four numbers in 0..1 (speed, lift, life, size).
        /// </summary>
        public static void NewCube(Vector3 at, Vector3 aim, Vector3 inSphereA, Vector3 inSphereB, float4 r, in PuffLook look,
            out Vector3 position, out Vector3 velocity, out float life, out float size)
        {
            Vector3 heading = aim * AIM_SHARE + inSphereA;
            float length = heading.magnitude;
            heading = length > 1e-6f ? heading / length : aim;
            position = at + inSphereB * look.radius;
            velocity = heading * (look.speed * math.lerp(0.3f, 1f, r.x)) + Vector3.up * math.lerp(0f, 0.6f, r.y);
            life = look.life * math.lerp(0.6f, 1.15f, r.z);
            size = look.size * math.lerp(0.6f, 1.3f, r.w);
        }

        /// <summary>
        /// One cube <paramref name="deltaTime"/> on: aged, braked by the air (<c>drag</c>: eased to nothing with time
        /// constant 1 / drag), drifting by <c>settle</c>, moved. False once it is past its <paramref name="life"/>.
        /// </summary>
        public static bool StepCube(ref Vector3 position, ref Vector3 velocity, ref float age, float life, float deltaTime,
            in PuffLook look)
        {
            age += deltaTime;
            if (age >= life)
                return false;
            float damp = look.drag > 0f ? math.exp(-look.drag * deltaTime) : 1f;
            velocity = velocity * damp + new Vector3(0f, look.settle * deltaTime, 0f);
            position += velocity * deltaTime;
            return true;
        }

        /// <summary>A cube's edge at <paramref name="t"/> of its life (0..1) whose full edge is <paramref name="size"/>.</summary>
        public static float Edge(float t, float size)
        {
            float grow = math.smoothstep(0f, 1f, t / GROW_TIME);
            float shrink = 1f - 0.5f * math.smoothstep(0f, 1f, (t - SHRINK_FROM) / (1f - SHRINK_FROM));
            return math.lerp(0.4f, 1f, grow) * shrink * size;
        }

        /// <summary>A cube's opacity at <paramref name="t"/> of its life (0..1): full, then thinning to none.</summary>
        public static float Alpha(float t, float opacity) =>
            opacity * (1f - math.smoothstep(0f, 1f, (t - FADE_FROM) / (1f - FADE_FROM)));

        /// <summary><paramref name="p"/> snapped to a <paramref name="grid"/> (m; 0 or less: as it is), the voxel look.</summary>
        public static Vector3 Snap(Vector3 p, float grid) => grid > 0.001f
            ? new Vector3(math.round(p.x / grid) * grid, math.round(p.y / grid) * grid, math.round(p.z / grid) * grid)
            : p;

        /// <summary>One cube's draw: its matrix (snapped, its edge at its age) and its colour with opacity in w.</summary>
        public static void CubeLook(Vector3 position, float age, float life, float size, in PuffLook look,
            out Matrix4x4 matrix, out Vector4 colour)
        {
            float t = life > 0f ? math.saturate(age / life) : 1f;
            float edge = Edge(t, size);
            Vector3 p = Snap(position, look.grid);
            matrix = new Matrix4x4 { m00 = edge, m11 = edge, m22 = edge, m03 = p.x, m13 = p.y, m23 = p.z, m33 = 1f };
            colour = new Vector4(math.lerp(look.colour.r, look.fadeColour.r, t), math.lerp(look.colour.g, look.fadeColour.g, t),
                math.lerp(look.colour.b, look.fadeColour.b, t), Alpha(t, look.opacity));
        }

        // ---------- One cube, with the knobs the tank's smoke takes from its settings ----------

        /// <summary>
        /// A drifting cube's frame with its brake and lift worked out for the frame: velocity × <paramref name="damp"/>,
        /// plus a random <paramref name="kick"/> (turbulence; zero for none), plus <paramref name="lift"/>; then moved.
        /// </summary>
        public static void Drift(ref Vector3 position, ref Vector3 velocity, float damp, Vector3 kick, Vector3 lift,
            float deltaTime)
        {
            velocity = velocity * damp + kick + lift;
            position += velocity * deltaTime;
        }

        /// <summary>
        /// A cube's opacity at <paramref name="t"/> of its life: full, then thinning to none from <paramref name="fadeStart"/>
        /// (the span at least 0.01 of the life).
        /// </summary>
        public static float Alpha(float t, float opacity, float fadeStart) =>
            opacity * (1f - math.smoothstep(0f, 1f, math.saturate((t - fadeStart) / math.max(0.01f, 1f - fadeStart))));

        /// <summary>
        /// A cube's edge at <paramref name="t"/> of its life: from 40 % of <paramref name="size"/> swelling to all of it
        /// over <paramref name="growTime"/>, shrinking by half from <paramref name="shrinkFrom"/> over
        /// <paramref name="shrinkSpan"/>, times <paramref name="swell"/> (bursting smoke keeps swelling).
        /// </summary>
        public static float Edge(float t, float size, float growTime, float shrinkFrom, float shrinkSpan, float swell)
        {
            float grow = math.smoothstep(0f, 1f, t / growTime);
            float shrink = 1f - 0.5f * math.smoothstep(0f, 1f, (t - shrinkFrom) / shrinkSpan);
            return math.lerp(0.4f, 1f, grow) * shrink * swell * size;
        }

        /// <summary>A cube's matrix: at <paramref name="position"/>, its edge <paramref name="edge"/>, not turned.</summary>
        public static Matrix4x4 CubeMatrix(Vector3 position, float edge) =>
            new() { m00 = edge, m11 = edge, m22 = edge, m03 = position.x, m13 = position.y, m23 = position.z, m33 = 1f };

        // ---------- Over a buffer ----------

        /// <summary>
        /// A puff of <c>look.cubes × amount</c> cubes at <paramref name="at"/>, leaning along <paramref name="direction"/>
        /// (zero: up), into <paramref name="cubes"/>. Returns how many were put in.
        /// </summary>
        public static int Puff(PuffCubes cubes, Vector3 at, Vector3 direction, float amount, in PuffLook look)
        {
            if (cubes == null || cubes.Capacity == 0)
                return 0;
            int count = Mathf.Max(0, Mathf.RoundToInt(look.cubes * amount));
            Vector3 aim = direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector3.up;
            for (int k = 0; k < count; k++)
            {
                int i = cubes.Count < cubes.Capacity ? cubes.Count++ : Random.Range(0, cubes.Capacity);
                var r = new float4(Random.value, Random.value, Random.value, Random.value);
                NewCube(at, aim, Random.insideUnitSphere, Random.insideUnitSphere, r, look,
                    out cubes.Position[i], out cubes.Velocity[i], out cubes.Life[i], out cubes.Size[i]);
                cubes.Age[i] = 0f;
            }

            return count;
        }

        /// <summary>Every cube a frame on (<see cref="StepCube"/>); those past their life are taken out (the last moves into the gap).</summary>
        public static void Step(PuffCubes cubes, float deltaTime, in PuffLook look)
        {
            if (cubes == null || deltaTime <= 0f)
                return;
            for (int i = 0; i < cubes.Count; i++)
            {
                if (StepCube(ref cubes.Position[i], ref cubes.Velocity[i], ref cubes.Age[i], cubes.Life[i], deltaTime, look))
                    continue;
                int last = --cubes.Count;
                cubes.Position[i] = cubes.Position[last];
                cubes.Velocity[i] = cubes.Velocity[last];
                cubes.Age[i] = cubes.Age[last];
                cubes.Life[i] = cubes.Life[last];
                cubes.Size[i] = cubes.Size[last];
                i--;
            }
        }

        /// <summary>The draw of cube <paramref name="i"/> of the buffer (<see cref="CubeLook"/>).</summary>
        public static void Look(PuffCubes cubes, int i, in PuffLook look, out Matrix4x4 matrix, out Vector4 colour) =>
            CubeLook(cubes.Position[i], cubes.Age[i], cubes.Life[i], cubes.Size[i], look, out matrix, out colour);
    }
}
