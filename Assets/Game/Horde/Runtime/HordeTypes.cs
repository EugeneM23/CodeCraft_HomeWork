using System;
using System.Runtime.InteropServices;
using Unity.Mathematics;

namespace Game.Horde
{
    /// <summary>What a monster slot is doing.</summary>
    public enum HordeState : byte
    {
        /// <summary>The slot is empty (on the free list).</summary>
        Free = 0,
        /// <summary>Walking (or standing) toward the tank.</summary>
        Walk = 1,
        /// <summary>At the hull, clawing it.</summary>
        Attack = 2,
        /// <summary>Killed this step; freed when the step is completed.</summary>
        Dying = 3,
        /// <summary>Rising out of a burrow: stands, can be crushed and hurt, walks when its time is up.</summary>
        Emerging = 4,
        /// <summary>
        /// On the tank (leaping onto it, clinging, tearing at it, or falling off): placed every frame from outside
        /// (<see cref="HordeSimulation.SetRidePose"/>), not steered, crushed, shoved or drawn by the step; takes hits and
        /// blasts and dies as usual.
        /// </summary>
        Riding = 5,
        /// <summary>
        /// Knocked down by the tank driving into it (faster than the crush speed): plays the fall, lies, does not steer, bite
        /// or shoot. The hull dragging over it pops it once it is under the hull (a crush); left lying too long
        /// (<see cref="HordeSettings.KnockLie"/>) it dies there (<see cref="HordeDeathCause.Fell"/>) and stays as a corpse.
        /// </summary>
        Knocked = 6,
        /// <summary>
        /// Jumping down out of a hole in a house (HouseZombies): born in the opening at its storey's height, it flies on with
        /// its velocity (outward, StateTime the up speed) under gravity; on the ground it walks. No steering, bite or crush.
        /// </summary>
        Dropping = 7
    }

    /// <summary>Which states are a live monster (walking, attacking, emerging or riding the tank).</summary>
    public static class HordeStates
    {
        public static bool IsLive(HordeState state) =>
            state == HordeState.Walk || state == HordeState.Attack || state == HordeState.Emerging || state == HordeState.Riding
            || state == HordeState.Knocked || state == HordeState.Dropping;
    }

    /// <summary>How a kind fights: at the hull, or from a distance with shots.</summary>
    public enum HordeTactic : byte
    {
        /// <summary>To the tank over the flow field with the crowd, claws the hull.</summary>
        Melee = 0,
        /// <summary>Walks with the crowd until the hull is in range and in sight, stands and shoots; backs off when the tank closes in.</summary>
        Ranged = 1
    }

    /// <summary>
    /// One kind of monster (a row of the simulation's kind table): body, health, look scale and attack. Speeds in m/s,
    /// distances in m, damage in health points (before the per-monster damage scale).
    /// </summary>
    public struct HordeKind
    {
        public float Speed;
        /// <summary>Body radius: the hull reach and the crush box are padded by it.</summary>
        public float Radius;
        /// <summary>Health of a fresh monster (before the spawn's health scale).</summary>
        public float Health;
        /// <summary>Scale of the model (the culling sphere, the mouth height and the emerging depth follow it).</summary>
        public float RenderScale;
        /// <summary>The model starts this far under the ground when it emerges.</summary>
        public float EmergeDepth;
        public HordeTactic Tactic;
        /// <summary>Melee: damage per second at the hull (a steady bite).</summary>
        public float BiteDps;
        /// <summary>Melee: damage of one blow at the hull, every <see cref="HitInterval"/> s (on top of the bite).</summary>
        public float HitDamage;
        public float HitInterval;
        /// <summary>Ranged: damage of one shot.</summary>
        public float ShotDamage;
        /// <summary>Ranged: seconds between shots.</summary>
        public float ShotInterval;
        /// <summary>Ranged: farthest shot, m (from the tank's centre).</summary>
        public float ShotRange;
        /// <summary>Ranged: horizontal speed of a shot, m/s (the arc's height follows from it).</summary>
        public float ShotSpeed;
        /// <summary>Ranged: it stops this close to the tank's centre when the hull is in sight.</summary>
        public float StopDistance;
        /// <summary>Ranged: closer than this it walks away from the tank.</summary>
        public float BackOff;
        /// <summary>The tank's hull crushes it.</summary>
        public bool Crushable;
        /// <summary>Crushed only at or below this share of its full health (0: always; the big one: 0.25).</summary>
        public float CrushBelowHealth;

