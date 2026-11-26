using System.Collections.Generic;
using AIKit;
using Game.Horde;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>The skinned zombie's moves as plain functions (<see cref="ZombieChaseUseCase"/>).</summary>
    public sealed class ZombieChaseUseCaseTests
    {
        [Test]
        public void Flat_DropsTheHeight()
        {
            Assert.AreEqual(new Vector3(3f, 0f, -4f),
                ZombieChaseUseCase.Flat(new Vector3(1f, 2f, 4f), new Vector3(4f, 7f, 0f)));
        }

        [Test]
        public void ShouldReplan_EveryReplanSeconds_OrAtOnceWithNoPath()
        {
            float since = 0f;
            Assert.IsFalse(ZombieChaseUseCase.ShouldReplan(ref since, 0.6f, false));
            Assert.IsTrue(ZombieChaseUseCase.ShouldReplan(ref since, 0.6f, false), "1.2 s");
            Assert.AreEqual(0f, since, "the timer starts over");
            Assert.IsTrue(ZombieChaseUseCase.ShouldReplan(ref since, 0.1f, true), "no path: at once");
        }

        [Test]
        public void IsLost_NoGraphOrOffIt()
        {
            Assert.IsTrue(ZombieChaseUseCase.IsLost(NavVerdict.NoGraph));
            Assert.IsTrue(ZombieChaseUseCase.IsLost(NavVerdict.OffGraph));
            foreach (NavVerdict verdict in System.Enum.GetValues(typeof(NavVerdict)))
                if (verdict != NavVerdict.NoGraph && verdict != NavVerdict.OffGraph)
                    Assert.IsFalse(ZombieChaseUseCase.IsLost(verdict), verdict.ToString());
        }

        [Test]
        public void ChaseDirection_ThePathFirst_ElseStraightAtTheTank()
        {
            var path = new Vector3(0f, 0f, 0.5f);
            Assert.AreEqual(path, ZombieChaseUseCase.ChaseDirection(true, path, new Vector3(10f, 0f, 0f)));
            Assert.AreEqual(Vector3.right, ZombieChaseUseCase.ChaseDirection(false, path, new Vector3(10f, 0f, 0f)));
            Assert.AreEqual(Vector3.zero, ZombieChaseUseCase.ChaseDirection(false, path, Vector3.zero));
        }

        [Test]
        public void ToPlace_NoRing_Stands()
        {
            Assert.AreEqual(Vector3.zero, ZombieChaseUseCase.ToPlace(new Vector3(0f, 0f, -10f), Vector3.zero,
                Vector3.right, Vector3.forward, 0, 0, float2.zero, 0f));
        }

        [Test]
        public void ToPlace_FarFromItsPlace_WalksAtFullPaceOnTheGround()
        {
            var half = new float2(1.75f, 3.25f);
            float length = HordeHullRing.Length(half, ZombieRing.STANDOFF);
            int count = HordeHullRing.SlotCount(half, ZombieRing.STANDOFF, ZombieRing.SPACING);
            foreach (int slot in new[] { 0, -1 })
            {
                Vector3 move = ZombieChaseUseCase.ToPlace(new Vector3(0f, 0f, -12f), Vector3.zero, Vector3.right,
                    Vector3.forward, slot, count, half, length);
                Assert.AreEqual(0f, move.y);
                Assert.AreEqual(1f, move.magnitude, 1e-4f, $"slot {slot}");
            }
        }

        [Test]
        public void Separation_PushesAwayFromTheNear_OnlyWithinReach()
        {
            using var rig = new AITestRig();
            AITestRig.Zombie a = rig.AddZombie(new Vector3(0f, 0f, 0f));
            AITestRig.Zombie b = rig.AddZombie(new Vector3(0.8f, 0f, 0f));
            AITestRig.Zombie far = rig.AddZombie(new Vector3(-5f, 0f, 0f));
            var members = new List<ZombieChaseBehaviour> { a.Behaviour, b.Behaviour, far.Behaviour };

            Vector3 push = ZombieChaseUseCase.Separation(a.Behaviour, a.Behaviour.Position, members);
            Assert.Less(push.x, 0f, "away from the one on its right");
            Assert.AreEqual(1f - 0.8f / ZombieChaseUseCase.SEPARATION, push.magnitude, 1e-3f, "the far one adds nothing");
            Assert.AreEqual(0f, push.y);
        }

        [Test]
        public void Press_AddsThePush_AtMostUnit_FacesWhenStill()
        {
            Vector3 move = ZombieChaseUseCase.Press(Vector3.forward, Vector3.right, out bool face);
            Assert.AreEqual(1f, move.magnitude, 1e-5f);
            Assert.Greater(move.x, 0f);
            Assert.IsFalse(face);

            move = ZombieChaseUseCase.Press(Vector3.zero, Vector3.zero, out face);
            Assert.AreEqual(Vector3.zero, move);
            Assert.IsTrue(face);
        }

        [Test]
        public void Drive_WalksWhatWasPressed_OrFacesTheTank()
        {
            var walker = new FakeWalker();
            ZombieChaseUseCase.Drive(walker, Vector3.forward * 0.5f, false, true, Vector3.right, 0.1f);
            Assert.AreEqual(Vector3.forward * 0.5f, walker.Moved);
            Assert.AreEqual(0.5f, walker.Speed, 1e-6f);
            Assert.AreEqual(Vector3.zero, walker.Faced);
            Assert.AreEqual(1, walker.Applied);

            walker = new FakeWalker();
            ZombieChaseUseCase.Drive(walker, Vector3.zero, true, true, Vector3.right, 0.1f);
            Assert.AreEqual(Vector3.right, walker.Faced);
            Assert.AreEqual(1, walker.Applied);

            walker = new FakeWalker();
            ZombieChaseUseCase.Drive(walker, Vector3.zero, true, false, Vector3.right, 0.1f);
            Assert.AreEqual(Vector3.zero, walker.Faced, "no tank: nothing to face");
            Assert.AreEqual(1, walker.Applied);
        }

        private sealed class FakeWalker : IAgentActuator
        {
            public Vector3 Moved;
            public float Speed;
            public Vector3 Faced;
            public int Applied;

            public AgentBodyInfo Body => default;

            public void Move(Vector3 direction, float speedScale = 1f)
            {
                Moved = direction;
                Speed = speedScale;
            }

            public void SetVertical(float axis)
            {
            }

            public void Face(Vector3 direction) => Faced = direction;

            public void Jump(float holdTime)
            {
            }

            public float HoldTimeForHeight(float rise) => 0f;

            public void Crouch(bool crouch)
            {
            }

            public void DropThrough()
            {
            }

            public void Stop()
            {
            }

            public void Apply(float dt) => Applied++;
        }
    }
}
