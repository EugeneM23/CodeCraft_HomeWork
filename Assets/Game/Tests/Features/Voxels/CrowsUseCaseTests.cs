using System.Collections.Generic;
using Game.Voxels;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// The houses here are bare VoxelBody components (not initialised): their bounds are a point at their position, they
    /// are not terrain, and nothing is under them far out at 1000 m, so a crow finds no perch on them unless a test adds one.
    /// </summary>
    public sealed class CrowsUseCaseTests
    {
        private static readonly Vector3 FarAway = new(1000f, 1000f, 1000f);
        private readonly List<GameObject> _spawned = new();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned)
                if (go != null)
                    Object.DestroyImmediate(go);
            _spawned.Clear();
        }

        private GameObject Spawn(string name, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            _spawned.Add(go);
            return go;
        }

        private VoxelBody House(Vector3 position) => Spawn("House", position).AddComponent<VoxelBody>();

        private Crow MakeCrow(Vector3 position, CrowState state = CrowState.Perched)
        {
            Transform body = Spawn("Crow", position).transform;
            Transform Child(string name)
            {
                var child = new GameObject(name).transform;
                child.SetParent(body, false);
                return child;
            }
            return new Crow { Body = body, Head = Child("Head"), WingL = Child("WingL"), WingR = Child("WingR"), State = state };
        }

        // ---- Start ----

        [Test]
        public void PickFlockCount_IsTwoOrThree()
        {
            Random.InitState(11);
            for (int i = 0; i < 50; i++)
                Assert.That(CrowsUseCase.PickFlockCount(), Is.InRange(2, 3));
        }

        [Test]
        public void TryStartFlock_WithNoHouses_Fails()
        {
            Assert.That(CrowsUseCase.TryStartFlock(new List<VoxelBody>(), out _, out int birds), Is.False);
            Assert.That(birds, Is.EqualTo(0));
        }

        [Test]
        public void TryStartFlock_GetsTheHouse_AndSixToEightBirds()
        {
            Random.InitState(5);
            VoxelBody house = House(FarAway);
            Assert.That(CrowsUseCase.TryStartFlock(new List<VoxelBody> { house }, out CrowFlock flock, out int birds), Is.True);
            Assert.That(flock.Home, Is.SameAs(house));
            Assert.That(birds, Is.InRange(6, 8));
            Assert.That(Mathf.Abs(flock.Spin), Is.EqualTo(1f));
        }

        [Test]
        public void PlaceCrow_WithNoRoofUnderIt_PutsItInTheAirOverTheHouse()
        {
            Random.InitState(2);
            var flock = new CrowFlock { Home = House(FarAway) };
            Crow crow = MakeCrow(Vector3.zero);
            CrowsUseCase.PlaceCrow(flock, crow, 2, 4, 5f);
            Assert.That(crow.Body.position, Is.EqualTo(FarAway + Vector3.up * 7f));
            Assert.That(crow.State, Is.EqualTo(CrowState.Flying));
            // The third of four: half way round the wheel, give or take 0.3 rad.
            Assert.That(crow.Phase, Is.InRange(Mathf.PI - 0.3f, Mathf.PI + 0.3f));
            Assert.That(crow.Radius, Is.InRange(3f, 6.5f));
            Assert.That(crow.Lift, Is.InRange(-1.5f, 1.5f));
            Assert.That(crow.Look, Is.InRange(0f, 50f));
            Assert.That(flock.Crows, Has.Member(crow));
        }

        [Test]
        public void SettleFlock_SitsItDown_AndAddsIt()
        {
            Random.InitState(4);
            var context = new CrowsContext();
            var flock = new CrowFlock();
            CrowsUseCase.SettleFlock(context, flock, 10f);
            Assert.That(flock.State, Is.EqualTo(CrowFlockState.Sitting));
            Assert.That(flock.Until, Is.InRange(16f, 70f));
            Assert.That(flock.CawAt, Is.InRange(11f, 50f));
            Assert.That(context.Flocks, Has.Member(flock));
        }

        // ---- Every frame ----

        [Test]
        public void StepCrows_LooksUpHousesInThreeSeconds_AndTanksInHalfASecond()
        {
            var context = new CrowsContext();
            CrowsUseCase.StepCrows(context, 10f, 0.02f);
            Assert.That(context.HousesAt, Is.EqualTo(13f));
            Assert.That(context.TanksAt, Is.EqualTo(10.5f));
        }

        [Test]
        public void StepFlock_WithNoHouse_LeavesItAlone()
        {
            var flock = new CrowFlock { State = CrowFlockState.Sitting, Until = 5f };
            CrowsUseCase.StepFlock(new CrowsContext(), flock, 10f, 0.02f);
            Assert.That(flock.State, Is.EqualTo(CrowFlockState.Sitting));
            Assert.That(flock.Until, Is.EqualTo(5f));
        }

        [Test]
        public void StepFlock_Wheeling_DriftsItsMiddleTowardSevenMetresOverTheRoof()
        {
            var flock = new CrowFlock { Home = House(FarAway), State = CrowFlockState.Wheeling, Until = 100f, Middle = Vector3.zero };
            // Over the roof: (1000, 1007, 1000); after ln 2 s at 1/s the middle is half way there.
            CrowsUseCase.StepFlock(new CrowsContext(), flock, 0f, Mathf.Log(2f));
            Assert.That(Vector3.Distance(flock.Middle, new Vector3(500f, 503.5f, 500f)), Is.LessThan(1e-2f));
            Assert.That(flock.State, Is.EqualTo(CrowFlockState.Wheeling));
        }

        [Test]
        public void StepFlock_MovingDone_WheelsTwoToFourSecondsOverTheNewHouse()
        {
            Random.InitState(9);
            var flock = new CrowFlock { Home = House(FarAway), State = CrowFlockState.Moving, MoveStart = 0f, MoveTime = 2f, MoveFrom = Vector3.zero };
            CrowsUseCase.StepFlock(new CrowsContext(), flock, 2f, 0.02f);
            Assert.That(Vector3.Distance(flock.Middle, FarAway + Vector3.up * 7f), Is.LessThan(1e-3f));
            Assert.That(flock.State, Is.EqualTo(CrowFlockState.Wheeling));
            Assert.That(flock.Until, Is.InRange(4f, 6f));
        }

        [Test]
        public void StepFlock_LandingWithAllDown_SitsTwentyToSixtySeconds()
        {
            Random.InitState(6);
            var flock = new CrowFlock { Home = House(FarAway), State = CrowFlockState.Landing };
            CrowsUseCase.StepFlock(new CrowsContext(), flock, 10f, 0.02f);
            Assert.That(flock.State, Is.EqualTo(CrowFlockState.Sitting));
            Assert.That(flock.Until, Is.InRange(30f, 70f));
        }

        [Test]
        public void ActAlone_AwayWithNoRoofToGoBackTo_WaitsFourToFifteenSeconds()
        {
            Random.InitState(8);
            var flock = new CrowFlock { Home = House(FarAway) };
            Crow crow = MakeCrow(Vector3.zero);
            crow.Away = true;
            CrowsUseCase.ActAlone(new CrowsContext(), flock, crow, 20f);
            Assert.That(crow.NextAct, Is.InRange(24f, 35f));
            Assert.That(crow.Away, Is.True);
            Assert.That(crow.State, Is.EqualTo(CrowState.Perched));
        }

        [Test]
        public void NoticeFlock_WithOrWithoutCrows_DoesNotThrow()
        {
            var flock = new CrowFlock();
            Assert.DoesNotThrow(() => CrowsUseCase.NoticeFlock(flock));
            flock.Crows.Add(MakeCrow(FarAway));
            Assert.DoesNotThrow(() => CrowsUseCase.NoticeFlock(flock));
            Assert.DoesNotThrow(() => CrowsUseCase.NoticeFlock(flock, flock.Crows[0]));
        }

        [Test]
        public void MoveFlock_WithNowhereToGo_StaysPut()
        {
            var flock = new CrowFlock { Home = House(FarAway), State = CrowFlockState.Sitting };
            CrowsUseCase.MoveFlock(new CrowsContext(), flock, true, 0f);
            Assert.That(flock.State, Is.EqualTo(CrowFlockState.Sitting));
        }

        [Test]
        public void MoveFlock_Scared_GoesToTheOtherHouse_AllUpWithinAQuarterSecond()
        {
            Random.InitState(12);
            VoxelBody home = House(FarAway);
            VoxelBody next = House(FarAway + new Vector3(0f, 0f, 60f));
            var context = new CrowsContext();
            context.Houses.Add(next);
            var flock = new CrowFlock { Home = home, State = CrowFlockState.Sitting };
            Crow crow = MakeCrow(FarAway);
            flock.Crows.Add(crow);

            CrowsUseCase.MoveFlock(context, flock, true, 10f);
            Assert.That(flock.Home, Is.SameAs(next));
            Assert.That(flock.State, Is.EqualTo(CrowFlockState.Moving));
            Assert.That(flock.MoveFrom, Is.EqualTo(FarAway + Vector3.up * 7f));
            Assert.That(flock.Middle, Is.EqualTo(flock.MoveFrom));
            Assert.That(flock.MoveStart, Is.EqualTo(10f));
            // 60 m at 6 m/s.
            Assert.That(flock.MoveTime, Is.EqualTo(10f).Within(1e-4f));
            Assert.That(flock.SettledUntil, Is.EqualTo(50f));
            Assert.That(crow.LiftAt, Is.InRange(10f, 10.25f));
        }

        [Test]
        public void LandFlock_SetsItLanding_ForFifteenSecondsAtMost()
        {
            var flock = new CrowFlock { Home = House(FarAway), State = CrowFlockState.Wheeling };
            Crow crow = MakeCrow(Vector3.zero, CrowState.Flying);
            crow.Away = true;
            flock.Crows.Add(crow);
            CrowsUseCase.LandFlock(flock, 3f);
            Assert.That(flock.State, Is.EqualTo(CrowFlockState.Landing));
            Assert.That(flock.Until, Is.EqualTo(18f));
            Assert.That(crow.Away, Is.False);
        }

        [Test]
        public void IsDisturbed_ATankWithinNineMetresOfTheWalls()
        {
            var house = new Bounds(Vector3.zero, new Vector3(10f, 10f, 10f));
            var none = new List<Transform>();
            Transform near = Spawn("Tank", new Vector3(12f, 0f, 0f)).transform;  // 7 m out from the wall
            Transform far = Spawn("Tank", new Vector3(15f, 0f, 0f)).transform;   // 10 m
            Assert.That(CrowsUseCase.IsDisturbed(house, new List<Transform> { near }, none), Is.True);
            Assert.That(CrowsUseCase.IsDisturbed(house, new List<Transform> { null, far }, none), Is.False);
        }

        [Test]
        public void IsDisturbed_AnActiveBossWithinTenMetres()
        {
            var house = new Bounds(Vector3.zero, new Vector3(10f, 10f, 10f));
            var tanks = new List<Transform>();
            GameObject boss = Spawn("Boss", new Vector3(0f, 0f, 14f)); // 9 m out
            Assert.That(CrowsUseCase.IsDisturbed(house, tanks, new List<Transform> { boss.transform }), Is.True);
            boss.SetActive(false);
            Assert.That(CrowsUseCase.IsDisturbed(house, tanks, new List<Transform> { boss.transform }), Is.False);
        }

        [Test]
        public void ScareFlocksHitNear_AHitByTheHouse_PutsItsFlockUp()
        {
            Random.InitState(13);
            var context = new CrowsContext();
            context.Houses.Add(House(FarAway + new Vector3(50f, 0f, 0f)));
            var flock = new CrowFlock { Home = House(FarAway), State = CrowFlockState.Sitting };
            context.Flocks.Add(flock);

            // No voxels bitten, or too far (the house's bounds grown by 6 + 2 * radius): nothing.
            CrowsUseCase.ScareFlocksHitNear(context, FarAway + new Vector3(3f, 0f, 0f), 1f, 0, 0f);
            CrowsUseCase.ScareFlocksHitNear(context, FarAway + new Vector3(5f, 0f, 0f), 1f, 10, 0f);
            Assert.That(flock.State, Is.EqualTo(CrowFlockState.Sitting));

            CrowsUseCase.ScareFlocksHitNear(context, FarAway + new Vector3(3f, 0f, 0f), 1f, 10, 0f);
            Assert.That(flock.State, Is.EqualTo(CrowFlockState.Moving));
        }

        // ---- Houses ----

        [Test]
        public void RefreshHouses_TakesOnlyBigStandingNonTerrainBodies_AndWaitsThreeSeconds()
        {
            var context = new CrowsContext();
            context.Houses.Add(null);
            CrowsUseCase.RefreshHouses(context, 4f);
            Assert.That(context.HousesAt, Is.EqualTo(7f));
            foreach (VoxelBody house in context.Houses)
            {
                Assert.That(house, Is.Not.Null);
                Assert.That(house.IsTerrain, Is.False);
                Assert.That(house.SolidCount, Is.GreaterThanOrEqualTo(2000));
            }
        }

        [Test]
        public void RefreshTanks_TakesTheLiveTanks_AndWaitsHalfASecond()
        {
            var context = new CrowsContext();
            context.Tanks.Add(null);
            CrowsUseCase.RefreshTanks(context, 4f);
            Assert.That(context.TanksAt, Is.EqualTo(4.5f));
            Assert.That(context.Tanks, Has.None.Null);
        }

        [Test]
        public void PickOtherHouse_NoneOrNullOnes_IsNull()
        {
            Random.InitState(1);
            Assert.That(CrowsUseCase.PickOtherHouse(new List<VoxelBody>(), null), Is.Null);
            Assert.That(CrowsUseCase.PickOtherHouse(new List<VoxelBody> { null, null }, null), Is.Null);
        }

        [Test]
        public void PickOtherHouse_TheOnlyOne_EvenIfItIsTheSame_ElseNotTheSame()
        {
            Random.InitState(1);
            VoxelBody a = House(FarAway);
            VoxelBody b = House(FarAway + Vector3.right * 20f);
            Assert.That(CrowsUseCase.PickOtherHouse(new List<VoxelBody> { a }, a), Is.SameAs(a));
            for (int i = 0; i < 10; i++)
                Assert.That(CrowsUseCase.PickOtherHouse(new List<VoxelBody> { a, b }, a), Is.Not.SameAs(a));
        }

        [Test]
        public void TryPerchOn_NoHouseOrNoRoof_Fails()
        {
            Assert.That(CrowsUseCase.TryPerchOn(null, out _), Is.False);
            Assert.That(CrowsUseCase.TryPerchOn(House(FarAway), out _), Is.False);
        }

        [Test]
        public void TryPerchOn_ARoofTwoAndAHalfMetresUp_IsWhereItSits()
        {
            Random.InitState(3);
            VoxelBody house = House(FarAway);
            var roof = house.gameObject.AddComponent<BoxCollider>();
            roof.center = new Vector3(0f, 2f, 0f);
            roof.size = new Vector3(2f, 1f, 2f);
            Physics.SyncTransforms();

            Assert.That(CrowsUseCase.TryPerchOn(house, out Vector3 perch), Is.True);
            Assert.That(perch.y, Is.EqualTo(FarAway.y + 2.5f).Within(1e-3f));
            Assert.That(Mathf.Abs(perch.x - FarAway.x), Is.LessThanOrEqualTo(0.6f));
            Assert.That(Mathf.Abs(perch.z - FarAway.z), Is.LessThanOrEqualTo(0.6f));
        }

        [Test]
        public void TryGroundBy_NoHouseOrNoVoxelGround_Fails()
        {
            Assert.That(CrowsUseCase.TryGroundBy(null, out _), Is.False);
            VoxelBody house = House(FarAway);
            GameObject floor = Spawn("Floor", FarAway + Vector3.down * 1f);
            floor.AddComponent<BoxCollider>().size = new Vector3(40f, 1f, 40f);
            Physics.SyncTransforms();
            // A plain floor is not voxel terrain.
            Assert.That(CrowsUseCase.TryGroundBy(house, out _), Is.False);
        }

        // ---- Voices ----

        [Test]
        public void Caw_NextOneInTwentyFiveToFortySeconds()
        {
            Random.InitState(14);
            var flock = new CrowFlock();
            CrowsUseCase.Caw(new CrowsContext(), flock, 100f);
            Assert.That(flock.CawAt, Is.InRange(125f, 140f));
        }

        [Test]
        public void PlayFlockSound_NoClip_StaysQuiet()
        {
            var context = new CrowsContext();
            var flock = new CrowFlock { Voice = Spawn("Voice", Vector3.zero).AddComponent<AudioSource>() };
            CrowsUseCase.PlayFlockSound(context, flock, true, 10f);
            Assert.That(context.VoiceQuietUntil, Is.EqualTo(0f));
            Assert.That(flock.VoiceStop, Is.EqualTo(0f));
        }

        [Test]
        public void PlayFlockSound_Scared_FullVolumeForTwoSeconds_ThenFifteenQuiet()
        {
            Random.InitState(15);
            var context = new CrowsContext { FlockClip = AudioClip.Create("flock", 4410, 1, 44100, false) };
            var flock = new CrowFlock
            {
                Voice = Spawn("Voice", Vector3.zero).AddComponent<AudioSource>(),
                State = CrowFlockState.Moving,
                MoveFrom = new Vector3(1f, 2f, 3f),
            };
            try
            {
                CrowsUseCase.PlayFlockSound(context, flock, true, 10f);
                Assert.That(flock.VoiceStop, Is.EqualTo(12f));
                Assert.That(context.VoiceQuietUntil, Is.EqualTo(25f));
                Assert.That(flock.Voice.volume, Is.EqualTo(1f));
                Assert.That(flock.Voice.clip, Is.SameAs(context.FlockClip));
                Assert.That(flock.Voice.transform.position, Is.EqualTo(flock.MoveFrom));
                Assert.That(flock.Voice.pitch, Is.InRange(0.95f, 1.08f));

                // Within the quiet gap a second flock stays silent.
                var other = new CrowFlock { Voice = Spawn("Voice", Vector3.zero).AddComponent<AudioSource>() };
                CrowsUseCase.PlayFlockSound(context, other, false, 20f);
                Assert.That(other.VoiceStop, Is.EqualTo(0f));
            }
            finally
            {
                Object.DestroyImmediate(context.FlockClip);
            }
        }

        [Test]
        public void RefreshTanks_TakesTheHandedInTanks_PutTogetherOnly()
        {
            var body = Spawn("Tank", Vector3.zero).transform;
            var tank = new Atomic.Entities.Entity();
            tank.AddTransform(body);
            var context = new CrowsContext { LiveTanks = new Atomic.Entities.IEntity[] { tank, new Atomic.Entities.Entity() } };

            CrowsUseCase.RefreshTanks(context, 1f);

            Assert.That(context.Tanks, Is.EqualTo(new[] { body }));
        }

        [Test]
        public void PlayFlockSound_QuietUnderTheAlarm()
        {
            AudioSource voice = Spawn("Voice", Vector3.zero).AddComponent<AudioSource>();
            var context = new CrowsContext { FlockClip = AudioClip.Create("Flock", 441, 1, 44100, false), Alarm = true };
            var flock = new CrowFlock { Voice = voice };

            CrowsUseCase.PlayFlockSound(context, flock, true, 10f);

            Assert.That(voice.clip, Is.Null, "no racket while the player is under attack");
            Object.DestroyImmediate(context.FlockClip);
        }

        [Test]
        public void FadeVoice_NotPlaying_LeavesTheVolume()
        {
            AudioSource voice = Spawn("Voice", Vector3.zero).AddComponent<AudioSource>();
            voice.volume = 0.7f;
            CrowsUseCase.FadeVoice(new CrowFlock { Voice = voice }, 10f, 0.1f, false);
            Assert.That(voice.volume, Is.EqualTo(0.7f).Within(1e-5f));
            Assert.DoesNotThrow(() => CrowsUseCase.FadeVoice(new CrowFlock(), 10f, 0.1f, true));
        }

        [Test]
        public void IsNearPlayer_AFlyingCrowWithinFourteenMetres()
        {
            Transform tank = Spawn("Tank", Vector3.zero).transform;
            var flock = new CrowFlock();
            flock.Crows.Add(MakeCrow(new Vector3(20f, 0f, 0f), CrowState.Flying));
            flock.Crows.Add(MakeCrow(new Vector3(5f, 0f, 0f), CrowState.Perched));
            Assert.That(CrowsUseCase.IsNearPlayer(flock, null), Is.False);
            Assert.That(CrowsUseCase.IsNearPlayer(flock, tank), Is.False);
            flock.Crows.Add(MakeCrow(new Vector3(0f, 10f, 0f), CrowState.Flying));
            Assert.That(CrowsUseCase.IsNearPlayer(flock, tank), Is.True);
        }

        // ---- Generic ----

        [Test]
        public void FadeOut_TakesTheVolumeDownAtFullPerSeconds_AndStopsAtZero()
        {
            AudioSource source = Spawn("Voice", Vector3.zero).AddComponent<AudioSource>();
            source.volume = 1f;
            CrowsUseCase.FadeOut(source, 0.15f, 0.3f);
            Assert.That(source.volume, Is.EqualTo(0.5f).Within(1e-5f));
            CrowsUseCase.FadeOut(source, 0.3f, 0.3f);
            Assert.That(source.volume, Is.EqualTo(0f));
            Assert.That(source.isPlaying, Is.False);
        }

    }
}
