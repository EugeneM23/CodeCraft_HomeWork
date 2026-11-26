using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>
    /// The AI tank's rules (<see cref="TankAIUseCase"/>) as pure functions: the flat nose, the gun's place, the aim, the
    /// sticks of a hold and a drive, stuck and backing off, the cranking engine, the turret on target and the line of fire
    /// (with primitive colliders far over the scene).
    /// </summary>
    public sealed class TankAIUseCaseTests
    {
        private const float EPS = 1e-4f;
        private static readonly Vector3 Far = new(5000f, 1000f, 5000f);

        private readonly List<GameObject> _created = new();
        private readonly RaycastHit[] _hits = new RaycastHit[8];

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject created in _created)
                if (created != null)
                    Object.DestroyImmediate(created);
            _created.Clear();
        }

        private GameObject Box(Vector3 position, Transform parent = null)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (parent == null)
                _created.Add(box);
            else
                box.transform.SetParent(parent, false);
            box.transform.position = position;
            return box;
        }

        private static Vector3 Dir(float degrees) =>
            new(Mathf.Sin(degrees * Mathf.Deg2Rad), 0f, Mathf.Cos(degrees * Mathf.Deg2Rad));

        // ---------- FlatForward, GunPosition, TryAimDirection, AimPointOf ----------

        [Test]
        public void FlatForward_DropsTheHeight_AndFallsBackToWorldForward()
        {
            Assert.That(Vector3.Distance(TankAIUseCase.FlatForward(new Vector3(1f, 1f, 0f)), Vector3.right), Is.LessThan(EPS));
            Assert.That(TankAIUseCase.FlatForward(Vector3.up), Is.EqualTo(Vector3.forward));
        }

        [Test]
        public void GunPosition_IsThePivot_OrAimHeightOverTheHull()
        {
            Vector3 gun = TankAIUseCase.GunPosition(null, new Vector3(1f, 2f, 3f));
            Assert.That(Vector3.Distance(gun, new Vector3(1f, 2f + TankAIUseCase.AIM_HEIGHT, 3f)), Is.LessThan(EPS));
            GameObject pivot = Box(new Vector3(4f, 5f, 6f));
            Assert.That(TankAIUseCase.GunPosition(pivot.transform, Vector3.zero), Is.EqualTo(new Vector3(4f, 5f, 6f)));
        }

        [Test]
        public void TryAimDirection_Normalizes_AndRefusesTooShort()
        {
            Assert.That(TankAIUseCase.TryAimDirection(new Vector3(0f, 0f, 5f), out Vector3 aim), Is.True);
            Assert.That(Vector3.Distance(aim, Vector3.forward), Is.LessThan(EPS));
            Assert.That(TankAIUseCase.TryAimDirection(new Vector3(0.05f, 0f, 0f), out _), Is.False);
        }

        [Test]
        public void AimPointOf_NoTarget_IsZero_AnotherTarget_IsItsPosition()
        {
            var player = new PlayerTank();
            Assert.That(TankAIUseCase.AimPointOf(null, player), Is.EqualTo(Vector3.zero));
            GameObject target = Box(new Vector3(7f, 1f, -2f));
            Assert.That(TankAIUseCase.AimPointOf(target.transform, player), Is.EqualTo(new Vector3(7f, 1f, -2f)));
        }

        // ---------- Turn, HoldStick, DriveStick ----------

        [Test]
        public void Turn_FullStickAtFullTurn_HalfAtHalf_RightIsPositive()
        {
            Assert.That(TankAIUseCase.Turn(Vector3.forward, Dir(90f)), Is.EqualTo(1f));
            Assert.That(TankAIUseCase.Turn(Vector3.forward, Dir(-90f)), Is.EqualTo(-1f));
            Assert.That(TankAIUseCase.Turn(Vector3.forward, Dir(TankAIUseCase.FULL_TURN * 0.5f)), Is.EqualTo(0.5f).Within(1e-3f));
        }

        [Test]
        public void HoldStick_StandsStill_SmallTurnsLeftAlone()
        {
            Assert.That(TankAIUseCase.HoldStick(Vector3.forward, Vector3.zero), Is.EqualTo(Vector2.zero));
            Assert.That(TankAIUseCase.HoldStick(Vector3.forward, Dir(4f)), Is.EqualTo(Vector2.zero), "4° / 35° < 0.15");
            Assert.That(TankAIUseCase.HoldStick(Vector3.forward, Dir(90f) + Vector3.up * 5f), Is.EqualTo(new Vector2(1f, 0f)));
        }

        [Test]
        public void DriveStick_FullAhead_Slower_WhenOffTheNose_TurnsOnTheSpot_WhenBehind()
        {
            Vector2 ahead = TankAIUseCase.DriveStick(Vector3.forward, Vector3.forward * 10f, 1f, true, out bool boost);
            Assert.That(ahead, Is.EqualTo(new Vector2(0f, 1f)));
            Assert.That(boost, Is.True);

            Vector2 aside = TankAIUseCase.DriveStick(Vector3.forward, Dir(90f), 1f, true, out boost);
            Assert.That(aside.x, Is.EqualTo(1f));
            Assert.That(aside.y, Is.EqualTo(0.3f));
            Assert.That(boost, Is.False, "boost only when roughly facing it");

            Vector2 behind = TankAIUseCase.DriveStick(Vector3.forward, Dir(150f), 1f, false, out _);
            Assert.That(behind.y, Is.EqualTo(0f));

            Vector2 reverse = TankAIUseCase.DriveStick(Vector3.forward, Dir(150f), -1f, false, out _);
            Assert.That(reverse.y, Is.EqualTo(-1f), "backing is never scaled");
        }

        // ---------- TickStuck, TickBackup, IsCranking ----------

        [Test]
        public void TickStuck_NotBeforeTheEngineCranks()
        {
            float stuck = 0f, backup = 0f, turn = 0f;
            Assert.That(TankAIUseCase.TickStuck(ref stuck, ref backup, ref turn, 2f, 0f, 1f, 0f, 1f), Is.False);
            Assert.That(stuck, Is.EqualTo(0f));
        }

        [Test]
        public void TickStuck_ThrottlingAndNotMoving_BacksOffToARandomSide()
        {
            float stuck = 0f, backup = 0f, turn = 0f;
            Assert.That(TankAIUseCase.TickStuck(ref stuck, ref backup, ref turn, 10f, 0f, 1f, 0.1f, 1f), Is.False);
            Assert.That(stuck, Is.EqualTo(1f));

            Random.InitState(7);
            float expected = Random.value < 0.5f ? -1f : 1f;
            Random.InitState(7);
            Assert.That(TankAIUseCase.TickStuck(ref stuck, ref backup, ref turn, 10f, 0f, 1f, 0.1f, 1f), Is.True);
            Assert.That(stuck, Is.EqualTo(0f));
            Assert.That(backup, Is.EqualTo(TankAIUseCase.BACKUP_TIME));
            Assert.That(turn, Is.EqualTo(expected));
        }

        [Test]
        public void TickStuck_MovingOrIdle_ResetsTheCount()
        {
            float stuck = 1f, backup = 0f, turn = 0f;
            TankAIUseCase.TickStuck(ref stuck, ref backup, ref turn, 10f, 0f, 1f, 3f, 0.1f);
            Assert.That(stuck, Is.EqualTo(0f), "moving");
            stuck = 1f;
            TankAIUseCase.TickStuck(ref stuck, ref backup, ref turn, 10f, 0f, 0.3f, 0f, 0.1f);
            Assert.That(stuck, Is.EqualTo(0f), "barely throttling");
            Assert.That(backup, Is.EqualTo(0f));
        }

        [Test]
        public void TickBackup_UsesUpTheTime()
        {
            float backup = 0f;
            Assert.That(TankAIUseCase.TickBackup(ref backup, 0.1f), Is.False);
            backup = 1f;
            Assert.That(TankAIUseCase.TickBackup(ref backup, 0.25f), Is.True);
            Assert.That(backup, Is.EqualTo(0.75f));
        }

        [Test]
        public void IsCranking_ForCrankTimeAfterStart()
        {
            Assert.That(TankAIUseCase.IsCranking(10f + TankAIUseCase.CRANK_TIME - 0.1f, 10f), Is.True);
            Assert.That(TankAIUseCase.IsCranking(10f + TankAIUseCase.CRANK_TIME + 0.1f, 10f), Is.False);
        }

        // ---------- IsOnTarget ----------

        [Test]
        public void IsOnTarget_WithinFireAngle_OnTheGround()
        {
            Vector3 pivot = new(0f, 2f, 0f);
            Assert.That(TankAIUseCase.IsOnTarget(Vector3.forward, pivot, pivot + Dir(3f) * 20f + Vector3.up * 8f), Is.True);
            Assert.That(TankAIUseCase.IsOnTarget(Vector3.forward, pivot, pivot + Dir(6f) * 20f), Is.False);
            Assert.That(TankAIUseCase.IsOnTarget(new Vector3(0f, -0.5f, 1f), pivot, pivot + Vector3.forward * 5f), Is.True,
                "the barrel's pitch is not counted");
        }

        // ---------- Line ----------

        [Test]
        public void Line_NothingInTheWay_IsClear()
        {
            GameObject self = Box(Far + Vector3.left * 100f);
            Physics.SyncTransforms();
            Assert.That(TankAIUseCase.Line(Far, Far + Vector3.forward * 20f, self.transform, null, null, _hits),
                Is.EqualTo(TankAIBrain.LineOfFire.Clear));
        }

        [Test]
        public void Line_ASolidBox_Blocks_TheTargetAndSelf_DoNot()
        {
            GameObject self = Box(Far + Vector3.left * 100f);
            Box(Far + Vector3.forward * 2f, self.transform);                 // its own body in front of its gun
            GameObject target = Box(Far + Vector3.forward * 20f);
            Physics.SyncTransforms();
            Assert.That(TankAIUseCase.Line(Far, target.transform.position, self.transform, target.transform, null, _hits),
                Is.EqualTo(TankAIBrain.LineOfFire.Clear));

            Box(Far + Vector3.forward * 10f);                                 // a wall between
            Physics.SyncTransforms();
            Assert.That(TankAIUseCase.Line(Far, target.transform.position, self.transform, target.transform, null, _hits),
                Is.EqualTo(TankAIBrain.LineOfFire.Blocked));
        }

        [Test]
        public void Line_AFriendInTheWay_Blocks()
        {
            GameObject self = Box(Far + Vector3.left * 100f);
            GameObject friend = Box(Far + Vector3.forward * 10f);
            Physics.SyncTransforms();
            Assert.That(TankAIUseCase.Line(Far, Far + Vector3.forward * 20f, self.transform, null, friend.transform, _hits),
                Is.EqualTo(TankAIBrain.LineOfFire.Blocked));
        }

        [Test]
        public void Line_LooseDebris_IsNoCover_AnotherTank_Is()
        {
            GameObject self = Box(Far + Vector3.left * 100f);
            GameObject debris = Box(Far + Vector3.forward * 10f);
            debris.AddComponent<Rigidbody>();
            Physics.SyncTransforms();
            Assert.That(TankAIUseCase.Line(Far, Far + Vector3.forward * 20f, self.transform, null, null, _hits),
                Is.EqualTo(TankAIBrain.LineOfFire.Clear));

            debris.AddComponent<EnemyTankBrain>();
            Assert.That(TankAIUseCase.Line(Far, Far + Vector3.forward * 20f, self.transform, null, null, _hits),
                Is.EqualTo(TankAIBrain.LineOfFire.Blocked));
        }
    }
}
