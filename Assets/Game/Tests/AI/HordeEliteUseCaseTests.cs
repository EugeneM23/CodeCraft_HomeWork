using Atomic.Entities;
using Game.Horde;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>
    /// The horde's big ones on the HUD (<see cref="HordeEliteUseCase"/>, <see cref="EliteStatusUseCase"/>): the bar follows the
    /// first, hears its health at most 10 times a second on a change, moves on when it dies while others live, and the
    /// last death is the HUD's Died; a new arena drops it.
    /// </summary>
    public sealed class HordeEliteUseCaseTests
    {
        private sealed class HudContext : Entity, IGameContext
        {
        }

        private HudContext _hud; // the level whose elite bar the horde reports to (EliteStatusUseCase)

        private HordeNavGrid _grid;
        private HordeFlowField _flow;
        private HordeSimulation _sim;

        [SetUp]
        public void SetUp()
        {
            _hud = new HudContext();
            _grid = new HordeNavGrid(HordeNavGridSettings.Cover(float2.zero, new float2(40f, 40f), 1f));
            using (var heights = new NativeArray<float>(_grid.CellCount, Allocator.Temp))
                _grid.SetHeights(heights);
            _flow = new HordeFlowField(_grid);
            HordeSettings settings = HordeSettings.Default;
            settings.Speed = 0f;
            _sim = new HordeSimulation(16, _grid, _flow, settings);
            HordeKind brute = HordeKind.Brute;
            brute.Speed = 0f;
            _sim.SetKind(HordeKinds.BRUTE, brute);
        }

        [TearDown]
        public void TearDown()
        {
            _sim.Dispose();
            _flow.Dispose();
            _grid.Dispose();
        }

        [Test]
        public void Appeared_TheFirstIsFollowed_LaterOnesAreOnlyCounted()
        {
            HordeEliteTrack elite = HordeEliteTrack.None;
            elite.Hud = _hud;

            HordeEliteUseCase.Appeared(ref elite, 3, 7);

            Assert.AreEqual(3, elite.Slot);
            Assert.AreEqual(7, elite.Version);
            Assert.AreEqual(1, elite.Count);
            Assert.AreEqual(1f, elite.Share);
            Assert.IsTrue(EliteStatusUseCase.IsAlive(_hud));
            Assert.AreEqual(1f, EliteStatusUseCase.Health01(_hud));

            HordeEliteUseCase.Appeared(ref elite, 5, 1);

            Assert.AreEqual(3, elite.Slot, "the bar stays on the first");
            Assert.AreEqual(2, elite.Count);
        }

        [Test]
        public void ReportHealth_AtMostTenTimesASecond_OnAChange()
        {
            int slot = Brute(20f);
            HordeEliteTrack elite = HordeEliteTrack.None;
            elite.Hud = _hud;
            HordeEliteUseCase.Appeared(ref elite, slot, _sim.Version(slot));
            _sim.Damage(slot, _sim.Version(slot), _sim.GetMaxHealth(slot) * 0.25f);
            Step();

            HordeEliteUseCase.ReportHealth(ref elite, _sim, 0.05f);
            Assert.AreEqual(1f, elite.Share, "not yet: a tenth of a second has not passed");
            Assert.AreEqual(1f, EliteStatusUseCase.Health01(_hud));

            HordeEliteUseCase.ReportHealth(ref elite, _sim, 0.06f);
            Assert.AreEqual(0.75f, elite.Share, 1e-4f);
            Assert.AreEqual(0.75f, EliteStatusUseCase.Health01(_hud), 1e-4f);
            Assert.AreEqual(0f, elite.Timer);

            HordeEliteUseCase.ReportHealth(ref elite, _sim, 0.2f);
            Assert.AreEqual(0f, elite.Timer, "unchanged health: the timer still starts over");
            Assert.That(() => { HordeEliteUseCase.ReportHealth(ref elite, _sim, 0.2f); }, NoAllocation.Constraint);
        }

        [Test]
        public void ReportHealth_WithNoBigOne_DoesNothing()
        {
            HordeEliteTrack elite = HordeEliteTrack.None;
            elite.Hud = _hud;

            HordeEliteUseCase.ReportHealth(ref elite, _sim, 1f);

            Assert.AreEqual(0f, elite.Timer);
            Assert.IsFalse(EliteStatusUseCase.IsAlive(_hud));
        }

        [Test]
        public void Died_TheBarMovesToAnotherLiveOne_AndTheLastIsTheHudsDied()
        {
            int first = Brute(10f);
            int second = Brute(20f);
            HordeEliteTrack elite = HordeEliteTrack.None;
            elite.Hud = _hud;
            HordeEliteUseCase.Appeared(ref elite, first, _sim.Version(first));
            HordeEliteUseCase.Appeared(ref elite, second, _sim.Version(second));

            _sim.Kill(first);
            HordeEliteUseCase.Died(ref elite, _sim, first);

            Assert.AreEqual(second, elite.Slot);
            Assert.AreEqual(_sim.Version(second), elite.Version);
            Assert.AreEqual(1, elite.Count);
            Assert.AreEqual(-1f, elite.Share, "its health goes out with the next report");
            Assert.IsTrue(EliteStatusUseCase.IsAlive(_hud), "no Died while one lives");

            _sim.Kill(second);
            HordeEliteUseCase.Died(ref elite, _sim, second);

            Assert.AreEqual(-1, elite.Slot);
            Assert.AreEqual(0, elite.Count);
            Assert.IsFalse(EliteStatusUseCase.IsAlive(_hud));
        }

        [Test]
        public void Died_OfOneNotFollowed_OnlyCountsIt_AndOneCountedButNotFoundEndsTheBar()
        {
            HordeEliteTrack elite = HordeEliteTrack.None;
            elite.Hud = _hud;
            HordeEliteUseCase.Appeared(ref elite, 0, 0);
            HordeEliteUseCase.Appeared(ref elite, 1, 0);

            HordeEliteUseCase.Died(ref elite, _sim, 1);
            Assert.AreEqual(0, elite.Slot);
            Assert.AreEqual(1, elite.Count);

            elite.Count = 2; // counted, but no big one lives in the simulation
            HordeEliteUseCase.Died(ref elite, _sim, 0);
            Assert.AreEqual(-1, elite.Slot);
            Assert.AreEqual(0, elite.Count);
            Assert.IsFalse(EliteStatusUseCase.IsAlive(_hud));
        }

        [Test]
        public void Forget_DropsTheBar_AndCountsNone()
        {
            HordeEliteTrack elite = HordeEliteTrack.None;
            elite.Hud = _hud;
            HordeEliteUseCase.Appeared(ref elite, 2, 0);
            HordeEliteUseCase.Appeared(ref elite, 4, 0);

            HordeEliteUseCase.Forget(ref elite);

            Assert.AreEqual(-1, elite.Slot);
            Assert.AreEqual(0, elite.Count);
            Assert.IsFalse(EliteStatusUseCase.IsAlive(_hud));

            EliteStatusUseCase.ReportAppeared(_hud, 0.5f); // someone else's bar
            HordeEliteUseCase.Forget(ref elite);
            Assert.IsTrue(EliteStatusUseCase.IsAlive(_hud), "the horde followed none: nothing to drop");
        }

        private int Brute(float x) => _sim.Spawn(new float3(x, 0f, 20f), 0f, HordeKinds.BRUTE);

        private void Step()
        {
            _sim.Schedule(0.02f, default);
            _sim.Complete();
        }
    }
}