        /// <summary>
        /// Stop-and-go (the cockroaches, the user: twitchy, repulsive): 0 runs evenly; 1 dashes and freezes in turn, each
        /// one on its own beat.
        /// </summary>
        public float Jerk;

        /// <summary>
        /// Climbs (the cockroaches, the user): m/s up and down a wall. 0: walks the grid's step rule (a house is a block it
        /// goes round). A climber goes up any rise it runs into, over the roof and down the other side, belly to the wall.
        /// </summary>
        public float ClimbSpeed;

        /// <summary>
        /// Climbers only: the share of them that, with no place at the hull, run straight at the tank over whatever stands in
        /// the way (houses) instead of round it along the flow field (the user: the swarm pours over the houses).
        /// </summary>
        public float Overrun;

        /// <summary>
        /// The share of the kind that snake along (the cockroaches, the user): the way swings side to side, each on its own
        /// beat, on the ground (not up a wall). 0: all run straight.
        /// </summary>
        public float Weave;

        /// <summary>The crawler's speed, m/s: the zombie run's root speed at the crawler's size (see <see cref="Crawler"/>).</summary>
        public const float CRAWLER_SPEED = 3.554f;

        /// <summary>The young Regax (GDD §5): small, fast, bites.</summary>
        public static HordeKind Crawler => new()
        {
            // The zombie's run clip's own root speed at this render scale (ZombieHordeArtConfig.runClipSpeed 8.88 × 0.4, the 2.08 m zombie):
            // it plays at 1x, the feet do not slide (the user). Was 6.5 (the old walk played 2.4 times over, sliding), then 4.86 for the 2.85 m zombie, 3.645 for the 2.14 m one, 2.734 for the 1.6 m one.
            Speed = CRAWLER_SPEED,
            Radius = 0.35f,
            Health = 20f,
            RenderScale = 0.4f,
            EmergeDepth = 1.1f,
            Tactic = HordeTactic.Melee,
            BiteDps = 6f,
            Crushable = true
        };

        /// <summary>The spitter (GDD §5): a shooter in the crowd, acid 15 every 3 s up to 20 m.</summary>
        public static HordeKind Spitter => new()
        {
            Speed = 3.5f,
            Radius = 0.5f,
            Health = 50f,
            RenderScale = 0.7f,
            EmergeDepth = 1.9f,
            Tactic = HordeTactic.Ranged,
            ShotDamage = 15f,
            ShotInterval = 3f,
            ShotRange = 20f,
            ShotSpeed = 14f,
            StopDistance = 17f,
            BackOff = 9f,
            Crushable = true
        };

        /// <summary>The big Regax of arena 5: the crowd's logic at full size, heavy blows, crushed only when beaten down to a quarter.</summary>
        public static HordeKind Brute => new()
        {
            Speed = 6f,
            Radius = 1.2f,
            Health = 1800f,
            RenderScale = 1f,
            EmergeDepth = 2.7f,
            Tactic = HordeTactic.Melee,
            HitDamage = 40f,
            HitInterval = 1.2f,
            Crushable = true,
            CrushBelowHealth = 0.25f
        };

        /// <summary>A melee kind with the speed, radius, health and bite of <paramref name="settings"/>.</summary>
        public static HordeKind FromSettings(in HordeSettings settings) => new()
        {
            Speed = settings.Speed,
            Radius = settings.Radius,
            Health = settings.Health,
            RenderScale = 1f,
            EmergeDepth = 2.6f,
            Tactic = HordeTactic.Melee,
            BiteDps = settings.AttackDps,
            Crushable = true
        };
    }

