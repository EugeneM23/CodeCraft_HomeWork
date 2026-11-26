using AIKit.Crowd;
using Game.Horde;
using Unity.Mathematics;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// A wave of the pile-up test scene (<see cref="ZombiePileWall"/>, the user: a horde that climbs itself over a high wall,
    /// «World War Z»): its look, body, crowd and heap settings from the wave's fields, its simulation, the zombies it pours
    /// in from its spawn rect, its target as the hull they run at, and its count by pile phase. No state; no managed
    /// allocations per frame (only <see cref="DescribeCounters"/> builds a string, twice a second).
    /// </summary>
    public static class PileWaveUseCase
    {
        /// <summary>Where a wave with no target runs.</summary>
        public static readonly float3 DefaultTarget = new(0f, 0f, 30f);

        /// <summary>The target's hull when the wave sets none: a tank's half size (x, height, z), m.</summary>
        public static readonly float3 DefaultTargetSize = new(1.5f, 1f, 1.5f);

        /// <summary>The wave's look: its own art, else the scene's (the zombie).</summary>
        public static HordeArtConfig LookOf(ZombiePileWall.Wave wave, HordeArtConfig sceneArt) => wave.art != null ? wave.art : sceneArt;

        /// <summary>The wave has a far look of its own (a lower Mesh LOD baked with the same clips).</summary>
        public static bool HasFarLook(ZombiePileWall.Wave wave) =>
            wave.farArt != null && wave.farArt.mesh != null && wave.farArt.material != null;

        /// <summary>Its look further off: the far look, else the same as near (only shadowless).</summary>
        public static HordeArtConfig FarLookOf(ZombiePileWall.Wave wave, HordeArtConfig look) => HasFarLook(wave) ? wave.farArt : look;

        /// <summary>Within this of the eyes a wave's monsters are the near ones (the full look, casting shadows), m.</summary>
        public static float NearDistance(ZombiePileWall.Wave wave, float shadowReach) => HasFarLook(wave) ? wave.farDistance : shadowReach;

        /// <summary>Where the wave runs: its target, else <see cref="DefaultTarget"/>.</summary>
        public static float3 TargetOf(ZombiePileWall.Wave wave) => wave.target != null ? (float3)wave.target.position : DefaultTarget;

        /// <summary>The wave's body: the crawler with the wave's scale, radius, health and speed (the run clip's pace × <paramref name="speedScale"/> when it sets none).</summary>
        public static HordeKind KindOf(ZombiePileWall.Wave wave, HordeArtConfig look, float speedScale)
        {
            HordeKind kind = HordeKind.Crawler;
            float reach = look.reachScale > 0f ? look.reachScale : 1f;
            if (wave.renderScale > 0f)
                kind.RenderScale = wave.renderScale;
            kind.Radius = (wave.radius > 0f ? wave.radius : kind.Radius) * reach;
            if (wave.health > 0f)
                kind.Health = wave.health;
            if (wave.speed > 0f)
                kind.Speed = wave.speed;
            else if (look.runClipSpeed > 0f)
                kind.Speed = look.runClipSpeed * kind.RenderScale * speedScale;
            // The heap is theirs to climb: no wall climbing of their own (the cockroaches climb walls in the game).
            kind.ClimbSpeed = 0f;
            kind.Weave = wave.weave;
            return kind;
        }

        /// <summary>The wave's crowd settings for its body <paramref name="kind"/> (<see cref="KindOf"/>).</summary>
        public static HordeSettings SettingsOf(ZombiePileWall.Wave wave, HordeArtConfig look, in HordeKind kind)
        {
            float reach = look.reachScale > 0f ? look.reachScale : 1f;
            HordeSettings s = HordeSettings.Default;
            s.Speed = kind.Speed;
            s.Radius = kind.Radius;
            s.Health = kind.Health;
            s.HullSlots = false;
            s.SeparationRadius = math.min(wave.separation > 0f ? wave.separation : kind.Radius * 2.6f, HordeSimulation.HASH_CELL);
            s.BodyScale = look.bodyScale > 0f ? look.bodyScale : 1f;
            s.RunClipSpeed = look.runClipSpeed > 0f ? look.runClipSpeed : s.RunClipSpeed;
            s.CrawlClipSpeed = look.crawlClipSpeed > 0f ? look.crawlClipSpeed : s.RunClipSpeed;
            s.CrawlShare = 0f;
            s.AttackReach *= reach;
            s.CrushSpeed = 1e6f;
            s.MaxNeighbours = 12;
            s.StraightWhenClear = true; // behind the wall they run straight at the target (the flow field ran them into one file)
            return s;
        }

        /// <summary>The wave's heap: the default pile-up with the wave's body share, shape, pace and kind (a swarm, a heap round the target).</summary>
        public static HordePileSettings PileOf(ZombiePileWall.Wave wave)
        {
            HordePileSettings pile = HordePileSettings.Default;
            if (wave.layerHeight > 0f)
                pile.LayerHeight = wave.layerHeight;
            if (wave.bodiesPerSquareMetre > 0f)
                pile.BodiesPerSquareMetre = wave.bodiesPerSquareMetre;
            pile.Swarm = wave.swarm;
            pile.GoalHeap = wave.heapAtTarget;
            if (wave.rampRun > 0f)
                pile.RampRun = wave.rampRun;
            if (wave.scaleReach > 0f)
                pile.ScaleReach = wave.scaleReach;
            if (wave.tryTime > 0f)
                pile.TryTime = wave.tryTime;
            if (wave.heapCell > 0f)
                pile.CellSize = wave.heapCell;
            if (wave.scaleSpeed > 0f)
            {
                pile.ScaleSpeed = wave.scaleSpeed;
                pile.CrestSpeed = wave.scaleSpeed;
            }

            return pile;
        }

        /// <summary>
        /// Wave <paramref name="index"/>'s flow field to its target and its simulation (room for its count) with its body,
        /// clips and pile-up on (the rules <paramref name="pileRules"/>, owned by the caller). Its look is drawn by the caller.
        /// </summary>
        public static void Build(ZombiePileWall.Wave wave, int index, HordeArtConfig look, float speedScale, HordeNavGrid grid, CrowdRuleTable pileRules)
        {
            HordeKind kind = KindOf(wave, look, speedScale);
            wave.Flow = new HordeFlowField(grid);
            wave.Flow.Schedule(TargetOf(wave), 2f);
            wave.Flow.Complete();
            wave.Sim = new HordeSimulation(math.max(wave.count, 16) + 64, grid, wave.Flow, SettingsOf(wave, look, kind), (uint)(index + 1));
            wave.Sim.SetKind(0, kind);
            wave.Sim.SetClips(look.run, look.attack, look.idle);
            // No crawl baked (the cockroach): it runs up the wall and over the top, nose up, as a cockroach does.
            wave.Sim.SetCrawlClip(look.crawl.count > 0 ? look.crawl : look.run);
            if (look.fall.count > 0)
                wave.Sim.SetFallClip(look.fall);
            wave.Sim.EnablePile(PileOf(wave), pileRules);
        }

        /// <summary>The map's draw bounds: <paramref name="mapMin"/>..<paramref name="mapMax"/> (XZ), 5 m under the ground to 30 m over it.</summary>
        public static Bounds BoundsOf(Vector2 mapMin, Vector2 mapMax)
        {
            var min = new Vector3(mapMin.x, -5f, mapMin.y);
            var max = new Vector3(mapMax.x, 30f, mapMax.y);
            return new Bounds((min + max) * 0.5f, max - min);
        }

        /// <summary>Clears the wave's heap and crowd (after its running step) and pours it in again from the start.</summary>
        public static void Restart(ZombiePileWall.Wave wave)
        {
            wave.Sim.Complete();
            wave.Sim.Clear();
            wave.Spawned = 0;
            wave.SpawnDebt = 0f;
        }

        /// <summary>
        /// Pours in this step's zombies (<see cref="ZombiePileWall.Wave.spawnRate"/> a second, up to its count) at random spots
        /// of its spawn rect on the ground of <paramref name="grid"/>, facing their target; stops while the simulation is full.
        /// </summary>
        public static void Pour(ZombiePileWall.Wave wave, HordeNavGrid grid, ref Unity.Mathematics.Random random, float deltaTime)
        {
            if (wave.Spawned >= wave.count)
                return;
            // The whole ones due this step (the simulation always has room for the wave, so none is lost to a full one).
            int due = TimerUseCase.TakeWhole(ref wave.SpawnDebt, wave.spawnRate * deltaTime);
            float3 t = TargetOf(wave);
            var rect = new float2(wave.spawnCenter.x, wave.spawnCenter.z);
            for (int k = 0; k < due && wave.Spawned < wave.count; k++)
            {
                float2 xz = SpawnUseCase.PointInRect(ref random, rect, wave.spawnSize);
                var at = new float3(xz.x, 0f, xz.y);
                float h = grid.HeightAt(at);
                if (!float.IsNaN(h))
                    at.y = h;
                float2 to = t.xz - at.xz;
                if (wave.Sim.Spawn(at, math.atan2(to.x, to.y)) < 0)
                    break;
                wave.Spawned++;
            }
        }

        /// <summary>The target as the hull the wave runs at: its centre a metre over the target (the pile step reads its feet a metre under it), its size the wave's (else a tank's).</summary>
        public static HordeTank TankOf(ZombiePileWall.Wave wave)
        {
            float3 t = TargetOf(wave);
            return new HordeTank
            {
                Present = true,
                Center = t + new float3(0f, 1f, 0f), // HordePileJob reads the target's feet a metre under this
                Rotation = quaternion.identity,
                HalfExtents = wave.targetSize.sqrMagnitude > 0f ? (float3)wave.targetSize : DefaultTargetSize
            };
        }

        /// <summary>
        /// Starts the wave's next step: pours in, culls to <paramref name="cullPlanes"/> (null: none) and steps it toward its target
        /// (after its last step was taken and drawn).
        /// </summary>
        public static void Step(ZombiePileWall.Wave wave, HordeNavGrid grid, ref Unity.Mathematics.Random random, float deltaTime, Plane[] cullPlanes)
        {
            Pour(wave, grid, ref random, deltaTime);
            wave.Sim.SetCullingPlanes(cullPlanes);
            wave.Sim.Schedule(deltaTime, TankOf(wave));
        }

        /// <summary>
        /// The monsters of <paramref name="sim"/> by pile phase after its last step: on the ground, on the heap, in it, up the wall,
        /// over it (crest + falling), and done (past the wall at <paramref name="wallZ"/>, or up on top where a raised
        /// <paramref name="target"/> is).
        /// </summary>
        public static void CountPhases(HordeSimulation sim, float3 target, float wallZ, out int ground, out int climb, out int pinned, out int scale,
            out int over, out int done)
        {
            ground = climb = pinned = scale = over = done = 0;
            bool upTarget = target.y > 1.5f;
            for (int i = 0; i < sim.HighWater; i++)
            {
                if (!sim.IsSlotLive(i))
                    continue;
                HordeState state = sim.GetState(i);
                float3 p = sim.GetPosition(i);
                byte phase = sim.GetPilePhase(i);
                if (state == HordeState.Dropping)
                {
                    over++;
                    continue;
                }

                bool isDone = upTarget ? phase == HordePilePhases.GROUND && p.y > target.y - 1f : p.z > wallZ + 1f;
                if (isDone)
                {
                    done++;
                    continue;
                }

                switch (phase)
                {
                    case HordePilePhases.CLIMB: climb++; break;
                    case HordePilePhases.PIN: pinned++; break;
                    case HordePilePhases.SCALE: scale++; break;
                    case HordePilePhases.CREST: over++; break;
                    default: ground++; break;
                }
            }
        }

        /// <summary>The counters' text: fps, and per wave alive of its count and by pile phase, with the keys.</summary>
        public static string DescribeCounters(ZombiePileWall.Wave[] waves, float fps, float wallZ)
        {
            string text = $"{fps:0} fps\n";
            for (int w = 0; w < waves.Length; w++)
            {
                CountPhases(waves[w].Sim, TargetOf(waves[w]), wallZ, out int ground, out int climb, out int pinned, out int scale, out int over, out int done);
                text += $"{waves[w].name}: {waves[w].Sim.AliveCount}/{waves[w].count}   ground {ground}   on heap {climb}   " +
                        $"in heap {pinned}   up wall {scale}   over {over}   done {done}\n";
            }

            return text + "R waves again   1-7 views   H hide";
        }

        /// <summary>The frame rate eased toward this frame's (<paramref name="unscaledDeltaTime"/>, s; none while it is 0).</summary>
        public static float SmoothFps(float fps, float unscaledDeltaTime) =>
            unscaledDeltaTime > 0f ? math.lerp(fps, 1f / unscaledDeltaTime, 0.05f) : fps;
    }
}
