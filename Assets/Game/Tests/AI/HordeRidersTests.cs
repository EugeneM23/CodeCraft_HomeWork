using System.Collections.Generic;
using System.Reflection;
using Game.Horde;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>
    /// Zombies leaping onto the tank (<see cref="HordeRiders"/>): a box "tank" with a body on a flat grid, a crawler by
    /// its side. Leap → cling → tear (damage), shaken off by a hard pivot and walking again, killed on the hull with the
    /// corpse put beside it, the cap of riders, no allocations while tearing.
    /// </summary>
    public sealed class HordeRidersTests
    {
        private const float DT = 1f / 30f;
        private static readonly Vector3 HullCenter = new(0f, 0.8f, 0f);
        private static readonly Vector3 HullHalf = new(1.5f, 0.8f, 3f);

        private HordeNavGrid _grid;
        private HordeFlowField _field;
        private HordeSimulation _sim;
        private HordeRiders _riders;
        private GameObject _tank;
        private Rigidbody _body;
        private readonly List<HordeRiderState> _states = new();

        private bool _leapWas;

        [SetUp]
        public void SetUp()
        {
            // Leaping onto the tank is off in the game for now (HordeRiderOptions.LeapOntoTank); these tests keep the code alive.
            _leapWas = HordeRiderOptions.LeapOntoTank;
            HordeRiderOptions.LeapOntoTank = true;
            _grid = new HordeNavGrid(HordeNavGridSettings.Cover(new float2(-20f, -20f), new float2(20f, 20f), 0.5f));
            using (var heights = new NativeArray<float>(_grid.CellCount, Allocator.Temp))
                _grid.SetHeights(heights);
            _field = new HordeFlowField(_grid);
            HordeSettings settings = HordeSettings.Default;
            settings.Speed = 0f;
            _sim = new HordeSimulation(32, _grid, _field, settings);
            HordeKind crawler = HordeKind.Crawler;
            crawler.Speed = 0f; // they stand: the tests place them
            _sim.SetKind(HordeKinds.CRAWLER, crawler);

            _tank = new GameObject("RiderTestTank");
            _tank.transform.position = new Vector3(0f, 0f, 0f);
            var box = _tank.AddComponent<BoxCollider>();
            box.center = HullCenter;
            box.size = HullHalf * 2f;
            _body = _tank.AddComponent<Rigidbody>();
            _body.useGravity = false;
            Physics.SyncTransforms();

            var options = new HordeRiderOptions();
            HordeRidingSettings s = HordeRidingSettings.Default;
            s.LeapChance = 1000f; // every monster in range leaps at the first scan
            s.LeapGap = 0f;
            options.settings = s;
            _riders = new HordeRiders(options, null, new HordeOptions(), 1f);
            _riders.Bind(null, _tank.transform, _body, HullCenter, HullHalf);
            _states.Clear();
            HordeRiderEvents.StateChanged += OnState;
        }

        [TearDown]
        public void TearDown()
        {
            HordeRiderOptions.LeapOntoTank = _leapWas;
            HordeRiderEvents.StateChanged -= OnState;
            _riders.Dispose();
            _sim.Dispose();
            _field.Dispose();
            _grid.Dispose();
            Object.DestroyImmediate(_tank);
        }

        private void OnState(HordeRiderInfo info) => _states.Add(info.State);

        private HordeTank Tank() => new()
        {
            Present = true,
            Center = (float3)_tank.transform.TransformPoint(HullCenter),
            Rotation = _tank.transform.rotation,
            HalfExtents = HullHalf,
            Velocity = _body.linearVelocity
        };

        /// <summary>A game frame: the step's results, the riders, the next step.</summary>
        private void Frame(int frames = 1)
        {
            for (int i = 0; i < frames; i++)
            {
                _sim.Complete();
                _riders.Tick(_sim, _grid, DT);
                _sim.ClearDeaths();
                _sim.Schedule(DT, Tank());
            }

            _sim.Complete();
        }

        private int SpawnBeside() => _sim.Spawn(new float3(2.5f, 0f, 0.5f), -math.PI * 0.5f);

        [Test]
        public void ACrawlerBesideASlowTank_LeapsOn_ClingsAndTears_AndHurtsTheTank()
        {
            int m = SpawnBeside();
            Frame(45); // 1.5 s

            Assert.AreEqual(1, _riders.Count, "states: " + string.Join(",", _states));
            HordeRiderInfo rider = _riders.GetRider(0);
            Assert.AreEqual(m, rider.Slot);
            Assert.AreEqual(HordeRiderState.Tearing, rider.State);
            Assert.AreEqual(HordeState.Riding, _sim.GetState(m));
            Assert.AreEqual(1.6f, rider.Feet.y, 0.05f, "feet on the hull's top");
            Assert.LessOrEqual(math.abs(rider.Feet.x), HullHalf.x + 0.01f, "on the hull, not beside it");
            CollectionAssert.AreEqual(new[] { HordeRiderState.Leaping, HordeRiderState.Clinging, HordeRiderState.Tearing }, _states);
            Assert.Greater(_riders.TakeDamage(), 0f, "it strikes the tank");
            Assert.AreEqual((float3)rider.Feet, _sim.GetTargetPosition(m), "combat aims at it where it rides");
        }

        [Test]
        public void AHardPivot_ShakesItOff_AndItLandsAndWalksAgain()
        {
            int m = SpawnBeside();
            Frame(45);
            Assert.AreEqual(HordeRiderState.Tearing, _riders.GetRider(0).State);

            _body.angularVelocity = new Vector3(0f, 2.5f, 0f);
            Frame(60);

            Assert.Contains(HordeRiderState.ShakenOff, _states);
            Assert.AreEqual(HordeRiderState.None, _states[_states.Count - 1], "landed");
            Assert.AreEqual(0, _riders.Count);
            Assert.AreEqual(HordeState.Walk, _sim.GetState(m), "back with the crowd");
            float3 p = _sim.GetPosition(m);
            Assert.AreEqual(0f, p.y, 0.01f, "on the ground");
            Assert.Greater(math.max(math.abs(p.x) - HullHalf.x, math.abs(p.z) - HullHalf.z), 0f, "off the hull");
        }

        [Test]
        public void CalmDriving_DoesNotShakeItOff()
        {
            _body.linearVelocity = new Vector3(0f, 0f, 2.5f); // slow enough for a leap
            _body.angularVelocity = new Vector3(0f, 0.4f, 0f);
            SpawnBeside();
            Frame(150);
            Assert.AreEqual(1, _riders.Count);
            Assert.AreEqual(HordeRiderState.Tearing, _riders.GetRider(0).State);
        }

        [Test]
        public void HitsKnockItLoose()
        {
            int m = SpawnBeside();
            Frame(45);
            int version = _sim.Version(m);
            for (int i = 0; i < 3; i++)
            {
                _sim.Damage(m, version, 2f);
                Frame();
            }

            Frame(60);
            Assert.AreEqual(HordeState.Walk, _sim.GetState(m), "fell off and walks");
        }

        [Test]
        public void KilledOnTheTank_ItsCorpseLiesBesideTheHull()
        {
            int m = SpawnBeside();
            Frame(45);
            var died = new List<HordeRiderInfo>();
            void OnDied(HordeRiderInfo info) => died.Add(info);
            HordeRiderEvents.Died += OnDied;
            try
            {
                _sim.Damage(m, _sim.Version(m), 1000f);
                _sim.Schedule(DT, Tank());
                _sim.Complete();
                _riders.Tick(_sim, _grid, DT);

                Assert.AreEqual(1, died.Count);
                Assert.AreEqual(0, _riders.Count);
                Assert.AreEqual(1, _sim.Deaths.Length);
                float3 corpse = _sim.Deaths[0].Position;
                Assert.AreEqual(0f, corpse.y, 0.01f, "on the ground, not in the air");
                Assert.Greater(math.max(math.abs(corpse.x) - HullHalf.x, math.abs(corpse.z) - HullHalf.z), 0f, "beside the hull, not under it");
            }
            finally
            {
                HordeRiderEvents.Died -= OnDied;
            }
        }

        [Test]
        public void NoMoreRidersThanPoints()
        {
            for (int i = 0; i < 12; i++)
                _sim.Spawn(new float3(i % 2 == 0 ? 2.4f : -2.4f, 0f, -2.5f + (i / 2) * 1f), 0f);
            Frame(90);
            Assert.AreEqual(HordeRiders.MAX_RIDERS, _riders.Count);
        }

        /// <summary>The SetUp's quick-leaping options with <paramref name="maxRiders"/> places; the riders made anew and bound.</summary>
        private HordeRiderOptions Rebuild(int maxRiders = 6, bool alwaysLeap = false, HordeOptions horde = null, int scurriers = 0)
        {
            var options = new HordeRiderOptions { alwaysLeap = alwaysLeap };
            HordeRidingSettings s = HordeRidingSettings.Default;
            s.LeapChance = 1000f;
            s.LeapGap = 0f;
            s.MaxRiders = maxRiders;
            s.Scurriers = scurriers;
            options.settings = s;
            _riders.Dispose();
            _riders = new HordeRiders(options, null, horde ?? new HordeOptions(), 1f);
            _riders.Bind(null, _tank.transform, _body, HullCenter, HullHalf);
            return options;
        }

        [Test]
        public void MaxRidersAboveSix_GivesMorePlacesOverTheDeck_AndThatManyRide()
        {
            Rebuild(48);
            const int crowd = 16;
            for (int i = 0; i < crowd; i++)
                _sim.Spawn(new float3(i % 2 == 0 ? 2.4f : -2.4f, 0f, -3.5f + (i / 2) * 1f), 0f);
            Frame(150); // 5 s: one leap a scan, then the flight and the cling

            Assert.Greater(_riders.Count, HordeRiders.MAX_RIDERS, "more than the zombies' six");
            Assert.AreEqual(crowd, _riders.Count, "every crawler in range found a place");
            var points = new HashSet<HordeAttachPoint>();
            for (int n = 0; n < _riders.Count; n++)
            {
                HordeRiderInfo rider = _riders.GetRider(n);
                Assert.IsTrue(points.Add(rider.Point), "one rider a place: " + rider.Point);
                Assert.Less((int)rider.Point, 48, "the places are the asked-for 48");
                Assert.AreEqual(HordeRiderState.Tearing, rider.State, "rider " + n);
                Assert.AreEqual(1.6f, rider.Feet.y, 0.05f, "feet on the hull's top (rider " + n + ")");
                Assert.LessOrEqual(math.abs(rider.Feet.x), HullHalf.x + 0.01f, "on the deck, not beside it (rider " + n + ")");
                Assert.LessOrEqual(math.abs(rider.Feet.z), HullHalf.z + 0.01f, "on the deck, not beside it (rider " + n + ")");
            }
        }

        [Test]
        public void SeatsTaken_ScurriersGetOn_OverTheSeated_RunAbout_AndDoNotTear()
        {
            Rebuild(2, scurriers: 3);
            for (int i = 0; i < 12; i++)
                _sim.Spawn(new float3(i % 2 == 0 ? 2.4f : -2.4f, 0f, -2.5f + (i / 2) * 1f), 0f);
            Frame(120);

            Assert.AreEqual(5, _riders.Count, "two seated and three scurriers, no more");
            int tearing = 0, scurrying = 0;
            var before = new float3[_riders.Count];
            for (int n = 0; n < _riders.Count; n++)
            {
                HordeRiderInfo rider = _riders.GetRider(n);
                before[n] = rider.Feet;
                if (rider.State == HordeRiderState.Tearing)
                    tearing++;
                else if (rider.State == HordeRiderState.Clinging)
                {
                    scurrying++;
                    Assert.Greater(rider.Feet.y, 1.6f + 0.05f, "over the seated ones, not in them");
                    Assert.LessOrEqual(math.abs(rider.Feet.x), HullHalf.x + 0.01f, "on the deck");
                }
            }
            Assert.AreEqual(2, tearing, "only the seated tear");
            Assert.AreEqual(3, scurrying);

            Frame(90);
            int moved = 0;
            for (int n = 0; n < _riders.Count; n++)
                if (_riders.GetRider(n).State == HordeRiderState.Clinging && math.distance(before[n].xz, _riders.GetRider(n).Feet.xz) > 0.2f)
                    moved++;
            Assert.Greater(moved, 0, "they run about");
        }

        [Test]
        public void MaxRidersBelowSix_StillCapsTheRiders()
        {
            Rebuild(2);
            for (int i = 0; i < 12; i++)
                _sim.Spawn(new float3(i % 2 == 0 ? 2.4f : -2.4f, 0f, -2.5f + (i / 2) * 1f), 0f);
            Frame(90);
            Assert.AreEqual(2, _riders.Count, "the settings' cap still holds below the six places");
        }

        [Test]
        public void AlwaysLeap_IsActive_WhileTheGamesSwitchIsOff()
        {
            HordeRiderOptions.LeapOntoTank = false; // TearDown puts it back
            var always = new HordeRiderOptions { alwaysLeap = true };
            var plain = new HordeRiderOptions { alwaysLeap = false };
            var off = new HordeRiderOptions { alwaysLeap = true, enabled = false };

            Assert.IsTrue(always.Active, "alwaysLeap: on despite LeapOntoTank");
            Assert.IsTrue(always.Leaps(HordeKinds.CRAWLER));
            Assert.IsFalse(plain.Active, "no alwaysLeap: the game's switch rules");
            Assert.IsFalse(plain.Leaps(HordeKinds.CRAWLER));
            Assert.IsFalse(off.Active, "the level's own switch still turns it off");

            HordeRiderOptions.LeapOntoTank = true;
            Assert.IsTrue(plain.Active, "the game's switch on: every enabled horde leaps");
        }

        [TestCase(true, 1)]
        [TestCase(false, 0)]
        public void AlwaysLeap_ACrawlerLeapsOn_OnlyWithIt_WhileTheGamesSwitchIsOff(bool alwaysLeap, int riders)
        {
            HordeRiderOptions.LeapOntoTank = false;
            Rebuild(alwaysLeap: alwaysLeap);
            SpawnBeside();
            Frame(45);
            Assert.AreEqual(riders, _riders.Count);
        }

        [Test]
        public void BloodPalette_ColoursTheRidersGoo_RedWithout()
        {
            var palette = new[] { new Color(0.85f, 0.8f, 0.45f), new Color(0.6f, 0.55f, 0.3f) };
            Rebuild(horde: new HordeOptions { bloodPalette = palette });
            Color32[] goo = Goo(_riders);
            Color32[] drops = new BloodLook { palette = palette }.ToVoxels();
            Assert.AreEqual(drops[0], goo[0], "the palette's first drop");
            Assert.AreEqual(drops[drops.Length - 1], goo[1], "the palette's last drop");
            Assert.AreEqual((Color32)palette[0], goo[2], "and its first colour, not the red");

            Rebuild(horde: new HordeOptions());
            goo = Goo(_riders);
            Color32[] red = new BloodLook().ToVoxels();
            Assert.AreEqual(red[0], goo[0], "no palette: red blood");
            Assert.AreEqual((Color32)new Color(0.55f, 0.12f, 0.12f), goo[2]);
        }

        /// <summary>The riders' goo colours (private: there is no other way to see them without a scene).</summary>
        private static Color32[] Goo(HordeRiders riders) =>
            (Color32[])typeof(HordeRiders).GetField("_goo", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(riders);

        [Test]
        public void NoLeapsOntoAFastTank()
        {
            SpawnBeside();
            _body.linearVelocity = new Vector3(0f, 0f, 12f);
            Frame(30);
            Assert.AreEqual(0, _riders.Count);
        }

        [Test]
        public void Tearing_AllocatesNothing()
        {
            SpawnBeside();
            Frame(45);
            Frame(30); // warm
            Assert.That(() =>
            {
                _sim.Complete();
                _riders.Tick(_sim, _grid, DT);
                _riders.Draw(new Bounds(Vector3.zero, Vector3.one * 100f));
                _sim.Schedule(DT, Tank());
                _sim.Complete();
            }, NoAllocation.Constraint);
        }
    }
}