    /// <summary>Why a monster died.</summary>
    public enum HordeDeathCause : byte
    {
        Crushed = 1,
        Explosion = 2,
        /// <summary>Killed through <see cref="HordeSimulation.Kill"/>.</summary>
        Killed = 3,
        /// <summary>Health used up by direct hits (<see cref="HordeSimulation.Damage"/>).</summary>
        Damaged = 4,
        /// <summary>Knocked down by the tank and left lying (<see cref="HordeState.Knocked"/>): a corpse, no burst.</summary>
        Fell = 5
    }

    /// <summary>Tuning of the horde. Speeds in m/s, angles in radians, damage in health points.</summary>
    public struct HordeSettings
    {
        /// <summary>Walking speed before the per-monster jitter.</summary>
        public float Speed;
        /// <summary>Per-monster speed scale is 1 ± this.</summary>
        public float SpeedJitter;
        /// <summary>Body radius: the hull reach and the crush box are padded by it.</summary>
        public float Radius;
        /// <summary>Neighbours closer than this push each other apart.</summary>
        public float SeparationRadius;
        /// <summary>Push speed at zero distance, m/s.</summary>
        public float SeparationStrength;
        /// <summary>Neighbours read per monster at most (the rest of a dense crowd is ignored).</summary>
        public int MaxNeighbours;
        /// <summary>Max turn rate, rad/s.</summary>
        public float TurnRate;
        /// <summary>How fast the velocity follows the wish, 1/s.</summary>
        public float Acceleration;
        /// <summary>Monsters slow down over this distance from the hull.</summary>
        public float SlowRadius;
        /// <summary>Gap to the hull at which a monster attacks.</summary>
        public float AttackReach;
        /// <summary>Damage per second of one attacking monster.</summary>
        public float AttackDps;
        /// <summary>
        /// Tank speed above which a monster inside the hull box is crushed. The default is for the simulation alone (its
        /// tests); the game sets the player's vehicle's own threshold every frame (HordeBehaviour.CrushSpeedOf).
        /// </summary>
        public float CrushSpeed;
        /// <summary>Seconds a knocked-down monster (<see cref="HordeState.Knocked"/>) lies before it dies there, if the hull never rolls onto it.</summary>
        public float KnockLie;
        /// <summary>Health of a fresh monster.</summary>
        public float Health;
        /// <summary>Monsters within this distance of the tank count as "near" (audio density).</summary>
        public float NearRadius;
        /// <summary>Walking speed the run clip was authored for: the clip plays at speed / this.</summary>
        public float RunClipSpeed;
        /// <summary>
        /// Speed the crawl clip was authored for (its root speed at render scale 1): a crawling monster moves at its kind's
        /// speed × this / <see cref="RunClipSpeed"/>, and plays the clip at speed / this.
        /// </summary>
        public float CrawlClipSpeed;
        /// <summary>Share of the crawlers (kind 0) that crawl on the ground instead of running, chosen at spawn (0: none).</summary>
        public float CrawlShare;
        /// <summary>Seconds a monster spawned with <c>emerge</c> rises out of the ground before it walks.</summary>
        public float EmergeTime;
        /// <summary>
        /// Height of the model over the Regax's at the same render scale (<c>HordeArtConfig.bodyScale</c>): the mouth,
        /// chest, aim point, culling sphere and emerging depth were set for the Regax and follow it.
        /// </summary>
        public float BodyScale;
        /// <summary>
        /// Melee monsters of the crowd's size take places on a ring round the hull (<see cref="HordeHullRing"/>), one body
        /// each, and stand there to attack; the ones that find no free place wait a body further out. Off: every monster
        /// presses at the hull's middle (the old crowd).
        /// </summary>
        public bool HullSlots;
        /// <summary>A melee monster takes a place on the ring this close to the hull, m (and gives it up a little further out).</summary>
        public float SlotRange;
        /// <summary>Places on the ring are this many bodies (2 × <see cref="Radius"/>) wide.</summary>
        public float SlotSpacing;
        /// <summary>
        /// Share of an overlap of two bodies (their radii added) taken back in one step: bodies do not walk through each
        /// other, whatever the wish and the separation say.
        /// </summary>
        public float ContactStiffness;
        /// <summary>
        /// Straight at the tank wherever the way there is clear for <see cref="StraightLook"/> m on the grid and the flow field's way
        /// is within 50° of it; off: the flow field's way. Its eight ways run a crowd on open ground at 45° onto the line through
        /// the target and on in one file (the user: the ones over the wall pooled behind it instead of running to the target).
        /// </summary>
        public bool StraightWhenClear;
        public float StraightLook;

