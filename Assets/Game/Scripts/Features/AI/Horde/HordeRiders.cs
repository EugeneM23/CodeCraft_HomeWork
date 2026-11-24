using System;
using Atomic.Entities;
using Game.Horde;
using Game.Voxels;
using Unity.Collections;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Horde monsters that leap onto the player's tank and ride it (the user: «зомби запрыгивают на танк»). A monster
    /// of a leaping kind (<see cref="HordeRiderOptions.kindMask"/>) within <see cref="HordeRidingSettings.LeapRange"/> of
    /// the hull may leap, mostly while the tank is slow, onto a free attach point (<see cref="HordeAttachPoint"/>: two on
    /// the front deck, the fenders, the rear deck, the turret roof; one rider each). It flies an arc to the point, clings,
    /// then tears at the armour (strikes into the tank's health through the horde's damage). Its grip wears down with
    /// sharp turns, speed and jolts (a ram, a hard stop) and with hits (the tank's own guns, blasts); at zero it is thrown
    /// off, falls and walks again. Killed on the tank, it dies the horde's way (corpse by the hull, goo from where it held on).
    /// <para>
    /// The slot stays in the simulation as <see cref="HordeState.Riding"/>: combat targets it as usual. This class places it
    /// every frame between the step's Complete and Schedule (<see cref="Tick"/>) and draws it itself at this frame's pose
    /// of the tank. Events and the animation hook: <see cref="HordeRiderEvents"/>. At most <see cref="MAX_RIDERS"/> riders,
    /// a scan of the crowd ten times a second, no managed allocations per frame.
    /// </para>
    /// </summary>
    public sealed class HordeRiders : IDisposable
    {
        public const int MAX_RIDERS = 6;
        private const float SCAN_INTERVAL = 0.1f;
        private const int FALLEN_RING = 16;
        /// <summary>A fall ends after this long even with no ground found (off the grid).</summary>
        private const float MAX_FALL = 3f;
        /// <summary>The corpse of one killed on the tank lies this far out from the hull's side.</summary>
        private const float DROP_OUT = 0.7f;
        /// <summary>A seat past the armour's edge moves in this far a step, at most this many steps.</summary>
        private const float EDGE_STEP = 0.1f;
        private const int EDGE_STEPS = 12;
        /// <summary>Scurriers at most (<see cref="HordeRidingSettings.Scurriers"/>).</summary>
        public const int MAX_SCURRIERS = 24;
        /// <summary>m over the armour a scurrier runs: on the backs of the seated ones.</summary>
        private const float SCURRY_LAYER = 0.12f;
        private const float SCURRY_SPEED_MIN = 1.2f;   // m/s of a dash
        private const float SCURRY_SPEED_MAX = 2.4f;
        private const float SCURRY_PAUSE_MIN = 0.1f;   // s it stops between dashes
        private const float SCURRY_PAUSE_MAX = 0.8f;
        private const float SCURRY_REACH = 1.2f;       // m: a dash is this long at most
        private readonly int _scurriers;

        private static readonly ProfilerMarker TickMarker = new("Horde.Riders");

        private readonly HordeRiderOptions _options;
        private readonly Rider[] _riders;
        /// <summary>Places on the tank: the six of the zombies, or as many as the horde asks for (the cockroaches cover the whole hull).</summary>
        private readonly int _capacity;
        public const int MAX_CAPACITY = 64;
        private readonly Point[] _points;
        private readonly int2[] _fallen = new int2[FALLEN_RING];
        private readonly float[] _fallenTime = new float[FALLEN_RING];
        private readonly HordeRenderer[] _renderers;
        private readonly int[] _drawn;
        private NativeArray<HordeInstance> _instances;
        private Color32[] _goo;
        private float _gooSize;

        private int _count;
        private int _fallenHead;
        private Transform _tank;
        private Rigidbody _body;
        private Transform _turret;
        private Transform _hull;          // the visible hull (rocks on the springs); the root when the tank has none
        private VoxelBody _hullSkin;      // the armour itself: the seats are measured on it (it has no colliders)
        private VoxelBody _turretSkin;
        private bool _onSkin;             // the seats were measured on the skins (bound before they were built: again once they are)
        private Vector3 _hullCenter;
        private Vector3 _hullHalf;
        private bool _bound;
        private Vector3 _lastVelocity;
        private float _lastTurretYaw;
        private bool _hasLast;
        private float _scanTimer;
        private float _leapTimer;
        private float _damage;
        private Unity.Mathematics.Random _random = new(0xB0A2D1u);
        private HordeClip _run;
        private HordeClip _attack;
        private HordeClip _idle;

        private struct Rider
        {
            public int Slot;
            public int Version;
            public byte Kind;
            public HordeRiderState State;
            public HordeAttachPoint Point;
            public float StateTime;
            public float Duration;
            public float Grip;
            public float LastHealth;
            public float StrikeTimer;
            public int Strikes;
            public float AnimTime;
            public float3 From;
            /// <summary>Height of the ground it leapt from: where it lands when the grid has none under it.</summary>
            public float GroundY;
            public float3 Feet;
            public float3 Velocity;
            public float Heading;
            public HordeShakeCause Cause;
            /// <summary>A scurrier: no seat, it runs about over the seated ones (in the hull's space, xz).</summary>
            public bool Loose;
            public bool Moving;
            public float2 Spot;
            public float2 Goal;
            public float2 Way;
            public float Pause;
            public float Speed;
        }

        /// <summary>An attach point: feet and yaw in the hull's (or the turret's) space.</summary>
        private struct Point
        {
            public Vector3 Local;
            public float Yaw;
            public bool OnTurret;
            public bool Taken;
        }

        public HordeRiders(HordeRiderOptions options, HordeArtConfig art, HordeOptions horde, float bodyScale)
        {
            _options = options ?? new HordeRiderOptions();
            _capacity = math.clamp(_options.Settings.MaxRiders, MAX_RIDERS, MAX_CAPACITY);
            _scurriers = math.clamp(_options.Settings.Scurriers, 0, MAX_SCURRIERS);
            _riders = new Rider[_capacity + _scurriers];
            _points = new Point[_capacity];
            _renderers = new HordeRenderer[HordeKinds.COUNT];
            _drawn = new int[HordeKinds.COUNT];
            for (int k = 0; k < FALLEN_RING; k++)
                _fallen[k] = new int2(-1, -1); // empty: no slot fell yet
            _instances = new NativeArray<HordeInstance>(_riders.Length * HordeKinds.COUNT, Allocator.Persistent);
            if (art != null && art.mesh != null && art.material != null)
            {
                for (int row = 0; row < HordeKinds.COUNT; row++)
                {
                    _renderers[row] = new HordeRenderer(art.mesh, art.material, _riders.Length);
                    _renderers[row].SetLook(horde.Kind(row).RenderScale, art.TintOf(row), art.EmissionOf(row));
                }

                _run = art.run;
                _attack = art.attack;
                _idle = art.idle;
            }

            var look = new BloodLook();
            if (horde?.bloodPalette != null && horde.bloodPalette.Length > 0)
                look.palette = horde.bloodPalette; // the cockroaches: pale goo
            Color32[] blood = look.ToVoxels();
            _goo = new Color32[] { blood[0], blood[blood.Length - 1], horde?.bloodPalette != null && horde.bloodPalette.Length > 0 ? horde.bloodPalette[0] : new Color(0.55f, 0.12f, 0.12f) };
            _gooSize = look.dropSize * 3f;
            BodyScale = bodyScale;
        }

        /// <summary>Riders on the tank now (leaping and falling ones included).</summary>
        public int Count => _count;

        /// <summary>Model height over the Regax's (the horde's body scale).</summary>
        public float BodyScale { get; set; }

        /// <summary>Copy of rider <paramref name="n"/> (0..<see cref="Count"/>-1).</summary>
        public HordeRiderInfo GetRider(int n) => Info(_riders[n], _riders[n].State);

        /// <summary>The rider of horde slot <paramref name="slot"/>, if it rides.</summary>
        public bool TryGetRiderOf(int slot, out HordeRiderInfo info)
        {
            for (int n = 0; n < _count; n++)
            {
                if (_riders[n].Slot != slot)
                    continue;
                info = GetRider(n);
                return true;
            }

            info = default;
            return false;
        }

        /// <summary>
        /// The player's tank (or none): its root, body, turret and hull box (in the root's space). Riders of an old tank are
        /// shaken off. Measures the attach points against the tank's colliders (an event, may allocate).
        /// </summary>
        public void Bind(IEntity tank, Transform root, Rigidbody body, Vector3 hullCenter, Vector3 hullHalf)
        {
            for (int n = 0; n < _count; n++)
                if (_riders[n].State != HordeRiderState.ShakenOff)
                    ShakeOff(ref _riders[n], float3.zero, HordeShakeCause.TankLost);
            for (int p = 0; p < _points.Length; p++)
                _points[p].Taken = false;

            _tank = root;
            _body = body;
            _turret = null;
            _hull = root;
            _hullSkin = null;
            _turretSkin = null;
            _hullCenter = hullCenter;
            _hullHalf = hullHalf;
            _bound = root != null;
            _hasLast = false;
            if (!_bound)
                return;
            if (tank != null && tank.TryGetTurretVisual(out Transform turret))
                _turret = turret;
            // The visible hull rocks on the tracks' springs: riders on it go with it, not with the root (they sank into
            // the deck or hung over it as it rocked).
            if (tank != null && tank.TryGetHullVisual(out Transform hull) && hull != null)
                _hull = hull;
            _hullSkin = SkinOf(_hull);
            _turretSkin = SkinOf(_turret);
            _onSkin = SkinReady();
            MeasurePoints();
        }

        /// <summary>
        /// The frame: deaths of riders (their corpses moved off the tank, before the horde hands the deaths out), the
        /// riders' states, new leaps; every rider placed in <paramref name="simulation"/>. Call between Complete and Schedule.
        /// </summary>
        public void Tick(HordeSimulation simulation, HordeNavGrid grid, float deltaTime)
        {
            if (simulation == null || simulation.IsRunning)
                return;
            using (TickMarker.Auto())
            {
                HordeRidingSettings s = _options.Settings;
                float dt = math.max(deltaTime, 0f);
                if (_bound && !_onSkin && SkinReady())
                {
                    _onSkin = true;
                    MeasurePoints(); // the seats move onto the armour; riders on them follow
                }
                ReadMotion(dt, out float3 tankVelocity, out float yawRate, out float turretRate, out float jolt);
                float speed = math.length(tankVelocity.xz);
                float hullShake = HordeRiding.Shake(s, yawRate, speed, jolt);
                float turretShake = HordeRiding.Shake(s, math.max(math.abs(yawRate), math.abs(turretRate)), speed, jolt);

                int n = 0;
                while (n < _count)
                {
                    ref Rider r = ref _riders[n];
                    if (!simulation.IsTargetAlive(r.Slot, r.Version) || simulation.GetState(r.Slot) != HordeState.Riding)
                    {
                        RiderDied(simulation, grid, r);
                        Remove(n);
                        continue;
                    }

                    if (!_bound && r.State != HordeRiderState.ShakenOff)
                        ShakeOff(ref r, float3.zero, HordeShakeCause.TankLost);

                    float health = simulation.GetHealth(r.Slot);
                    int hits = health < r.LastHealth - 1e-3f ? 1 : 0;
                    r.LastHealth = health;
                    r.StateTime += dt;
                    r.AnimTime += dt;

                    if (r.State == HordeRiderState.ShakenOff)
                    {
                        if (Fall(simulation, grid, ref r, dt))
                        {
                            Remove(n);
                            continue;
                        }

                        n++;
                        continue;
                    }

                    float3 at;
                    float yaw;
                    if (r.Loose)
                        Scurry(ref r, dt, out at, out yaw);
                    else
                        PointPose(r.Point, out at, out yaw);
                    bool turret = !r.Loose && _points[(int)r.Point].OnTurret;
                    float shake = r.State == HordeRiderState.Leaping ? 0f : turret ? turretShake : hullShake;
                    r.Grip = HordeRiding.Grip(s, r.Grip, shake, hits, dt);
                    if (r.Grip <= 0f)
                    {
                        ShakeOff(ref r, PointVelocity(at, tankVelocity), hits > 0 ? HordeShakeCause.Hit : HordeShakeCause.Motion);
                        simulation.SetRidePose(r.Slot, r.Feet, r.Heading);
                        n++;
                        continue;
                    }

                    switch (r.State)
                    {
                        case HordeRiderState.Leaping:
                        {
                            float t = r.StateTime / math.max(r.Duration, 0.01f);
                            r.Feet = HordeRiding.LeapPoint(r.From, at, s.LeapArc, t);
                            float2 dir = at.xz - r.From.xz;
                            if (math.lengthsq(dir) > 1e-4f)
                                r.Heading = math.atan2(dir.x, dir.y);
                            if (t >= 1f)
                                SetState(ref r, HordeRiderState.Clinging);
                            break;
                        }
                        case HordeRiderState.Clinging:
                            r.Feet = at;
                            r.Heading = yaw;
                            if (!r.Loose && r.StateTime >= s.ClingTime) // a scurrier runs about, it does not tear
                            {
                                SetState(ref r, HordeRiderState.Tearing);
                                r.StrikeTimer = HordeRiding.StrikeInterval(s, r.Slot, r.Strikes) * 0.5f;
                            }

                            break;
                        default: // tearing
                            r.Feet = at;
                            r.Heading = yaw;
                            r.StrikeTimer -= dt;
                            if (r.StrikeTimer <= 0f)
                            {
                                float damage = s.StrikeDamage * simulation.GetDamageScale(r.Slot) * _options.damageScale;
                                _damage += damage;
                                r.Strikes++;
                                r.StrikeTimer += HordeRiding.StrikeInterval(s, r.Slot, r.Strikes);
                                HordeRiderInfo info = Info(r, r.State);
                                info.Damage = damage;
                                HordeRiderEvents.RaiseStruck(info);
                            }

                            break;
                    }

                    simulation.SetRidePose(r.Slot, r.Feet, r.Heading);
                    n++;
                }

                _leapTimer -= dt;
                _scanTimer -= dt;
                if (_scanTimer <= 0f)
                {
                    _scanTimer = SCAN_INTERVAL;
                    if (_bound && _options.Active && _leapTimer <= 0f)
                        TryLeap(simulation, s, speed, yawRate);
                }
            }
        }

        /// <summary>Damage the riders dealt since the last call (the horde adds it to its bite damage on the tank).</summary>
        public float TakeDamage()
        {
            float d = _damage;
            _damage = 0f;
            return d;
        }

        /// <summary>Uploads and draws the riders at the pose of this frame.</summary>
        public void Draw(Bounds bounds)
        {
            for (int k = 0; k < HordeKinds.COUNT; k++)
                _drawn[k] = 0;
            for (int n = 0; n < _count; n++)
            {
                Rider r = _riders[n];
                int row = math.clamp(r.Kind, 0, HordeKinds.COUNT - 1);
                HordeClip clip = r.Loose && r.Moving && r.State == HordeRiderState.Clinging ? _run : ClipOf(r.State);
                var pose = new HordeRiderPose { Feet = r.Feet, Heading = r.Heading, Clip = clip, ClipTime = r.AnimTime };
                IHordeRiderAnimator animator = HordeRiderEvents.Animator;
                if (animator != null)
                    animator.Pose(Info(r, r.State), ref pose);
                float3 frame = pose.Clip.Sample(pose.ClipTime);
                _instances[row * _riders.Length + _drawn[row]++] = new HordeInstance
                {
                    PositionHeading = new float4(pose.Feet, pose.Heading),
                    Animation = new float4(frame, HordeInstance.KindAndSeed(row, r.Slot)) // its own size and tint, as in the crowd
                };
            }

            for (int k = 0; k < HordeKinds.COUNT; k++)
            {
                if (_renderers[k] == null || _drawn[k] == 0)
                    continue;
                _renderers[k].Upload(_instances, k * _riders.Length, 0, _drawn[k]);
                _renderers[k].Draw(_drawn[k], bounds);
            }
        }

        /// <summary>Draws the riders as they were (the game is paused).</summary>
        public void DrawPaused(Bounds bounds)
        {
            for (int k = 0; k < HordeKinds.COUNT; k++)
                if (_renderers[k] != null && _drawn[k] > 0)
                    _renderers[k].Draw(_drawn[k], bounds);
        }

        /// <summary>Forgets every rider (the horde was cleared for a new arena: their slots are gone).</summary>
        public void Clear()
        {
            for (int n = 0; n < _count; n++)
            {
                HordeRiderInfo info = Info(_riders[n], HordeRiderState.None);
                info.Cause = HordeShakeCause.TankLost;
                HordeRiderEvents.RaiseStateChanged(info);
            }

            _count = 0;
            for (int p = 0; p < _points.Length; p++)
                _points[p].Taken = false;
            for (int k = 0; k < HordeKinds.COUNT; k++)
                _drawn[k] = 0;
            _damage = 0f;
        }

        public void Dispose()
        {
            for (int k = 0; k < _renderers.Length; k++)
            {
                _renderers[k]?.Dispose();
                _renderers[k] = null;
            }

            if (_instances.IsCreated)
                _instances.Dispose();
        }

        // ------------------------------------------------------------------ leaps

        private void TryLeap(HordeSimulation simulation, in HordeRidingSettings s, float tankSpeed, float yawRate)
        {
            int max = math.min(s.MaxRiders, _capacity);
            int loose = 0;
            for (int k = 0; k < _count; k++)
                if (_riders[k].Loose)
                    loose++;
            bool seatFree = _count - loose < max;
            if (!seatFree && loose >= _scurriers)
                return;
            float chance = HordeRiding.LeapChance(s, tankSpeed, yawRate) * SCAN_INTERVAL;
            if (chance <= 0f)
                return;

            Quaternion inverse = Quaternion.Inverse(_tank.rotation);
            Vector3 centre = _tank.TransformPoint(_hullCenter);
            float time = GameTicks.Time;
            int high = simulation.HighWater;
            for (int i = 0; i < high; i++)
            {
                if (!simulation.IsSlotLive(i))
                    continue;
                HordeState state = simulation.GetState(i);
                if (state != HordeState.Walk && state != HordeState.Attack)
                    continue;
                float3 p = simulation.GetTargetPosition(i);
                if (HordeCrowdRules.Enabled)
                {
                    // AI Kit: the leap rules decide (HordeCrowdRules.LeapGraph); the facts are the same checks, the roll
                    // made only when the first three hold, as before.
                    var facts = new HordeLeapFacts { Leaps = _options.Leaps(simulation.GetKindOf(i)) };
                    if (facts.Leaps)
                    {
                        Vector3 at = inverse * ((Vector3)p - centre);
                        facts.HeightOk = at.y <= _hullHalf.y && at.y >= -_hullHalf.y - 1.5f;
                        float2 off = math.max(math.abs(new float2(at.x, at.z)) - new float2(_hullHalf.x, _hullHalf.z), 0f);
                        facts.InReach = facts.HeightOk && math.length(off) <= s.LeapRange;
                        facts.Lucky = facts.InReach && _random.NextFloat() < chance;
                        facts.FellRecently = facts.Lucky && FellRecently(i, simulation.Version(i), time, s.RejumpDelay);
                    }
                    global::AIKit.Crowd.CrowdRuleTable rules = HordeCrowdRules.LeapRules;
                    if (global::AIKit.Crowd.CrowdRules.Evaluate(rules.RuleArray, rules.ConditionArray, ref facts, rules.Fallback)
                        != HordeLeapFacts.LEAP)
                        continue;
                }
                else
                {
                    if (!_options.Leaps(simulation.GetKindOf(i)))
                        continue;
                    Vector3 local = inverse * ((Vector3)p - centre);
                    if (local.y > _hullHalf.y || local.y < -_hullHalf.y - 1.5f)
                        continue;
                    float2 q = math.max(math.abs(new float2(local.x, local.z)) - new float2(_hullHalf.x, _hullHalf.z), 0f);
                    if (math.length(q) > s.LeapRange)
                        continue;
                    if (_random.NextFloat() >= chance || FellRecently(i, simulation.Version(i), time, s.RejumpDelay))
                        continue;
                }
                int point = seatFree ? NearestFreePoint(p) : -1;
                bool scurrier = point < 0;
                if (scurrier && loose >= _scurriers)
                    return;
                if (!simulation.BeginRide(i))
                    return;

                float3 to;
                ref Rider r = ref _riders[_count++];
                r = default;
                if (scurrier)
                {
                    // No seat left: onto the deck anywhere, over the seated ones, to run about there.
                    r.Loose = true;
                    r.Spot = DeckSpot(new float2(0f, 0f), _hullHalf.x + _hullHalf.z);
                    r.Goal = r.Spot;
                    r.Pause = _random.NextFloat(SCURRY_PAUSE_MIN, SCURRY_PAUSE_MAX);
                    to = ScurryFeet(r.Spot);
                }
                else
                {
                    _points[point].Taken = true;
                    PointPose((HordeAttachPoint)point, out to, out _);
                }

                r = new Rider
                {
                    Loose = r.Loose,
                    Spot = r.Spot,
                    Goal = r.Goal,
                    Pause = r.Pause,
                    Slot = i,
                    Version = simulation.Version(i),
                    Kind = (byte)simulation.GetKindOf(i),
                    State = HordeRiderState.None,
                    Point = scurrier ? default : (HordeAttachPoint)point,
                    Duration = HordeRiding.LeapTime(s, math.distance(p, to)),
                    Grip = 1f,
                    LastHealth = simulation.GetHealth(i),
                    AnimTime = simulation.GetAnimTime(i),
                    From = p,
                    GroundY = p.y,
                    Feet = p,
                    Heading = simulation.GetHeading(i)
                };
                SetState(ref r, HordeRiderState.Leaping);
                _leapTimer = s.LeapGap;
                return; // one leap a scan: they come one by one
            }
        }

        private int NearestFreePoint(float3 from)
        {
            int best = -1;
            float bestSq = float.MaxValue;
            for (int p = 0; p < _points.Length; p++)
            {
                if (_points[p].Taken)
                    continue;
                PointPose((HordeAttachPoint)p, out float3 at, out _);
                float d2 = math.distancesq(at, from);
                if (d2 >= bestSq)
                    continue;
                bestSq = d2;
                best = p;
            }

            return best;
        }

        private bool FellRecently(int slot, int version, float time, float delay)
        {
            for (int k = 0; k < FALLEN_RING; k++)
                if (_fallen[k].x == slot && _fallen[k].y == version && time - _fallenTime[k] < delay)
                    return true;
            return false;
        }

        // ------------------------------------------------------------------ falls and deaths

        private void ShakeOff(ref Rider r, float3 velocity, HordeShakeCause cause)
        {
            HordeRidingSettings s = _options.Settings;
            float3 away = float3.zero;
            if (_bound && _tank != null)
            {
                Vector3 centre = _tank.TransformPoint(_hullCenter);
                away = (float3)((Vector3)r.Feet - centre);
            }

            away.y = 0f;
            away = math.normalizesafe(away, new float3(0f, 0f, 1f));
            r.Velocity = velocity + away * s.ThrowOut + new float3(0f, s.ThrowUp, 0f);
            r.Cause = cause;
            if (!r.Loose)
                _points[(int)r.Point].Taken = false;
            SetState(ref r, HordeRiderState.ShakenOff);
        }

        /// <summary>One step of a fall; true when it landed (back to the crowd).</summary>
        private bool Fall(HordeSimulation simulation, HordeNavGrid grid, ref Rider r, float dt)
        {
            r.Velocity.y -= HordeRiding.GRAVITY * dt;
            r.Feet += r.Velocity * dt;
            float ground = grid != null ? grid.HeightAt(r.Feet) : float.NaN;
            if (float.IsNaN(ground))
                ground = r.GroundY; // no grid height here (a hole, the tank's own cells, off the map): the ground it leapt from
            bool landed = !float.IsNaN(ground) && r.Feet.y <= ground && r.Velocity.y < 0f;
            if (!landed && r.StateTime < MAX_FALL)
            {
                simulation.SetRidePose(r.Slot, r.Feet, r.Heading);
                return false;
            }

            float3 feet = r.Feet;
            feet.y = ground;
            if (grid != null)
            {
                // Thrown past the map's edge: it lands on the edge.
                float2 min = grid.Settings.Origin + 0.25f;
                float2 max = grid.Settings.Origin + (float2)grid.Size * grid.CellSize - 0.25f;
                feet.xz = math.clamp(feet.xz, min, max);
            }

            simulation.EndRide(r.Slot, feet, r.Heading);
            _fallen[_fallenHead] = new int2(r.Slot, r.Version);
            _fallenTime[_fallenHead] = GameTicks.Time;
            _fallenHead = (_fallenHead + 1) % FALLEN_RING;
            r.Feet = feet;
            SetState(ref r, HordeRiderState.None);
            return true;
        }

        /// <summary>
        /// A rider died on the tank: its death (already freed by the step) is moved to the ground by the hull, so the corpse
        /// does not hang in the air; the goo flies from where it held on and stains the hull.
        /// </summary>
        private void RiderDied(HordeSimulation simulation, HordeNavGrid grid, in Rider r)
        {
            if (r.State != HordeRiderState.ShakenOff && !r.Loose)
                _points[(int)r.Point].Taken = false;

            float3 drop = r.Feet;
            if (_bound && _tank != null)
            {
                Vector3 centre = _tank.TransformPoint(_hullCenter);
                float3 away = (float3)((Vector3)r.Feet - centre);
                away.y = 0f;
                away = math.normalizesafe(away, new float3(0f, 0f, 1f));
                // Out past the hull's side along the way from its centre.
                Vector3 local = Quaternion.Inverse(_tank.rotation) * (Vector3)away;
                float reach = math.min(
                    math.abs(local.x) > 1e-3f ? _hullHalf.x / math.abs(local.x) : float.MaxValue,
                    math.abs(local.z) > 1e-3f ? _hullHalf.z / math.abs(local.z) : float.MaxValue);
                float3 c = (float3)centre;
                drop = new float3(c.x, r.Feet.y, c.z) + away * (reach + DROP_OUT);
            }

            float ground = grid != null ? grid.HeightAt(drop) : float.NaN;
            drop.y = float.IsNaN(ground) ? r.GroundY : ground;

            NativeArray<HordeDeathEvent> deaths = simulation.Deaths;
            for (int i = 0; i < deaths.Length; i++)
            {
                if (deaths[i].Index != r.Slot)
                    continue;
                HordeDeathEvent death = deaths[i];
                death.Position = drop;
                deaths[i] = death;
            }

            if (r.State != HordeRiderState.ShakenOff && r.State != HordeRiderState.Leaping)
            {
                Vector3 at = (Vector3)r.Feet + Vector3.up * 0.4f;
                VoxelSpray.Goo(at, Vector3.up, 36, 5f, 0.6f, _goo, _gooSize, _body != null ? _body.linearVelocity * 0.5f : Vector3.zero, 0.3f);
                TankBloodStains.Splat(r.Feet, 0.45f);
            }

            HordeRiderEvents.RaiseDied(Info(r, r.State));
        }

        private void Remove(int n)
        {
            _count--;
            _riders[n] = _riders[_count];
        }

        // ------------------------------------------------------------------ tank

        private void ReadMotion(float dt, out float3 velocity, out float yawRate, out float turretRate, out float jolt)
        {
            velocity = float3.zero;
            yawRate = 0f;
            turretRate = 0f;
            jolt = 0f;
            if (!_bound || _tank == null)
            {
                _bound = false;
                return;
            }

            Vector3 v = _body != null ? _body.linearVelocity : Vector3.zero;
            velocity = v;
            yawRate = _body != null ? _body.angularVelocity.y : 0f;
            float turretYaw = _turret != null ? _turret.localEulerAngles.y : 0f;
            if (_hasLast && dt > 1e-4f)
            {
                // Horizontal only: a ram or a hard stop, not the bumps of the ground under the tracks.
                Vector3 change = v - _lastVelocity;
                change.y = 0f;
                jolt = change.magnitude / dt;
                turretRate = Mathf.DeltaAngle(_lastTurretYaw, turretYaw) * Mathf.Deg2Rad / dt;
            }

            _lastVelocity = v;
            _lastTurretYaw = turretYaw;
            _hasLast = true;
        }

        /// <summary>Velocity of the hull at <paramref name="at"/> (its spin included).</summary>
        private float3 PointVelocity(float3 at, float3 velocity)
        {
            if (_body == null)
                return velocity;
            return velocity + (float3)Vector3.Cross(_body.angularVelocity, (Vector3)at - _body.worldCenterOfMass);
        }

        private void PointPose(HordeAttachPoint point, out float3 feet, out float yaw)
        {
            Point p = _points[(int)point];
            Transform parent = p.OnTurret && _turret != null ? _turret : _hull != null ? _hull : _tank;
            if (parent == null)
            {
                feet = float3.zero;
                yaw = 0f;
                return;
            }

            feet = parent.TransformPoint(p.Local);
            // A seat on the deck the turret has turned over: on the turret's roof there, as if it climbed over it, not in it.
            if (!p.OnTurret && _turretSkin != null && _turretSkin.TryGetTop(feet, out Vector3 roof) && roof.y > feet.y)
                feet.y = roof.y;
            Vector3 forward = parent.rotation * new Vector3(Mathf.Sin(p.Yaw), 0f, Mathf.Cos(p.Yaw));
            yaw = math.atan2(forward.x, forward.z);
        }

        /// <summary>
        /// The six attach points over the hull box: feet on the tank's surface found by rays down onto its colliders
        /// (the hull box's top when none answer); the turret's on its roof, in the turret's space.
        /// </summary>
        private void MeasurePoints()
        {
            Vector3 c = _hullCenter;
            Vector3 h = _hullHalf;
            Set(HordeAttachPoint.FrontLeft, new Vector3(c.x - 0.45f * h.x, 0f, c.z + 0.78f * h.z), math.PI);
            Set(HordeAttachPoint.FrontRight, new Vector3(c.x + 0.45f * h.x, 0f, c.z + 0.78f * h.z), math.PI);
            Set(HordeAttachPoint.Left, new Vector3(c.x - 0.82f * h.x, 0f, c.z - 0.15f * h.z), math.PI * 0.5f);
            Set(HordeAttachPoint.Right, new Vector3(c.x + 0.82f * h.x, 0f, c.z - 0.15f * h.z), -math.PI * 0.5f);
            Set(HordeAttachPoint.Rear, new Vector3(c.x, 0f, c.z - 0.85f * h.z), 0f);

            ref Point top = ref _points[(int)HordeAttachPoint.Turret];
            top.OnTurret = _turret != null;
            top.Yaw = 0f;
            if (_turret != null)
            {
                Vector3 world = _turret.TransformPoint(new Vector3(0f, 0f, -0.25f));
                float y;
                if (_turretSkin != null && _turretSkin.TryGetTop(world, out Vector3 roof))
                    y = roof.y;
                else
                {
                    y = SurfaceY(world, _turret, out bool hit);
                    if (!hit)
                        y = TurretTop();
                }
                top.Local = _turret.InverseTransformPoint(new Vector3(world.x, y, world.z));
            }
            else
            {
                top.Local = new Vector3(c.x, c.y + h.y, c.z - 0.2f * h.z);
            }

            // More places than the six (the cockroaches, the user: they cover the whole tank): a grid over the deck, the
            // turret's roof included, each facing out from the middle a little askew, in a scattered order.
            int extra = _capacity - MAX_RIDERS;
            if (extra <= 0)
                return;
            int columns = Mathf.Max(3, Mathf.CeilToInt(Mathf.Sqrt(extra * h.x / Mathf.Max(h.z, 0.1f))));
            int rows = Mathf.Max(3, Mathf.CeilToInt(extra / (float)columns));
            int n = MAX_RIDERS;
            var order = new System.Collections.Generic.List<Vector2>(columns * rows);
            for (int r = 0; r < rows; r++)
                for (int col = 0; col < columns; col++)
                    order.Add(new Vector2(
                        Mathf.Lerp(-0.85f, 0.85f, columns > 1 ? col / (float)(columns - 1) : 0.5f),
                        Mathf.Lerp(-0.92f, 0.92f, rows > 1 ? r / (float)(rows - 1) : 0.5f)));
            var shuffle = new Unity.Mathematics.Random(0x5EEDu);
            for (int i = order.Count - 1; i > 0; i--)
            {
                int j = shuffle.NextInt(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
            foreach (Vector2 g in order)
            {
                if (n >= _capacity)
                    break;
                var local = new Vector3(c.x + g.x * h.x, 0f, c.z + g.y * h.z);
                float yaw = math.atan2(-g.x, -g.y) + shuffle.NextFloat(-0.6f, 0.6f); // facing in, as the six do
                Set((HordeAttachPoint)n, local, yaw);
                n++;
            }
        }

        // A seat at (local.x, local.z) of the hull box, facing yaw (in the tank's space): on the armour itself - the top of
        // the hull's or the turret's voxels there, whichever is higher; a seat on the turret is kept in the turret's space
        // (the user: those on the turret turn with it). With no skin there, the colliders' top, else the hull box's.
        private void Set(HordeAttachPoint point, Vector3 local, float yaw)
        {
            Vector3 world = _tank.TransformPoint(new Vector3(local.x, _hullCenter.y, local.z));
            bool onTurret = false;
            float y = float.MinValue;
            // Past the armour's edge (the hull box takes in the tracks and the wheels): in towards the middle, a voxel's
            // width at a time, till there is armour under it (the user: some hung in the air).
            if (_hullSkin != null)
            {
                Vector3 middle = _tank.TransformPoint(new Vector3(_hullCenter.x, _hullCenter.y, _hullCenter.z));
                for (int step = 0; step < EDGE_STEPS; step++)
                {
                    if (_hullSkin.TryGetTop(world, out Vector3 deck))
                    {
                        y = deck.y;
                        break;
                    }
                    Vector3 inward = middle - world;
                    inward.y = 0f;
                    if (inward.sqrMagnitude < EDGE_STEP * EDGE_STEP)
                        break;
                    world += inward.normalized * EDGE_STEP;
                }
            }
            if (_turretSkin != null && _turretSkin.TryGetTop(world, out Vector3 roof) && roof.y > y)
            {
                y = roof.y;
                onTurret = _turret != null;
            }
            if (y == float.MinValue)
            {
                y = SurfaceY(world, null, out bool hit);
                if (!hit)
                    y = _tank.TransformPoint(new Vector3(0f, _hullCenter.y + _hullHalf.y, 0f)).y;
            }

            Vector3 feet = new(world.x, y, world.z);
            Vector3 facing = _tank.rotation * new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            Transform parent = onTurret ? _turret : _hull != null ? _hull : _tank;
            Vector3 inParent = Quaternion.Inverse(parent.rotation) * facing;
            ref Point p = ref _points[(int)point];
            p.Local = parent.InverseTransformPoint(feet);
            p.Yaw = math.atan2(inParent.x, inParent.z);
            p.OnTurret = onTurret;
        }

        // ------------------------------------------------------------------ scurriers

        /// <summary>
        /// A scurrier's step: a dash to a spot on the deck, a short stop, a dash on somewhere else (the user: they run to
        /// and fro over the seated ones). Its feet are on the armour's top there plus a layer: on their backs.
        /// </summary>
        private void Scurry(ref Rider r, float dt, out float3 feet, out float yaw)
        {
            if (r.State != HordeRiderState.Leaping)
            {
                if (r.Pause > 0f)
                {
                    r.Moving = false;
                    r.Pause -= dt;
                    if (r.Pause <= 0f)
                    {
                        r.Goal = DeckSpot(r.Spot, SCURRY_REACH);
                        r.Speed = _random.NextFloat(SCURRY_SPEED_MIN, SCURRY_SPEED_MAX);
                    }
                }
                else
                {
                    float2 d = r.Goal - r.Spot;
                    float left = math.length(d);
                    float step = r.Speed * dt;
                    if (left <= step)
                    {
                        r.Spot = r.Goal;
                        r.Moving = false;
                        r.Pause = _random.NextFloat(SCURRY_PAUSE_MIN, SCURRY_PAUSE_MAX);
                    }
                    else
                    {
                        r.Way = d / left;
                        r.Spot += r.Way * step;
                        r.Moving = true;
                    }
                }
            }

            feet = ScurryFeet(r.Spot);
            Transform frame = _hull != null ? _hull : _tank;
            float2 way = math.lengthsq(r.Way) > 1e-6f ? r.Way : new float2(0f, 1f);
            Vector3 forward = frame != null ? frame.rotation * new Vector3(way.x, 0f, way.y) : new Vector3(way.x, 0f, way.y);
            yaw = math.atan2(forward.x, forward.z);
        }

        /// <summary>The feet over a deck spot (the hull's space, xz): the armour's top there (the turret's where it is higher) and a layer.</summary>
        private float3 ScurryFeet(float2 spot)
        {
            Transform frame = _hull != null ? _hull : _tank;
            if (frame == null)
                return float3.zero;
            Vector3 world = frame.TransformPoint(new Vector3(spot.x, _hullCenter.y + _hullHalf.y, spot.y));
            float y = world.y;
            bool any = false;
            if (_hullSkin != null && _hullSkin.TryGetTop(world, out Vector3 deck))
            {
                y = deck.y;
                any = true;
            }
            if (_turretSkin != null && _turretSkin.TryGetTop(world, out Vector3 roof) && (!any || roof.y > y))
                y = roof.y;
            return new float3(world.x, y + SCURRY_LAYER, world.z);
        }

        /// <summary>A spot on the deck within <paramref name="reach"/> of <paramref name="from"/> with armour under it (the middle when none is found).</summary>
        private float2 DeckSpot(float2 from, float reach)
        {
            Transform frame = _hull != null ? _hull : _tank;
            float2 c = new(_hullCenter.x, _hullCenter.z);
            float2 half = new float2(_hullHalf.x, _hullHalf.z) * 0.85f;
            if (math.lengthsq(from) < 1e-6f)
                from = c;
            for (int tries = 0; tries < 6; tries++)
            {
                float2 spot = math.clamp(from + _random.NextFloat2Direction() * _random.NextFloat(0.3f, reach), c - half, c + half);
                if (frame == null || _hullSkin == null)
                    return spot;
                Vector3 world = frame.TransformPoint(new Vector3(spot.x, _hullCenter.y, spot.y));
                if (_hullSkin.TryGetTop(world, out _))
                    return spot;
            }
            return c;
        }

        private bool SkinReady() => _hullSkin != null && _hullSkin.SolidCount > 0;

        /// <summary>The voxel skin right under a visual part (its own "Voxels" body, not a wheel's or the gun's).</summary>
        private static VoxelBody SkinOf(Transform part)
        {
            if (part == null)
                return null;
            for (int i = 0; i < part.childCount; i++)
                if (part.GetChild(i).TryGetComponent(out VoxelBody body))
                    return body;
            return null;
        }

        /// <summary>Highest point of the tank's colliders (of <paramref name="under"/> only, when given) under a ray down through <paramref name="world"/>.</summary>
        private float SurfaceY(Vector3 world, Transform under, out bool hit)
        {
            hit = false;
            float best = float.MinValue;
            var ray = new Ray(new Vector3(world.x, world.y + 6f, world.z), Vector3.down);
            Transform root = under != null ? under : _tank;
            foreach (Collider collider in root.GetComponentsInChildren<Collider>())
            {
                if (collider.isTrigger || !collider.enabled)
                    continue;
                if (!collider.Raycast(ray, out RaycastHit h, 12f) || h.point.y <= best)
                    continue;
                best = h.point.y;
                hit = true;
            }

            return best;
        }

        private float TurretTop()
        {
            float top = _turret.position.y;
            foreach (Renderer r in _turret.GetComponentsInChildren<Renderer>())
                top = Mathf.Max(top, r.bounds.max.y);
            return top;
        }

        // ------------------------------------------------------------------ states

        private HordeClip ClipOf(HordeRiderState state)
        {
            switch (state)
            {
                case HordeRiderState.Leaping:
                    return _options.leapClip.count > 0 ? _options.leapClip : _run;
                case HordeRiderState.Tearing:
                    return _options.tearClip.count > 0 ? _options.tearClip : _attack;
                case HordeRiderState.ShakenOff:
                    return _options.fallClip.count > 0 ? _options.fallClip : _idle;
                default:
                    return _options.clingClip.count > 0 ? _options.clingClip : _idle;
            }
        }

        private static void SetState(ref Rider r, HordeRiderState state)
        {
            HordeRiderState previous = r.State;
            r.State = state;
            r.StateTime = 0f;
            HordeRiderInfo info = Info(r, state);
            info.Previous = previous;
            HordeRiderEvents.RaiseStateChanged(info);
        }

        private static HordeRiderInfo Info(in Rider r, HordeRiderState state) => new()
        {
            Slot = r.Slot,
            Version = r.Version,
            Kind = r.Kind,
            State = state,
            Previous = r.State,
            Point = r.Point,
            Feet = r.Feet,
            Heading = r.Heading,
            StateTime = r.StateTime,
            Grip = r.Grip,
            Cause = r.Cause
        };
    }
}
