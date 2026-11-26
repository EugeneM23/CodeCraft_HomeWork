using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    /// <summary>The ground shader's relief numbers, read off the mud's material (Game/MudGround).</summary>
    public struct MudRelief
    {
        public float Thickness;
        public float Depth;
        public float Scale;
        public float Contrast;
        public float PuddleLevel;
        public float Seed;
    }

    /// <summary>
    /// One frame's stamps of one kind, as the lists a stamp mesh is built from. The lists belong to
    /// the mud surface; this only carries them into <see cref="MudSurfaceUseCase"/>.
    /// </summary>
    public readonly struct MudStampBuffers
    {
        public readonly List<Vector3> Vertices;
        public readonly List<Vector2> Local;
        public readonly List<Vector4> Params;
        public readonly List<Vector4> Shape;
        public readonly List<int> Indices;

        public MudStampBuffers(List<Vector3> vertices, List<Vector2> local, List<Vector4> parameters, List<Vector4> shape,
            List<int> indices)
        {
            Vertices = vertices;
            Local = local;
            Params = parameters;
            Shape = shape;
            Indices = indices;
        }
    }

    /// <summary>
    /// What a floor of mud does with what drove, walked and shot into it (MudSurface): the stamps on
    /// its track map, the clumps it throws and where they come down, and how deep it is under a puddle.
    /// </summary>
    public static class MudSurfaceUseCase
    {
        /// <summary>Share of a dug strip's half width the berm reaches past it on each side.</summary>
        public const float BERM_SHARE = 0.3f;

        /// <summary>Seconds after a clump lands that its splat is pressed into the mud.</summary>
        private const float LANDING_LAG = 0.08f;

        /// <summary>Height (m) above the mud's surface a clump starts from at least.</summary>
        private const float SURFACE_CLEARANCE = 0.08f;

        /// <summary>
        /// How far (m) below the collider's top the mud's bottom lies at <paramref name="point"/>
        /// (world XZ): 0 on firm ground, up to a whole mud thickness under a puddle, where the mud
        /// is twice as deep. What a track stands on sinks this far. The same sum as MudPuddleSink in
        /// Shaders/Mud/MudCommon.hlsl, which draws it; keep the two alike.
        /// </summary>
        public static float ComputeSink(Vector3 point, in MudRelief relief)
        {
            if (relief.Thickness <= 0f)
                return 0f;

            float height = ComputeRelief(new Vector2(point.x, point.z), relief);
            return Mathf.Clamp01((relief.PuddleLevel - height) / 0.006f) * relief.Thickness;
        }

        // ---- MudCommon.hlsl's relief, on the CPU ----

        /// <summary>The ground's relief height (m) at <paramref name="xz"/>, as MudCommon.hlsl draws it.</summary>
        public static float ComputeRelief(Vector2 xz, in MudRelief relief)
        {
            float n = ComputeFbm(xz * relief.Scale + Vector2.one * (relief.Seed * 7.31f));
            return Mathf.Clamp((n - 0.5f) * 2f * relief.Contrast, -1f, 1f) * relief.Depth;
        }

        /// <summary>
        /// Clumps are the ground's own mud: their colours come from the mud material's wet and dry
        /// colours at its wetness, a little either side, so a landed clump reads as part of the floor.
        /// </summary>
        public static void PickClumpColours(Color dry, Color wet, float wetness, out Color dark, out Color light)
        {
            Color ground = Color.Lerp(dry, wet, wetness);
            dark = Color.Lerp(ground, wet, 0.35f);
            light = Color.Lerp(ground, dry, 0.35f);
        }

        /// <summary>
        /// Height of the clumps' collision plane: just under the mud's surface, by
        /// <paramref name="sink"/> of its <paramref name="thickness"/> over the collider's <paramref name="top"/>.
        /// </summary>
        public static float ComputeClumpFloor(float top, float thickness, float sink) => top + thickness * (1f - sink);

        /// <summary>Texels the track map needs to cover <paramref name="size"/> (m) at <paramref name="texelSize"/> (m).</summary>
        public static Vector2Int ComputeMapSize(Vector2 size, float texelSize) =>
            new(Mathf.CeilToInt(size.x / texelSize), Mathf.CeilToInt(size.y / texelSize));

        /// <summary>A world XZ point in the track map's 0..1 space; the map covers <paramref name="min"/> on by <paramref name="size"/>.</summary>
        public static Vector3 ToMap(Vector2 world, Vector2 min, Vector2 size) =>
            new((world.x - min.x) / size.x, (world.y - min.y) / size.y, 0f);

        /// <summary>
        /// A strip <paramref name="width"/> wide from <paramref name="from"/> to <paramref name="to"/>
        /// (world XZ; height is ignored) stamped <paramref name="amount"/> deep, with berms reaching
        /// <paramref name="bermShare"/> of its half width past it on each side (0 for none).
        /// Nothing for a strip of no depth, width or length.
        /// </summary>
        public static void AddStrip(in MudStampBuffers batch, Vector2 min, Vector2 size, Vector3 from, Vector3 to,
            float width, float amount, float bermShare)
        {
            if (amount <= 0f || width <= 0f)
                return;

            Vector2 a = new(from.x, from.z);
            Vector2 b = new(to.x, to.z);
            Vector2 span = b - a;
            float length = span.magnitude;
            if (length < 1e-4f)
                return;

            Vector2 along = span / length;
            Vector2 side = new(-along.y, along.x);
            float half = width * 0.5f;
            float outer = half * (1f + bermShare * 2f);
            float startAlong = Vector2.Dot(a, along);

            int first = batch.Vertices.Count;
            for (int i = 0; i < 4; i++)
            {
                float u = i is 1 or 2 ? length : 0f;
                float v = i >= 2 ? outer : -outer;
                Vector2 world = a + along * u + side * v;

                batch.Vertices.Add(ToMap(world, min, size));
                batch.Local.Add(new Vector2(u, v));
                batch.Params.Add(new Vector4(half, outer, amount, startAlong + u));
            }

            AddQuad(batch.Indices, first);
        }

        /// <summary>
        /// An oval bowl <paramref name="amount"/> deeper at its middle: half
        /// <paramref name="halfLength"/> along <paramref name="forward"/>, <paramref name="halfWidth"/>
        /// across it. <paramref name="exponent"/> shapes the bowl (2 round like a crater, 4
        /// flat-bottomed like a footprint); <paramref name="rim"/> is the share of the radius the
        /// pushed-out rim reaches past the edge (0 for none). <paramref name="roughness"/> (0..1)
        /// breaks it up — a wandering edge, a lumpy bottom, a patchy rim — never twice the same
        /// (one Random.Range for its seed, only when it is stamped).
        /// </summary>
        public static void AddDent(in MudStampBuffers batch, Vector2 min, Vector2 size, Vector3 centre, Vector3 forward,
            float halfLength, float halfWidth, float amount, float exponent, float rim, float roughness)
        {
            if (amount <= 0f || halfLength <= 0f || halfWidth <= 0f)
                return;

            Vector2 along = new(forward.x, forward.z);
            along = along.sqrMagnitude > 1e-8f ? along.normalized : Vector2.up;
            Vector2 side = new(-along.y, along.x);
            Vector2 c = new(centre.x, centre.z);
            // A wandering edge reaches out past the oval by up to a third.
            float reach = (1f + 2f * rim) * (1f + 0.35f * roughness);
            float seed = Random.Range(0f, 100f);

            int first = batch.Vertices.Count;
            for (int i = 0; i < 4; i++)
            {
                float u = (i is 1 or 2 ? 1f : -1f) * halfLength * reach;
                float v = (i >= 2 ? 1f : -1f) * halfWidth * reach;
                Vector2 world = c + along * u + side * v;

                batch.Vertices.Add(ToMap(world, min, size));
                batch.Local.Add(new Vector2(u, v));
                batch.Params.Add(new Vector4(halfLength, halfWidth, amount, 0f));
                batch.Shape.Add(new Vector4(exponent, rim, roughness, seed));
            }

            AddQuad(batch.Indices, first);
        }

        private static void AddQuad(List<int> indices, int first)
        {
            indices.Add(first);
            indices.Add(first + 1);
            indices.Add(first + 2);
            indices.Add(first);
            indices.Add(first + 2);
            indices.Add(first + 3);
        }

        /// <summary>
        /// Callers give points on the collider (a track's contact, a bullet's hit), which lies
        /// under the mud. Started there, a clump flies hidden inside the mud, under its own
        /// floor, and turns up already lying on top: lift it out first.
        /// </summary>
        public static Vector3 LiftAboveSurface(Vector3 position, float surfaceHeight)
        {
            position.y = Mathf.Max(position.y, surfaceHeight + SURFACE_CLEARANCE);
            return position;
        }

        /// <summary>
        /// Rolls one clump thrown from <paramref name="position"/> at <paramref name="velocity"/> plus up
        /// to <paramref name="spread"/> m/s in a random direction into <paramref name="emit"/>: its size,
        /// turn, life and colour. Returns the clump's size (m).
        /// </summary>
        public static float RollClump(Vector3 position, Vector3 velocity, float spread, float size, Color dark, Color light,
            ref ParticleSystem.EmitParams emit)
        {
            emit.position = position;
            emit.velocity = velocity + Random.insideUnitSphere * spread;
            // Mostly fist-to-boot-sized chunks, now and then a big slab.
            float lump = Random.value;
            float s = Mathf.Lerp(0.18f, 0.32f, lump) * (lump > 0.8f ? 1.5f : 1f) * size;
            // Wet mud lands flattened: wider than it is tall.
            emit.startSize3D = new Vector3(s * Random.Range(0.85f, 1.25f), s * Random.Range(0.5f, 0.8f),
                s * Random.Range(0.85f, 1.25f));
            emit.rotation3D = new Vector3(Random.Range(-20f, 20f), Random.Range(0f, 360f), Random.Range(-20f, 20f));
            emit.startLifetime = Random.Range(7f, 11f);
            emit.startColor = Color.Lerp(dark, light, Random.value);
            return s;
        }

        /// <summary>
        /// Works out where and when a clump thrown from <paramref name="from"/> at
        /// <paramref name="velocity"/> comes down on the clumps' floor at <paramref name="floorHeight"/>
        /// (it flies a plain arc under <paramref name="gravity"/> m/s²: no drag), so the splat is pressed
        /// into the mud the moment it lands. False when it never comes down, or comes down off the map.
        /// <paramref name="stampTime"/> is a beat after it lands: the clump has to be seen hitting before
        /// the mud gives.
        /// </summary>
        public static bool TryPredictLanding(Vector3 from, Vector3 velocity, float gravity, float floorHeight, Vector2 min,
            Vector2 size, float now, out float stampTime, out Vector3 point)
        {
            stampTime = 0f;
            point = default;
            if (gravity <= 0f)
                return false;

            if (!TryComputeFallTime(velocity.y, from.y - floorHeight, gravity, out float time))
                return false;

            point = from + new Vector3(velocity.x, 0f, velocity.z) * time;
            if (point.x < min.x || point.x > min.x + size.x || point.z < min.y || point.z > min.y + size.y)
                return false;

            stampTime = now + time + LANDING_LAG;
            return true;
        }

        /// <summary>
        /// The splat of a landed clump of <paramref name="size"/> that flew along <paramref name="heading"/>:
        /// a shallow, rough dent a little longer along the way it flew, with a rim of mud pushed up round it
        /// (one Random.Range for the rim). No bigger than the clump itself: it sits in its own splat.
        /// </summary>
        public static void RollSplat(float size, Vector3 heading, out float halfLength, out float halfWidth,
            out float amount, out float rim)
        {
            float stretch = Mathf.Lerp(1f, 1.3f, Mathf.Clamp01(heading.magnitude / 4f));
            halfLength = size * 0.32f * stretch;
            halfWidth = size * 0.28f;
            amount = Mathf.Clamp(size * 0.35f, 0.03f, 0.12f);
            rim = Random.Range(0.25f, 0.45f);
        }

        #region Generic

        /// <summary>
        /// Seconds a body thrown up at <paramref name="upSpeed"/> m/s takes to come down
        /// <paramref name="drop"/> m below where it started, under <paramref name="gravity"/> m/s²
        /// (a plain arc, no drag). False when it never gets there (no gravity, or the height is above
        /// the top of its arc).
        /// </summary>
        public static bool TryComputeFallTime(float upSpeed, float drop, float gravity, out float time)
        {
            time = 0f;
            if (gravity <= 0f)
                return false;

            float root = upSpeed * upSpeed + 2f * gravity * drop;
            if (root < 0f)
                return false;

            time = (upSpeed + Mathf.Sqrt(root)) / gravity;
            return true;
        }

        /// <summary>
        /// Three octaves of value noise (0..1) at <paramref name="p"/>: the same sum as the relief
        /// noise in Shaders/Mud/MudCommon.hlsl, so the CPU and the GPU see the same ground.
        /// </summary>
        public static float ComputeFbm(Vector2 p)
        {
            float sum = 0f;
            float amplitude = 0.5f;
            for (int octave = 0; octave < 3; octave++)
            {
                sum += ValueNoise(p) * amplitude;
                p = p * 2.03f + new Vector2(17.1f, 17.1f);
                amplitude *= 0.5f;
            }
            return sum / 0.875f;
        }

        private static float Frac(float v) => v - Mathf.Floor(v);

        private static float Hash(Vector2 p)
        {
            p = new Vector2(Frac(p.x * 123.34f), Frac(p.y * 456.21f));
            float d = Vector2.Dot(p, p + new Vector2(45.32f, 45.32f));
            p += new Vector2(d, d);
            return Frac(p.x * p.y);
        }

        private static float ValueNoise(Vector2 p)
        {
            Vector2 i = new(Mathf.Floor(p.x), Mathf.Floor(p.y));
            Vector2 f = p - i;
            Vector2 u = new(f.x * f.x * (3f - 2f * f.x), f.y * f.y * (3f - 2f * f.y));

            float a = Hash(i);
            float b = Hash(i + new Vector2(1f, 0f));
            float c = Hash(i + new Vector2(0f, 1f));
            float d = Hash(i + new Vector2(1f, 1f));
            return Mathf.Lerp(Mathf.Lerp(a, b, u.x), Mathf.Lerp(c, d, u.x), u.y);
        }

        #endregion
    }
}
