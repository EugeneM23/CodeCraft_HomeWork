using Atomic.Elements;
using Atomic.Entities;
using Game.Horde;
using Unity.Mathematics;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Rules of the horde (<see cref="HordeBehaviour"/> is the bridge to its Burst simulation): the simulation made from
    /// the level's options and the baked art, where and how many monsters come (far from the tank, the kept population,
    /// the ones asked for), the crush threshold of the player's vehicle, the bites and acid on it by whole points, when the
    /// flow field is rebuilt, the player's vehicle and its hull box, the deaths reported to the game. The state stays with
    /// the behaviour and comes in as parameters. Allocates nothing per frame (making a simulation and measuring a hull do:
    /// events).
    /// </summary>
    public static class HordeUseCase
    {
        /// <summary>
        /// No speed reaches it: the threshold while the player's vehicle does not crush (or there is none). Finite, so
        /// the step's comparison holds under any Burst float mode.
        /// </summary>
        public const float NO_CRUSH = float.MaxValue;

        /// <summary>The flow field to the tank is rebuilt at most this often, s.</summary>
        public const float FLOW_INTERVAL = 0.2f;

        /// <summary>Random cells tried for one monster spawned far from the tank.</summary>
        public const int SPAWN_TRIES = 8;

        /// <summary>Spawn cells higher than this over the lowest ground are roofs and rubble, not ground.</summary>
        public const float SPAWN_MAX_HEIGHT = 1f;

        /// <summary>
        /// A part farther than this from the tank's root is not part of the hull (m): at the sandbox's load a hull part
        /// still stood at the world's origin for a frame, and the box stretched 35 m to it (the crowd clawed at the air).
        /// </summary>
        public const float HULL_REACH = 6f;

        /// <summary>No cell: the flow field has not been seeded anywhere yet.</summary>
        public static readonly int2 NO_CELL = new(int.MinValue, int.MinValue);

        // ------------------------------------------------------------------ crush

        /// <summary>
        /// The crush threshold of <paramref name="vehicle"/>: its <see cref="TankCrushBehaviour.MinSpeed"/>, which the
        /// loadout (tracks) sets, so the horde is crushed at the same speed as the entity enemies. A vehicle without
        /// it, or none, crushes nothing (<see cref="NO_CRUSH"/>). Allocates nothing.
        /// </summary>
        public static float CrushSpeedOf(IEntity vehicle) =>
            vehicle != null && vehicle.TryGetBehaviour(out TankCrushBehaviour crush) ? crush.MinSpeed : NO_CRUSH;

        /// <summary>
        /// The next step crushes at the player's vehicle's threshold (<see cref="CrushSpeedOf"/>): read every frame, as
        /// the loadout may change it mid-run; a simulation made for a new arena starts at <see cref="NO_CRUSH"/>.
        /// </summary>
        public static void SyncCrushSpeed(HordeSimulation simulation, IEntity vehicle)
        {
            float speed = CrushSpeedOf(vehicle);
            HordeSettings settings = simulation.Settings;
            if (settings.CrushSpeed == speed)
                return;
            settings.CrushSpeed = speed;
            simulation.Settings = settings;
        }

        // ------------------------------------------------------------------ simulation

        /// <summary>The art's model height over the Regax's (<see cref="HordeSettings.BodyScale"/>).</summary>
        public static float BodyScaleOf(HordeArtConfig art) => art.bodyScale > 0f ? art.bodyScale : 1f;

        /// <summary>The art's body radius and bite reach over the kinds' (<see cref="HordeArtConfig.reachScale"/>).</summary>
        public static float ReachScaleOf(HordeArtConfig art) => art.reachScale > 0f ? art.reachScale : 1f;

        /// <summary>
        /// A simulation of the horde on <paramref name="grid"/> and <paramref name="flow"/>: the options' tuning at the
        /// art's size and clip speeds, its kinds, clips and the melee monsters' crowd rules (<paramref name="rules"/>,
        /// compiled here the first time). Slots start at generation <paramref name="versionBase"/>. Allocates.
        /// </summary>
        public static HordeSimulation CreateSimulation(HordeOptions options, HordeArtConfig art, HordeNavGrid grid,
            HordeFlowField flow, int versionBase, ref global::AIKit.Crowd.CrowdRuleTable rules)
        {
            HordeSettings settings = options.ToSettings();
            settings.BodyScale = BodyScaleOf(art);
            if (art.runClipSpeed > 0f)
                settings.RunClipSpeed = art.runClipSpeed;
            // A share of the crawlers crawls (the art's crawl row, at its root speed); none when the art has no crawl row.
            bool crawlRow = art.crawl.count > 0 && art.crawlClipSpeed > 0f;
            settings.CrawlClipSpeed = crawlRow ? art.crawlClipSpeed : settings.RunClipSpeed;
            settings.CrawlShare = crawlRow ? options.crawlShare : 0f;
            // A bigger model reaches, pushes and is pushed further (HordeArtConfig.reachScale).
            float reach = ReachScaleOf(art);
            settings.Radius *= reach;
            settings.AttackReach *= reach;
            settings.SeparationRadius = math.min(settings.SeparationRadius * reach, HordeSimulation.HASH_CELL);
            var simulation = new HordeSimulation(options.capacity, grid, flow, settings, 1, versionBase);
            rules ??= HordeCrowdRules.Compile();
            simulation.SetRules(rules);
            for (int row = 0; row < HordeKinds.COUNT; row++)
            {
                HordeKind kind = options.Kind(row);
                kind.Radius *= reach;
                // The crawler runs at the run clip's own root speed at its size (the skinned zombie's, its feet do not
                // slide), whatever speed a level's options carry: an inspector or an asset loaded before a size change
                // keeps an old one (4.86 for the 2.85 m zombie made the 1.6 m one run at twice the skinned one's pace).
                if (row == HordeKinds.CRAWLER && art.runClipSpeed > 0f)
                    kind.Speed = art.runClipSpeed * kind.RenderScale;
                simulation.SetKind(row, kind);
            }

            simulation.SetClips(art.run, art.attack, art.idle);
            if (art.crawl.count > 0)
                simulation.SetCrawlClip(art.crawl);
            if (art.fall.count > 0)
                simulation.SetFallClip(art.fall);
            return simulation;
        }

        /// <summary>Draw bounds of the horde over <paramref name="g"/>'s whole grid (and a margin).</summary>
        public static Bounds WorldBoundsOf(HordeNavGridSettings g)
        {
            float2 min = g.Origin;
            float2 max = g.Origin + (float2)g.Size * g.CellSize;
            return new Bounds(new Vector3((min.x + max.x) * 0.5f, g.RayTop - g.RayLength * 0.5f, (min.y + max.y) * 0.5f),
                new Vector3(max.x - min.x + 4f, g.RayLength + 4f, max.y - min.y + 4f));
        }

        /// <summary>The lowest ground of <paramref name="grid"/> (every fourth cell each way); 0 with no ground at all.</summary>
        public static float LowestGround(HordeNavGrid grid)
        {
            float lowest = float.MaxValue;
            int2 size = grid.Size;
            for (int z = 0; z < size.y; z += 4)
            for (int x = 0; x < size.x; x += 4)
            {
                var cell = new int2(x, z);
                if (grid.HasGround(cell))
                    lowest = math.min(lowest, grid.HeightOf(cell));
            }

            return lowest == float.MaxValue ? 0f : lowest;
        }

        /// <summary>
        /// Starts the next flow field to the tank when one is due: at most every <see cref="FLOW_INTERVAL"/> s while there is a
        /// tank, and only when the tank moved to another cell, the grid changed or there is no field yet.
        /// <paramref name="timer"/> and <paramref name="cell"/> (the cell of the last field) are the caller's.
        /// </summary>
        public static bool TryScheduleFlow(HordeFlowField flow, HordeNavGrid grid, in HordeTank tank, ref float timer,
            ref int2 cell, float deltaTime)
        {
            if (TimerUseCase.Elapse(ref timer, deltaTime, FLOW_INTERVAL) && tank.Present)
            {
                int2 at = grid.ClampCell(tank.Center);
                if (!flow.HasField || !math.all(at == cell) || flow.GridVersion != grid.Version)
                {
                    // Seeded from the ground under the hull: the centre cell alone may be a hole or a rubble top.
                    flow.Schedule(tank.Center, math.cmin(tank.HalfExtents.xz));
                    cell = at;
                    timer = 0f;
                    return true;
                }
            }

            return false;
        }

        // ------------------------------------------------------------------ spawn

        /// <summary>Spawns are not switched off (the debug panel's SpawnSwitch) and the horde has a simulation.</summary>
        public static bool CanSpawn(HordeSimulation simulation) => !SpawnSwitch.Off && simulation != null;

        /// <summary>
        /// Puts <paramref name="spawn"/> in the queue of asked-for monsters (<paramref name="count"/> of them in
        /// <paramref name="pending"/>), unless the queue is full or <paramref name="alive"/> (the live, the unreported dead
        /// and the queued) already fills the horde's <paramref name="capacity"/>.
        /// </summary>
        public static bool TryQueueSpawn(HordePendingSpawn[] pending, ref int count, in HordePendingSpawn spawn, int alive,
            int capacity)
        {
            if (count >= pending.Length)
                return false;
            if (alive >= capacity)
                return false;
            pending[count++] = spawn;
            return true;
        }

        /// <summary>
        /// The asked-for monsters go into the crowd (the step must not be running): on the ground under them, facing the
        /// tank; a house's stream walks at once and runs, one out of a house's hole jumps and falls; a big one is shown on
        /// the HUD (<see cref="HordeEliteUseCase.Appeared"/>). The queue is empty after.
        /// </summary>
        public static void SpawnPending(HordeSimulation simulation, HordeNavGrid grid, HordePendingSpawn[] pending,
            ref int count, in HordeTank tank, ref HordeEliteTrack elite)
        {
            for (int n = 0; n < count; n++)
            {
                HordePendingSpawn p = pending[n];
                if (p.Drop)
                {
                    // Out of a house's hole: its height kept, it jumps and falls (no grid snap: it is up in the wall).
                    simulation.SpawnDropping(p.Position, new float2(p.Jump.x, p.Jump.z), p.Jump.y, p.Row);
                    continue;
                }

                float3 at = p.Position;
                float h = grid.HeightAt(at);
                if (!float.IsNaN(h))
                    at.y = h;
                float2 toTank = tank.Present ? tank.Center.xz - at.xz : new float2(0f, 1f);
                int slot = simulation.Spawn(at, math.atan2(toTank.x, toTank.y), p.Row, p.HealthScale, p.DamageScale, !p.Walking);
                // Out of a house they all run (the user): no crawlers in the stream, whatever crawlShare says.
                if (slot >= 0 && p.Walking)
                    simulation.StopCrawling(slot);
                if (slot >= 0 && HordeKinds.IsElite(p.Row))
                    HordeEliteUseCase.Appeared(ref elite, slot, simulation.Version(slot));
            }

            count = 0;
        }

        /// <summary>
        /// Releases up to <paramref name="count"/> crawlers on walkable ground (not roofs: within
        /// <see cref="SPAWN_MAX_HEIGHT"/> of <paramref name="groundHeight"/>, reachable by the flow field) at least
        /// <paramref name="spawnDistance"/> from the tank, facing it. Returns how many found room; none while the first
        /// field to a tank is still running. Draws from <paramref name="random"/> (the caller's).
        /// </summary>
        public static int SpawnFar(HordeSimulation simulation, HordeNavGrid grid, HordeFlowField flow,
            ref Unity.Mathematics.Random random, int count, in HordeTank tank, float groundHeight, float spawnDistance)
        {
            if (!flow.HasField && tank.Present)
                return 0; // first field still running: no idea yet where the reachable ground is
            float minSq = spawnDistance * spawnDistance;
            int2 size = grid.Size;
            int spawned = 0;
            for (int n = 0; n < count; n++)
            {
                for (int attempt = 0; attempt < SPAWN_TRIES; attempt++)
                {
                    var cell = new int2(random.NextInt(0, size.x), random.NextInt(0, size.y));
                    if (!grid.HasGround(cell) || grid.HeightOf(cell) > groundHeight + SPAWN_MAX_HEIGHT)
                        continue;
                    if (flow.HasField && flow.IsUnreachable(cell))
                        continue;
                    float3 p = grid.CellCenter(cell);
                    p.xz += random.NextFloat2(-0.2f, 0.2f) * grid.CellSize;
                    if (tank.Present && math.distancesq(p.xz, tank.Center.xz) < minSq)
                        continue;
                    float2 toTank = tank.Present ? tank.Center.xz - p.xz : new float2(0f, 1f);
                    if (simulation.Spawn(p, math.atan2(toTank.x, toTank.y), HordeKinds.CRAWLER) < 0)
                        return spawned;
                    spawned++;
                    break;
                }
            }

            return spawned;
        }

        /// <summary>
        /// Tops the crowd up to <paramref name="population"/> (at most the capacity) far from the tank, at most
        /// <see cref="HordeOptions.spawnsPerFrame"/> a frame; nothing without a tank. Returns how many came.
        /// </summary>
        public static int KeepPopulation(HordeSimulation simulation, HordeNavGrid grid, HordeFlowField flow,
            ref Unity.Mathematics.Random random, in HordeTank tank, int population, float groundHeight, HordeOptions options)
        {
            int target = math.min(population, simulation.Capacity);
            int missing = target - simulation.AliveCount;
            if (missing > 0 && tank.Present)
                return SpawnFar(simulation, grid, flow, ref random, math.min(missing, options.spawnsPerFrame), tank, groundHeight,
                    options.spawnDistance);
            return 0;
        }

        /// <summary>Kills every live monster (the deaths go out with the next deaths as usual). The step must not be running.</summary>
        public static void KillAll(HordeSimulation simulation)
        {
            for (int i = 0; i < simulation.Capacity; i++)
                simulation.Kill(i);
        }

        // ------------------------------------------------------------------ the player's vehicle

        /// <summary>The player's vehicle (the player's character in the game context), or null.</summary>
        public static IEntity FindPlayerVehicle()
        {
            GameContext context = GameContext.Instance;
            return context != null && context.TryGetPlayerContext(out PlayerContext player)
                && player.TryGetCharacter(out IReactiveVariable<IEntity> character)
                ? character.Value
                : null;
        }

        /// <summary>The root transform of <paramref name="vehicle"/>: the component itself, else its Transform value; null without one.</summary>
        public static Transform TransformOf(IEntity vehicle) =>
            vehicle is Component component ? component.transform : vehicle.TryGetTransform(out Transform t) ? t : null;

        /// <summary>
        /// The hull box of <paramref name="vehicle"/> in <paramref name="root"/>'s space: the hull's renderers (turret and
        /// gun left out), else every solid collider, else a default box. An event: it allocates.
        /// </summary>
        public static void MeasureHull(IEntity vehicle, Transform root, out Vector3 center, out Vector3 half)
        {
            // Hull box: the hull's renderers (turret and gun left out), else every solid collider.
            var local = new Bounds();
            bool any = false;
            if (vehicle.TryGetHullVisual(out Transform hull) && hull != null)
            {
                // The turret sits under the hull's visual: left out, with all that is mounted on it (the searchlight and
                // its 26 m beam, the laser) - they stretched the box, and riders' seats hung in the air (the user).
                Transform turret = vehicle.TryGetTurretVisual(out Transform tv) ? tv : null;
                foreach (Renderer r in hull.GetComponentsInChildren<Renderer>())
                    if (turret == null || !r.transform.IsChildOf(turret))
                        any |= Encapsulate(root, ref local, any, r.transform, r.localBounds);
            }

            if (!any)
            {
                foreach (Collider c in root.GetComponentsInChildren<Collider>())
                {
                    if (c.isTrigger || !c.enabled)
                        continue;
                    if (c is BoxCollider box)
                        any |= Encapsulate(root, ref local, any, box.transform, new Bounds(box.center, box.size));
                    else if (c is MeshCollider mc && mc.sharedMesh != null)
                        any |= Encapsulate(root, ref local, any, mc.transform, mc.sharedMesh.bounds);
                }
            }

            if (!any)
                local = new Bounds(Vector3.up, new Vector3(3.5f, 2f, 6.5f));
            center = local.center;
            half = local.extents;
        }

        /// <summary>The tank as the step sees it this frame: its hull box in the world and its velocity. False: no tank.</summary>
        public static bool ReadPose(in HordeTankHull hull, out HordeTank tank)
        {
            tank = default;
            tank.Rotation = quaternion.identity;
            if (hull.Root == null)
                return false;

            tank.Present = true;
            tank.Center = hull.Root.TransformPoint(hull.Center);
            tank.Rotation = hull.Root.rotation;
            tank.HalfExtents = hull.Half;
            tank.Velocity = hull.Body != null ? hull.Body.linearVelocity : Vector3.zero;
            return true;
        }

        private static bool Encapsulate(Transform root, ref Bounds local, bool any, Transform from, Bounds bounds)
        {
            Vector3 c = bounds.center;
            Vector3 e = bounds.extents;
            if (root.InverseTransformPoint(from.TransformPoint(c)).magnitude > HULL_REACH)
                return false;
            for (int k = 0; k < 8; k++)
            {
                var corner = new Vector3((k & 1) == 0 ? -e.x : e.x, (k & 2) == 0 ? -e.y : e.y, (k & 4) == 0 ? -e.z : e.z);
                Vector3 p = root.InverseTransformPoint(from.TransformPoint(c + corner));
                if (!any && k == 0)
                    local = new Bounds(p, Vector3.zero);
                else
                    local.Encapsulate(p);
            }

            return true;
        }

        // ------------------------------------------------------------------ the game

        /// <summary>
        /// Registers <paramref name="source"/> with the level's <see cref="IEnemyTargets"/> once there is one (combat
        /// targets the horde through it). False while the level has none.
        /// </summary>
        public static bool TryRegisterTargets(HordeTargets source, out IEnemyTargets registry, out int id)
        {
            registry = null;
            id = -1;
            if (GameContext.TryGetInstance(out GameContext context) && context.TryGetEnemyTargets(out IEnemyTargets targets) && targets != null)
            {
                registry = targets;
                id = targets.Register(source);
                return true;
            }

            return false;
        }

        /// <summary>The level's feed of enemy deaths (<see cref="IEnemyDeaths"/>), or null.</summary>
        public static IEnemyDeaths FindDeathFeed()
        {
            GameContext.TryGetInstance(out GameContext context);
            IEnemyDeaths feed = null;
            if (context != null)
                context.TryGetEnemyDeaths(out feed);
            return feed;
        }

        /// <summary>The kind table's row of a death's <paramref name="kind"/> (clamped to the rows there are).</summary>
        public static int RowOf(int kind) => math.clamp(kind, 0, HordeKinds.COUNT - 1);

        /// <summary>Where a death at <paramref name="position"/> (the feet) is heard and its goo comes from: the body's middle.</summary>
        public static Vector3 DeathPoint(float3 position) => (Vector3)position + Vector3.up * 0.6f;

        /// <summary>
        /// A monster of kind row <paramref name="row"/> died: the horde's MonsterKilled event at <paramref name="at"/>, the
        /// level's death feed (kind, crushed, elite) and, for a big one, the HUD's bar (<see cref="HordeEliteUseCase.Died"/>).
        /// </summary>
        public static void ReportDeath(IEvent<Vector3> killed, IEnemyDeaths feed, in HordeDeathEvent death, int row,
            Vector3 at, ref HordeEliteTrack elite, HordeSimulation simulation)
        {
            killed.Invoke(at);
            feed?.Report(new EnemyDeath(HordeKinds.ToEnemyKind(row), death.Position,
                death.Cause == HordeDeathCause.Crushed, HordeKinds.IsElite(row)));
            if (HordeKinds.IsElite(row))
                HordeEliteUseCase.Died(ref elite, simulation, death.Index);
        }

        /// <summary>
        /// The bites and acid of the step (<paramref name="stepDamage"/>) and the riders' strikes (<paramref name="riderDamage"/>),
        /// times <paramref name="scale"/>, run up in <paramref name="owed"/>; true with the <paramref name="whole"/> points to
        /// hit the tank with now (one hit a frame at most). Without a tank nothing is owed.
        /// </summary>
        public static bool TryTakeWholeDamage(ref float owed, float stepDamage, float riderDamage, float scale, bool hasTank,
            out int whole)
        {
            owed += (stepDamage + riderDamage) * scale;
            if (owed < 1f || !hasTank)
            {
                if (!hasTank)
                    owed = 0f;
                whole = 0;
                return false;
            }

            whole = (int)owed;
            owed -= whole;
            return true;
        }
    }
}
