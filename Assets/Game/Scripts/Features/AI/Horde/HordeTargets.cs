using Game.Horde;
using Unity.Mathematics;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The horde as combat's <see cref="IEnemyTargetSource"/>: index = monster slot, version = the slot's generation
    /// (bumped when its monster dies or the horde is cleared). Reads the snapshot the simulation takes when a step is
    /// completed (positions of the last completed step), so every query is valid at any time in the frame, also while
    /// the next step runs on the workers. Damage is queued and lands in the next step: a monster killed by it is still
    /// <see cref="IsAlive"/> until then, and its death (corpse, events) comes with that step. Positions are aim points,
    /// the middle of the body. Linear scans over the used slots, no allocations.
    /// </summary>
    public sealed class HordeTargets : IEnemyTargetSource, IEnemyTargetRingQuery, IEnemyTearable
    {
        /// <summary>Middle of the body over the feet at render scale 1 (the Regax model), m.</summary>
        public const float BODY_HEIGHT = 1.3f;

        /// <summary>
        /// m over its feet up to which a monster is hit by a shot (Raycast), however low its body: the gun's axis is about
        /// 1.16 m up and a level shot flew over the cockroaches (the user). Taller monsters keep their own middle.
        /// </summary>
        public const float HIT_TOP = 1.3f;

        private HordeSimulation _simulation;

        public HordeTargets(HordeSimulation simulation = null) => _simulation = simulation;

        /// <summary>The simulation answered for (null: an empty horde).</summary>
        public HordeSimulation Simulation
        {
            get => _simulation;
            set => _simulation = value;
        }

        public int AliveCount => _simulation?.AliveCount ?? 0;

        public bool TryFindNearest(Vector3 from, float range, out int index, out int version, out Vector3 position)
        {
            index = -1;
            version = 0;
            position = default;
            if (_simulation == null)
                return false;

            float bestSq = range * range;
            int n = _simulation.HighWater;
            for (int i = 0; i < n; i++)
            {
                if (!_simulation.IsSlotLive(i))
                    continue;
                float3 c = Center(i);
                float d2 = math.distancesq(c, (float3)from);
                if (d2 > bestSq)
                    continue;
                bestSq = d2;
                index = i;
                position = c;
            }

            if (index < 0)
                return false;
            version = _simulation.Version(index);
            return true;
        }

        /// <summary>
        /// The nearest live monster whose aim point lies between <paramref name="minRange"/> and
        /// <paramref name="maxRange"/> (inclusive) of <paramref name="from"/> (the ricochet looks outside its own blast).
        /// </summary>
        public bool TryFindNearestBeyond(Vector3 from, float minRange, float maxRange, out int index, out int version,
            out Vector3 position)
        {
            index = -1;
            version = 0;
            position = default;
            if (_simulation == null || maxRange < minRange)
                return false;

            float minSq = minRange > 0f ? minRange * minRange : 0f;
            float bestSq = maxRange * maxRange;
            int n = _simulation.HighWater;
            for (int i = 0; i < n; i++)
            {
                if (!_simulation.IsSlotLive(i))
                    continue;
                float3 c = Center(i);
                float d2 = math.distancesq(c, (float3)from);
                if (d2 < minSq || d2 > bestSq)
                    continue;
                bestSq = d2;
                index = i;
                position = c;
            }

            if (index < 0)
                return false;
            version = _simulation.Version(index);
            return true;
        }

        public bool IsAlive(int index, int version) => _simulation != null && _simulation.IsTargetAlive(index, version);

        public Vector3 GetPosition(int index) => _simulation != null && index >= 0 && index < _simulation.Capacity ? Center(index) : Vector3.zero;

        public bool Raycast(Vector3 from, Vector3 to, float radius, out int index, out int version, out Vector3 point)
        {
            index = -1;
            version = 0;
            point = default;
            if (_simulation == null)
                return false;

            float3 a = from;
            float3 ab = (float3)to - a;
            float lengthSq = math.lengthsq(ab);
            float bestT = float.MaxValue;
            int n = _simulation.HighWater;
            for (int i = 0; i < n; i++)
            {
                if (!_simulation.IsSlotLive(i))
                    continue;
                // Out of reach for certain: the body lies within its column from the feet up to H (its middle or HIT_TOP,
                // whichever is higher), at most its radius off it. Tested from the column's middle, half the column more.
                int kind = _simulation.GetKindOf(i);
                float3 feet = _simulation.GetTargetPosition(i);
                float column = math.max(BODY_HEIGHT * KindScale(kind), HIT_TOP);
                float3 mid = feet + new float3(0f, column * 0.5f, 0f);
                float tm = lengthSq > 1e-8f ? math.saturate(math.dot(mid - a, ab) / lengthSq) : 0f;
                float far = radius + math.max(KindRadius(kind), BODY_HEIGHT * 0.8f * KindScale(kind)) + column * 0.5f;
                if (math.distancesq(a + ab * tm, mid) > far * far)
                    continue;
                float3 c = Center(i);
                // A low body (a cockroach, a crawler) is hit as a column from its middle up to HIT_TOP over its feet (the
                // user: shells and the MG flew over the cockroaches): the column's point nearest the ray stands in for it.
                float top = _simulation.GetTargetPosition(i).y + HIT_TOP;
                if (top > c.y)
                {
                    float flat = math.lengthsq(ab.xz);
                    float tx = flat > 1e-8f ? math.saturate(math.dot(c.xz - a.xz, ab.xz) / flat) : 0f;
                    c.y = math.clamp(a.y + ab.y * tx, c.y, top);
                }
                float reach = BodyRadius(i) + radius;
                float t = lengthSq > 1e-8f ? math.saturate(math.dot(c - a, ab) / lengthSq) : 0f;
                float3 closest = a + ab * t;
                float d2 = math.distancesq(closest, c);
                if (d2 > reach * reach)
                    continue;
                // Where the swept ball first touches the body: back along the ray from the closest point.
                float back = lengthSq > 1e-8f ? math.sqrt(reach * reach - d2) / math.sqrt(lengthSq) : 0f;
                float enter = math.max(0f, t - back);
                if (enter >= bestT)
                    continue;
                bestT = enter;
                index = i;
            }

            if (index < 0)
                return false;
            version = _simulation.Version(index);
            point = a + ab * bestT;
            return true;
        }

        public void Damage(int index, int version, float damage, Vector3 hitPoint) =>
            _simulation?.Damage(index, version, damage);

        public void Tear(int index, int version, Vector3 direction, float power = 1f) =>
            _simulation?.Tear(index, version, (float3)direction, power);

        public void DamageArea(Vector3 center, float radius, float damage, float minFactor) =>
            _simulation?.AddAreaDamage(center, radius, damage, minFactor);

        public int CountInRadius(Vector3 center, float radius)
        {
            if (_simulation == null)
                return 0;
            float rSq = radius * radius;
            int count = 0;
            int n = _simulation.HighWater;
            for (int i = 0; i < n; i++)
                if (_simulation.IsSlotLive(i) && math.distancesq(Center(i), (float3)center) <= rSq)
                    count++;
            return count;
        }

        /// <summary>
        /// A crawler on the ground (HordeSimulation.IsCrawling) is this low against one that runs: its aim point and hit
        /// sphere sit this share of the way up and are this much smaller (shots go lower, cover hides it).
        /// </summary>
        public const float CRAWL_HEIGHT = 0.35f;

        private float3 Center(int i)
        {
            float scale = KindScale(_simulation.GetKindOf(i));
            float height = _simulation.IsCrawling(i) ? CRAWL_HEIGHT : 1f;
            return _simulation.GetTargetPosition(i) + new float3(0f, BODY_HEIGHT * scale * height, 0f);
        }

        private float BodyRadius(int i)
        {
            int kind = _simulation.GetKindOf(i);
            float height = _simulation.IsCrawling(i) ? CRAWL_HEIGHT : 1f;
            return math.max(KindRadius(kind), BODY_HEIGHT * 0.8f * height * KindScale(kind));
        }

        // Per kind, once a frame: its render scale times the horde's body scale, and its radius. GetKind and Settings
        // copy structs; read for every slot of every scan they were most of a scan's time (perf-150, 2026-11-23).
        private float[] _kindScale = new float[8];
        private float[] _kindRadius = new float[8];
        private int[] _kindFrame = new int[8];

        private float KindScale(int kind)
        {
            Refresh(kind);
            return _kindScale[kind];
        }

        private float KindRadius(int kind)
        {
            Refresh(kind);
            return _kindRadius[kind];
        }

        private void Refresh(int kind)
        {
            if (kind >= _kindFrame.Length)
            {
                int length = math.max(kind + 1, _kindFrame.Length * 2);
                System.Array.Resize(ref _kindScale, length);
                System.Array.Resize(ref _kindRadius, length);
                System.Array.Resize(ref _kindFrame, length);
            }

            int frame = Time.frameCount + 1; // 0 is "never"
            if (_kindFrame[kind] == frame)
                return;
            HordeKind k = _simulation.GetKind(kind);
            _kindScale[kind] = k.RenderScale * _simulation.Settings.BodyScale;
            _kindRadius[kind] = k.Radius;
            _kindFrame[kind] = frame;
        }
    }
}