        public static HordeSettings Default => new HordeSettings
        {
            Speed = 4.5f,
            SpeedJitter = 0.2f,
            Radius = 0.6f,
            SeparationRadius = 1.4f,
            SeparationStrength = 3f,
            MaxNeighbours = 10,
            TurnRate = 6f,
            Acceleration = 6f,
            SlowRadius = 3f,
            AttackReach = 0.5f,
            AttackDps = 2f,
            CrushSpeed = 1.5f,
            KnockLie = 3f,
            Health = 100f,
            NearRadius = 15f,
            RunClipSpeed = 5f,
            CrawlClipSpeed = 2f,
            CrawlShare = 0f,
            EmergeTime = 1f,
            BodyScale = 1f,
            HullSlots = true,
            SlotRange = 5f,
            SlotSpacing = 1.1f,
            ContactStiffness = 0.6f,
            StraightWhenClear = false,
            StraightLook = 12f
        };
    }

    /// <summary>The tank as the horde sees it: an oriented box and its velocity.</summary>
    public struct HordeTank
    {
        public bool Present;
        /// <summary>World centre of the hull box.</summary>
        public float3 Center;
        public quaternion Rotation;
        public float3 HalfExtents;
        public float3 Velocity;
    }

    /// <summary>A blast: monsters within <see cref="Radius"/> take <see cref="Damage"/> at the centre, falling to Damage × <see cref="MinFactor"/> at the edge.</summary>
    public struct HordeAreaDamage
    {
        public float3 Center;
        public float Radius;
        public float Damage;
        public float MinFactor;
        /// <summary>Knockback: monsters are shoved this far out from the centre (less toward the edge), where the grid lets them.</summary>
        public float Push;
    }

    /// <summary>One death, for the game side (corpses, blood, rewards, sound).</summary>
    public struct HordeDeathEvent
    {
        public int Index;
        public float3 Position;
        public float Heading;
        public HordeDeathCause Cause;
        /// <summary>Row of the kind table.</summary>
        public byte Kind;
    }

    /// <summary>Damage to one monster, for the next step (a weapon's hit).</summary>
    public struct HordeHit
    {
        public int Index;
        /// <summary>Generation of the slot when the hit was queued: a hit on a slot reused since is dropped.</summary>
        public int Version;
        public float Damage;
    }

    /// <summary>A shot a ranged monster fired this step: from the mouth toward the hull's centre.</summary>
    public struct HordeShot
    {
        public float3 Origin;
        public float3 Target;
        public float Damage;
        public float Speed;
    }

    /// <summary>A shot in flight (ballistic).</summary>
    public struct HordeProjectile
    {
        public float3 Position;
        public float3 Velocity;
        public float Damage;
        public float Age;
    }

    public enum HordeShotEventType : byte
    {
        Fired = 0,
        HitTank = 1,
        HitGround = 2
    }

    /// <summary>What happened to the shots in a step (sound, splashes).</summary>
    public struct HordeShotEvent
    {
        public float3 Position;
        public HordeShotEventType Type;
    }

