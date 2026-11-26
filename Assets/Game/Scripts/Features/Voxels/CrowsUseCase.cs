using System.Collections.Generic;
using Game.Voxels;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The sandbox crows' flocks (SandboxCrows): each sits on a house's roof, now and then wheels over it and settles back,
    /// and goes off together to another roof when a tank or a boss comes by or the house is hit. Single crows hop about
    /// the roof, wheel alone, sit on the ground by the house or lead the flock off. Their voices too.
    /// </summary>
    public static class CrowsUseCase
    {
        public const float SIT_MIN = 20f;          // s a flock sits before it stretches its wings
        public const float SIT_MAX = 60f;
        public const float WHEEL_MIN = 6f;         // s it wheels over its house before it settles back
        public const float WHEEL_MAX = 12f;
        public const float WHEEL_HEIGHT = 7f;      // m over the roof it wheels
        public const float WHEEL_RADIUS = 5f;
        public const float MOVE_SPEED = 6f;        // m/s the flock's middle travels to a new house
        public const float TANK_NEAR = 9f;         // m from the house a tank puts them up
        public const float BOSS_NEAR = 10f;
        public const float HIT_NEAR = 3f;          // m round the house a bite counts as a hit on it
        public const float HOUSES_EVERY = 3f;      // s between looks for houses
        public const float TANKS_EVERY = 0.5f;     // s between looks for tanks

        // ---- The searchlights (the user): crows going up are a cue like a red window - every light swings to them ----
        public const float CUE_TIME = 3f;

        public const float CAW_MIN = 25f;   // s before a flock caws again
        public const float CAW_MAX = 40f;
        public const float CAW_NEAR = 14f;  // m from the player's tank a flock flying by caws
        public const float CAW_VOLUME = 0.9f;
        public const float FLOCK_VOLUME = 0.8f;
        public const float SCARED_VOLUME = 1.4f;
        public const float SCARED_TIME = 2f;   // s of racket, then they are gone (the user)
        public const float VOICE_GAP = 15f;    // s: at most one racket from any flock in this long (the user)

        // ---- Start ----

        /// <summary>How many flocks the sandbox gets: two or three.</summary>
        public static int PickFlockCount() => Random.Range(2, 4);

        /// <summary>A new flock with a house of its own and how many birds it gets; false when there is no house.</summary>
        public static bool TryStartFlock(List<VoxelBody> houses, out CrowFlock flock, out int birds)
        {
            flock = new CrowFlock { Spin = Random.value < 0.5f ? -1f : 1f };
            flock.Home = PickOtherHouse(houses, null);
            birds = 0;
            if (flock.Home == null)
                return false;
            birds = Random.Range(6, 9);
            return true;
        }

        /// <summary>
        /// The <paramref name="index"/>-th of <paramref name="birds"/> new crows: its place on the wheel, and a spot on
        /// the flock's roof (or in the air over it when there is none).
        /// </summary>
        public static void PlaceCrow(CrowFlock flock, Crow crow, int index, int birds, float t)
        {
            crow.Phase = index * Mathf.PI * 2f / birds + Random.Range(-0.3f, 0.3f);
            crow.Radius = WHEEL_RADIUS * Random.Range(0.6f, 1.3f);
            crow.Lift = Random.Range(-1.5f, 1.5f);
            crow.Look = Random.value * 50f;
            if (TryPerchOn(flock.Home, out Vector3 perch))
            {
                crow.Perch = perch;
                crow.Body.position = perch;
                crow.Body.rotation = Quaternion.Euler(0f, Random.value * 360f, 0f);
                crow.State = CrowState.Perched;
                CrowFlightUseCase.FoldWings(crow);
                crow.NextAct = t + Random.Range(2f, 15f);
            }
            else
            {
                crow.Body.position = flock.Home.WorldBounds.center + Vector3.up * WHEEL_HEIGHT;
                crow.State = CrowState.Flying;
            }
            flock.Crows.Add(crow);
        }

        /// <summary>A new flock sits down for a while and joins the others.</summary>
        public static void SettleFlock(CrowsContext context, CrowFlock flock, float t)
        {
            flock.State = CrowFlockState.Sitting;
            flock.Until = t + Random.Range(SIT_MIN * 0.3f, SIT_MAX);
            flock.CawAt = t + Random.Range(1f, CAW_MAX);
            context.Flocks.Add(flock);
        }

        // ---- Every frame ----

        /// <summary>The houses and tanks looked up again when it is time, then every flock's step.</summary>
        public static void StepCrows(CrowsContext context, float t, float dt)
        {
            if (TimerUseCase.TryFire(ref context.HousesAt, t, HOUSES_EVERY))
                RefreshHouses(context, t);
            if (TimerUseCase.TryFire(ref context.TanksAt, t, TANKS_EVERY))
                RefreshTanks(context, t);

            foreach (CrowFlock flock in context.Flocks)
                StepFlock(context, flock, t, dt);
        }

        public static void StepFlock(CrowsContext context, CrowFlock flock, float t, float dt)
        {
            if (flock.Home == null)
                flock.Home = PickOtherHouse(context.Houses, null);
            if (flock.Home == null)
                return;

            // Something at their house: the whole flock goes elsewhere.
            if ((flock.State == CrowFlockState.Sitting || flock.State == CrowFlockState.Wheeling || flock.State == CrowFlockState.Landing)
                && IsDisturbed(flock.Home.WorldBounds, context.Tanks, SearchlightTargets.Bosses))
                MoveFlock(context, flock, true, t);

            Bounds home = flock.Home.WorldBounds;
            Vector3 over = new(home.center.x, home.max.y + WHEEL_HEIGHT, home.center.z);
            switch (flock.State)
            {
                case CrowFlockState.Sitting:
                    if (t >= flock.Until)
                    {
                        // Stretching their wings: up together, a while over the house, then back down on it.
                        flock.State = CrowFlockState.Wheeling;
                        flock.Middle = over;
                        flock.Until = t + Random.Range(WHEEL_MIN, WHEEL_MAX);
                        NoticeFlock(flock);
                        foreach (Crow crow in flock.Crows)
                            CrowFlightUseCase.Lift(crow, 3.5f + Random.Range(0f, 2f));
                    }
                    break;
                case CrowFlockState.Wheeling:
                    flock.Middle = Vector3.Lerp(flock.Middle, over, SpringUseCase.SmoothFactor(dt, 1f));
                    if (t >= flock.Until)
                        LandFlock(flock, t);
                    break;
                case CrowFlockState.Moving:
                    float k = Mathf.Clamp01((t - flock.MoveStart) / flock.MoveTime);
                    flock.Middle = Vector3.Lerp(flock.MoveFrom, over, Mathf.SmoothStep(0f, 1f, k)) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 4f);
                    if (k >= 1f)
                    {
                        flock.State = CrowFlockState.Wheeling; // a few turns over the new house before they come down
                        flock.Until = t + Random.Range(2f, 4f);
                    }
                    break;
                case CrowFlockState.Landing:
                    bool down = true;
                    foreach (Crow crow in flock.Crows)
                        down &= crow.State == CrowState.Perched;
                    if (down)
                    {
                        flock.State = CrowFlockState.Sitting;
                        flock.Until = t + Random.Range(SIT_MIN, SIT_MAX);
                    }
                    break;
            }

            FadeVoice(flock, t, dt);

            float spin = flock.Spin * (flock.State == CrowFlockState.Moving ? 1.4f : 0.9f);
            foreach (Crow crow in flock.Crows)
            {
                if (crow.State != CrowState.Flying && t >= crow.LiftAt)
                {
                    crow.LiftAt = float.MaxValue;
                    if (flock.State != CrowFlockState.Sitting)
                        CrowFlightUseCase.Lift(crow, Random.Range(4f, 8f));
                }
                switch (crow.State)
                {
                    case CrowState.Perched:
                        CrowFlightUseCase.LookAround(crow, t);
                        if (flock.State == CrowFlockState.Sitting && t >= crow.NextAct)
                            ActAlone(context, flock, crow, t);
                        break;
                    case CrowState.Solo:
                        // Alone, a few turns round its point over the house, then back down on the roof.
                        CrowFlightUseCase.Fly(crow, CrowFlightUseCase.SoloSpot(crow, flock.Spin, t), CrowFlightUseCase.SPEED * 0.8f, dt, false);
                        if (t >= crow.SoloUntil && TryPerchOn(flock.Home, out Vector3 back))
                        {
                            crow.Perch = back;
                            crow.State = CrowState.Landing;
                        }
                        break;
                    case CrowState.Flying:
                        CrowFlightUseCase.Fly(crow, CrowFlightUseCase.WheelSlot(crow, flock.Middle, spin, t),
                            flock.State == CrowFlockState.Moving ? CrowFlightUseCase.SCARED_SPEED : CrowFlightUseCase.SPEED, dt, false);
                        break;
                    case CrowState.Landing:
                        CrowFlightUseCase.StepLanding(crow, t, dt);
                        break;
                }
            }
        }

        // A sitting crow's own doings (the user: not sitting still): a hop to another spot on the roof, a few turns
        // alone over the house, a flight to a neighbour's roof or down onto the ground by the house — and back to the
        // flock's roof after a while.
        public static void ActAlone(CrowsContext context, CrowFlock flock, Crow crow, float t)
        {
            crow.NextAct = t + Random.Range(4f, 15f);
            if (crow.Away)
            {
                if (TryPerchOn(flock.Home, out Vector3 home))
                {
                    crow.Perch = home;
                    crow.State = CrowState.Landing;
                    crow.Away = false;
                }
                return;
            }

            float roll = Random.value;
            Vector3 spot;
            if (roll < 0.35f)
            {
                if (TryPerchOn(flock.Home, out spot))
                {
                    crow.Perch = spot;
                    crow.State = CrowState.Landing;
                }
            }
            else if (roll < 0.65f)
            {
                Bounds b = flock.Home.WorldBounds;
                crow.SoloMiddle = new Vector3(b.center.x, b.max.y + Random.Range(3f, 6f), b.center.z) + Random.insideUnitSphere * 2f;
                crow.SoloUntil = t + Random.Range(3f, 7f);
                CrowFlightUseCase.Lift(crow, 3f);
                crow.State = CrowState.Solo;
                SearchlightCues.Notice(crow.Body.position, CUE_TIME, crow.Body);
            }
            else if (roll < 0.72f && t >= flock.SettledUntil)
            {
                // It takes off for another house, and the flock goes after it (the user: a flock, not birds on their own).
                MoveFlock(context, flock, false, t, crow);
            }
            else if (TryGroundBy(flock.Home, out spot))
            {
                crow.Perch = spot;
                crow.State = CrowState.Landing;
                crow.Away = true;
                crow.NextAct = t + Random.Range(8f, 20f);
            }
        }

        /// <summary>The searchlights hear the flock: a cue at its leader, or at one of them.</summary>
        public static void NoticeFlock(CrowFlock flock, Crow leader = null)
        {
            if (flock.Crows.Count == 0)
                return;
            Crow crow = leader ?? flock.Crows[Random.Range(0, flock.Crows.Count)];
            SearchlightCues.Notice(crow.Body.position, CUE_TIME, crow.Body);
        }

        /// <summary>Off to another house, all together; scared ones burst up first.</summary>
        public static void MoveFlock(CrowsContext context, CrowFlock flock, bool scared, float t, Crow leader = null)
        {
            VoxelBody next = PickOtherHouse(context.Houses, flock.Home);
            if (next == null)
                return;
            flock.MoveFrom = flock.State == CrowFlockState.Sitting
                ? new Vector3(flock.Home.WorldBounds.center.x, flock.Home.WorldBounds.max.y + WHEEL_HEIGHT, flock.Home.WorldBounds.center.z)
                : flock.Middle;
            flock.Middle = flock.MoveFrom;
            flock.Home = next;
            flock.State = CrowFlockState.Moving;
            flock.MoveStart = t;
            Bounds b = next.WorldBounds;
            flock.MoveTime = Mathf.Max(2f, Vector3.Distance(flock.MoveFrom, new Vector3(b.center.x, b.max.y + WHEEL_HEIGHT, b.center.z)) / MOVE_SPEED);
            flock.SettledUntil = t + 40f;
            NoticeFlock(flock, leader);
            if (scared)
            {
                PlayFlockSound(context, flock, true, t);
            }
            // Scared, they go almost at once; led, the leader first and the rest after it one by one.
            foreach (Crow crow in flock.Crows)
            {
                if (crow.State == CrowState.Flying)
                    continue;
                if (crow == leader)
                    CrowFlightUseCase.Lift(crow, 5f);
                else
                    crow.LiftAt = t + (scared ? Random.Range(0f, 0.25f) : Random.Range(0.3f, 1.5f));
            }
        }

        /// <summary>Down onto the house, each to a spot of its own on the roof.</summary>
        public static void LandFlock(CrowFlock flock, float t)
        {
            flock.State = CrowFlockState.Landing;
            foreach (Crow crow in flock.Crows)
            {
                crow.Away = false;
                if (TryPerchOn(flock.Home, out Vector3 perch))
                {
                    crow.Perch = perch;
                    crow.State = CrowState.Landing;
                }
            }
            flock.Until = t + 15f;
        }

        /// <summary>A tank going by the house (<paramref name="house"/>, its bounds), a boss walking past it.</summary>
        public static bool IsDisturbed(Bounds house, List<Transform> tanks, IReadOnlyList<Transform> bosses)
        {
            foreach (Transform tank in tanks)
            {
                if (tank == null)
                    continue;
                Vector3 d = house.ClosestPoint(tank.position) - tank.position;
                d.y = 0f;
                if (d.sqrMagnitude < TANK_NEAR * TANK_NEAR)
                    return true;
            }
            // By index: foreach over an IReadOnlyList boxes its enumerator
            for (int i = 0; i < bosses.Count; i++)
            {
                Transform boss = bosses[i];
                if (boss == null || !boss.gameObject.activeInHierarchy)
                    continue;
                Vector3 d = house.ClosestPoint(boss.position) - boss.position;
                d.y = 0f;
                if (d.sqrMagnitude < BOSS_NEAR * BOSS_NEAR)
                    return true;
            }
            return false;
        }

        /// <summary>A hit on a house (a shell, a blast, anything biting it): the flock on it goes.</summary>
        public static void ScareFlocksHitNear(CrowsContext context, Vector3 point, float radius, int voxels, float t)
        {
            if (voxels <= 0)
                return;
            foreach (CrowFlock flock in context.Flocks)
            {
                if (flock.Home == null || flock.State == CrowFlockState.Moving)
                    continue;
                Bounds b = flock.Home.WorldBounds;
                b.Expand(HIT_NEAR * 2f + radius * 2f);
                if (b.Contains(point))
                    MoveFlock(context, flock, true, t);
            }
        }

        // ---- Houses ----

        /// <summary>The big standing voxel bodies (houses) the crows sit on, looked up again in 3 s.</summary>
        public static void RefreshHouses(CrowsContext context, float t)
        {
            context.HousesAt = t + HOUSES_EVERY;
            context.Houses.Clear();
            var bodies = VoxelWorld.Bodies;
            for (int i = 0; i < bodies.Count; i++)
            {
                VoxelBody b = bodies[i];
                if (b != null && b.IsCreated && !b.IsTerrain && b.IsStatic && b.SolidCount >= 2000)
                    context.Houses.Add(b);
            }
        }

        /// <summary>The live tanks that put the crows up, looked up again in 0.5 s.</summary>
        public static void RefreshTanks(CrowsContext context, float t)
        {
            context.TanksAt = t + TANKS_EVERY;
            context.Tanks.Clear();
            IReadOnlyList<TankInstaller> live = TankInstaller.Live;
            for (int i = 0; i < live.Count; i++)
                if (live[i] != null)
                    context.Tanks.Add(live[i].transform);
        }

        /// <summary>A random house that is not <paramref name="not"/> (unless it is the only one); null when none.</summary>
        public static VoxelBody PickOtherHouse(List<VoxelBody> houses, VoxelBody not)
        {
            if (houses.Count == 0)
                return null;
            for (int tries = 0; tries < 6; tries++)
            {
                VoxelBody house = houses[Random.Range(0, houses.Count)];
                if (house != null && (house != not || houses.Count == 1))
                    return house;
            }
            return null;
        }

        /// <summary>A spot on the house's roof: straight down onto it inside its footprint.</summary>
        public static bool TryPerchOn(VoxelBody house, out Vector3 perch)
        {
            perch = default;
            if (house == null)
                return false;
            Bounds b = house.WorldBounds;
            for (int tries = 0; tries < 8; tries++)
            {
                Vector3 from = RandomPointInFootprint(b, 0.6f, b.max.y + 3f);
                if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, b.size.y + 4f, ~0, QueryTriggerInteraction.Ignore))
                    continue;
                if (hit.collider.GetComponentInParent<VoxelBody>() != house || hit.point.y < b.min.y + 2f)
                    continue;
                perch = hit.point;
                return true;
            }
            return false;
        }

        /// <summary>A spot on the ground a couple of metres out from the house's walls.</summary>
        public static bool TryGroundBy(VoxelBody house, out Vector3 spot)
        {
            spot = default;
            if (house == null)
                return false;
            Bounds b = house.WorldBounds;
            for (int tries = 0; tries < 6; tries++)
            {
                Vector2 dir = Random.insideUnitCircle.normalized;
                Vector3 edge = b.ClosestPoint(b.center + new Vector3(dir.x, 0f, dir.y) * 100f);
                Vector3 from = edge + new Vector3(dir.x, 0f, dir.y) * Random.Range(1.5f, 4f);
                from.y = b.max.y + 2f;
                if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, b.size.y + 20f, ~0, QueryTriggerInteraction.Ignore))
                    continue;
                VoxelBody ground = hit.collider.GetComponentInParent<VoxelBody>();
                if (ground == null || !ground.IsTerrain)
                    continue;
                spot = hit.point;
                return true;
            }
            return false;
        }

        // ---- Voices (the user's clips, Resources/Sounds/Crows): caw_* now and then, flock when they all go up ----

        /// <summary>One of them caws, from where it is.</summary>
        public static void Caw(CrowsContext context, CrowFlock flock, float t)
        {
            flock.CawAt = t + Random.Range(CAW_MIN, CAW_MAX);
            if (context.Caws.Count == 0 || flock.Voice == null || flock.Crows.Count == 0)
                return;
            flock.Voice.transform.position = flock.Crows[Random.Range(0, flock.Crows.Count)].Body.position;
            flock.Voice.pitch = Random.Range(0.9f, 1.1f);
            flock.Voice.PlayOneShot(context.Caws[Random.Range(0, context.Caws.Count)], CAW_VOLUME);
        }

        /// <summary>The whole flock going up: wings and a racket, louder when scared.</summary>
        public static void PlayFlockSound(CrowsContext context, CrowFlock flock, bool scared, float t)
        {
            if (context.FlockClip == null || flock.Voice == null || t < context.VoiceQuietUntil || SandboxAlarm.Attacked)
                return;
            flock.Voice.transform.position = flock.State == CrowFlockState.Moving ? flock.MoveFrom : flock.Middle;
            flock.Voice.pitch = Random.Range(0.95f, 1.08f);
            flock.Voice.clip = context.FlockClip;
            flock.Voice.volume = Mathf.Min(1f, scared ? SCARED_VOLUME : FLOCK_VOLUME);
            flock.Voice.Play();
            flock.VoiceStop = t + SCARED_TIME;
            context.VoiceQuietUntil = t + VOICE_GAP;
        }

        /// <summary>The user: no caws but a short racket when scared (PlayFlockSound), cut off after SCARED_TIME.</summary>
        public static void FadeVoice(CrowFlock flock, float t, float dt)
        {
            if (flock.Voice != null && flock.Voice.isPlaying && (t >= flock.VoiceStop || SandboxAlarm.Attacked))
                FadeOut(flock.Voice, dt, 0.3f);
        }

        /// <summary>One of the flock in the air close to the player's tank.</summary>
        public static bool IsNearPlayer(CrowFlock flock, Transform tank)
        {
            if (tank == null)
                return false;
            foreach (Crow crow in flock.Crows)
                if (crow.State == CrowState.Flying && (crow.Body.position - tank.position).sqrMagnitude < CAW_NEAR * CAW_NEAR)
                    return true;
            return false;
        }

        #region Generic

        /// <summary>
        /// One frame of a fade-out: the source's volume down toward 0 at a rate that takes it from full to silent in
        /// <paramref name="seconds"/>; stopped once silent.
        /// </summary>
        public static void FadeOut(AudioSource source, float dt, float seconds)
        {
            source.volume = Mathf.MoveTowards(source.volume, 0f, dt / seconds);
            if (source.volume <= 0f)
                source.Stop();
        }

        /// <summary>
        /// A random point over <paramref name="bounds"/>' footprint (X, Z), <paramref name="inset"/> m in from its sides, at
        /// height <paramref name="y"/>. Draws X first, then Z.
        /// </summary>
        public static Vector3 RandomPointInFootprint(Bounds bounds, float inset, float y) =>
            new(Random.Range(bounds.min.x + inset, bounds.max.x - inset), y, Random.Range(bounds.min.z + inset, bounds.max.z - inset));

        #endregion
    }
}