    /// <summary>
    /// Per-instance data of the crowd draw (32 bytes; the shader's <c>HordeInstance</c>).
    /// <c>PositionHeading</c>: feet position and yaw (0 faces +Z).
    /// <c>Animation</c>: VAT rows of the two frames to blend, the blend, and the kind (not read by the shader);
    /// for corpses the birth time.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HordeInstance
    {
        public const int STRIDE = 32;

        public float4 PositionHeading;
        public float4 Animation;

        /// <summary>
        /// Animation.w of a monster: its kind row in the whole part (the sort reads (int)w), its own seed in the fraction -
        /// HordeVAT takes its tint and its size from it, kept 0.01..0.99 so 0 still means none. The same slot gives the
        /// same seed wherever it is drawn (the crowd, the riders: the user saw a cockroach change size as it leapt on).
        /// </summary>
        public static float KindAndSeed(int kindRow, int slot) =>
            kindRow + 0.01f + 0.98f * math.frac(slot * 0.6180339887f + 0.137f);

        /// <summary>A pitch step of <see cref="HeadingAndPitch"/>: a quarter turn in this many.</summary>
        public const float PITCH_STEPS = 64f;

        /// <summary>The heading's room in <see cref="HeadingAndPitch"/>: the pitch goes in whole multiples of it.</summary>
        public const float PITCH_PACK = 1000f;

        /// <summary>
        /// PositionHeading.w of a climber (a cockroach up a wall): its yaw plus its pitch (+ nose up, a quarter turn at most)
        /// in whole steps of <see cref="PITCH_PACK"/>; HordeVAT unpacks it. A level one keeps its plain yaw.
        /// </summary>
        public static float HeadingAndPitch(float heading, float pitch)
        {
            float steps = math.round(math.clamp(pitch / (math.PI * 0.5f), -1f, 1f) * PITCH_STEPS);
            return heading + steps * PITCH_PACK;
        }
    }

    /// <summary>A clip in the VAT texture: <c>count</c> rows from <c>start</c>, played at <c>frameRate</c>.</summary>
    [Serializable]
    public struct HordeClip
    {
        public int start;
        public int count;
        public float frameRate;
        public bool loop;

        /// <summary>The two rows to blend at <paramref name="time"/> seconds, and the blend.</summary>
        public float3 Sample(float time)
        {
            if (count <= 1)
                return new float3(start, start, 0f);
            float f = time * frameRate;
            int last = loop ? count : count - 1;
            f = loop ? f - math.floor(f / last) * last : math.min(f, last);
            int a = (int)math.floor(f);
            int b = a + 1;
            if (b >= count)
                b = loop ? 0 : count - 1;
            if (a >= count)
                a = count - 1;
            return new float3(start + a, start + b, f - math.floor(f));
        }
    }

    /// <summary>
    /// Shape of a <see cref="HordeNavGrid"/>: which world rect it covers, how fine, and how it reads
    /// the ground.
    /// </summary>
    public struct HordeNavGridSettings
    {
        public const float DEFAULT_CELL_SIZE = 0.5f;
        public const float DEFAULT_MAX_STEP = 0.6f;
        public const int LAYER_DEFAULT = 0;
        public const int LAYER_GROUND = 3;

        /// <summary>World XZ of the grid's min corner.</summary>
        public float2 Origin;
        /// <summary>Cells along X and Z.</summary>
        public int2 Size;
        /// <summary>Side of a square cell, metres.</summary>
        public float CellSize;
        /// <summary>World Y the downward rays start from: above the tallest thing to stand on.</summary>
        public float RayTop;
        /// <summary>How far down the rays look.</summary>
        public float RayLength;
        /// <summary>Largest height difference a walker climbs between neighbour cells.</summary>
        public float MaxStep;
        /// <summary>Layers that count as something to stand on (Ground and Default by default).</summary>
        public int LayerMask;

        /// <summary>Settings that cover the world rect <paramref name="min"/>..<paramref name="max"/> (XZ).</summary>
        public static HordeNavGridSettings Cover(float2 min, float2 max, float cellSize = DEFAULT_CELL_SIZE,
            float rayTop = 30f, float rayLength = 60f)
        {
            int2 size = (int2)math.ceil((max - min) / cellSize);
            return new HordeNavGridSettings
            {
                Origin = min,
                Size = math.max(size, 1),
                CellSize = cellSize,
                RayTop = rayTop,
                RayLength = rayLength,
                MaxStep = DEFAULT_MAX_STEP,
                LayerMask = (1 << LAYER_GROUND) | (1 << LAYER_DEFAULT)
            };
        }
    }

    /// <summary>What a <see cref="HordePathfinder"/> search found.</summary>
    public enum HordePathStatus
    {
        /// <summary>No search finished yet.</summary>
        None,
        /// <summary>The path reaches the goal.</summary>
        Found,
        /// <summary>The goal is cut off; the path leads to the reachable cell closest to it.</summary>
        Partial,
        /// <summary>The start is outside the grid or on a cell with no ground.</summary>
        Failed
    }
}
