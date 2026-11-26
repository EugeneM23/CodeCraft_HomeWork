using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The armour stand's rules, without a voxel tank: what can be checked on plain numbers and an empty TankArmour.</summary>
    public sealed class ArmourLabUseCaseTests
    {
        private const float EPSILON = 1e-4f;

        private GameObject _tank;

        [TearDown]
        public void TearDown()
        {
            if (_tank != null)
                Object.DestroyImmediate(_tank);
        }

        private static void AssertVector(Vector3 actual, Vector3 expected) =>
            Assert.That((actual - expected).sqrMagnitude, Is.LessThan(EPSILON * EPSILON), $"{actual} vs {expected}");

        private static readonly List<Vector3> Path = new() { Vector3.zero, new Vector3(3f, 4f, 0f), new Vector3(3f, 4f, 2f) };

        [Test]
        public void ShellOf_TakesTheConfigsNumbers()
        {
            ShellAmmo ammo = TankAmmoConfig.Load().Get(ShellKind.ArmourPiercing);

            ArmourShell shell = ArmourLabUseCase.ShellOf(ShellKind.ArmourPiercing);

            Assert.That(shell.penetration, Is.EqualTo(ammo.penetration));
            Assert.That(shell.calibre, Is.EqualTo(ammo.calibre));
            Assert.That(shell.speed, Is.EqualTo(ammo.speed));
            Assert.That(shell.spread, Is.EqualTo(0.08f));
        }

        [Test]
        public void IsHitDue_OnceTheTracerHasReachedIt()
        {
            var hits = new List<ArmourHit> { new() { Distance = 2f }, new() { Distance = 5f } };

            Assert.That(ArmourLabUseCase.IsHitDue(hits, 0, 1.9f), Is.False);
            Assert.That(ArmourLabUseCase.IsHitDue(hits, 0, 2f), Is.True);
            Assert.That(ArmourLabUseCase.IsHitDue(hits, 1, 4f), Is.False);
            Assert.That(ArmourLabUseCase.IsHitDue(hits, 2, 100f), Is.False, "no hits left");
        }

        [Test]
        public void ApplyHit_OnAModuleOfAnEmptyTank_GoesOnWithNoMark()
        {
            _tank = new GameObject("Tank");
            var hit = new ArmourHit
            {
                Point = new Vector3(9000f, 9000f, 9000f), Normal = Vector3.up, Direction = Vector3.down,
                Armour = _tank.AddComponent<TankArmour>(), Result = new ArmourResult { Outcome = ArmourOutcome.ModuleHit }
            };

            Assert.That(ArmourLabUseCase.ApplyHit(ShellKind.ArmourPiercing, hit, 0.26f, out ArmourMarkSpec mark), Is.True);
            Assert.That(mark.Width, Is.EqualTo(0f));
            // A high-explosive shell bursts there too (no voxels about to carve).
            Assert.That(ArmourLabUseCase.ApplyHit(ShellKind.HighExplosive, hit, 0.26f, out mark), Is.True);
        }

        [Test]
        public void Burst_WithNoVoxelsAbout_DoesNothing()
        {
            var hit = new ArmourHit { Point = new Vector3(9000f, 9000f, 9000f) };

            Assert.DoesNotThrow(() => ArmourLabUseCase.Burst(hit));
        }

        [Test]
        public void ComputeMarkPose_LiesJustOverThePlateAlongTheGivenWay()
        {
            var hit = new ArmourHit { Point = new Vector3(1f, 2f, 3f), Normal = Vector3.up };

            ArmourLabUseCase.ComputeMarkPose(hit, Vector3.right, out Vector3 position, out Quaternion rotation);
            AssertVector(position, new Vector3(1f, 2.02f, 3f));
            AssertVector(rotation * Vector3.forward, Vector3.up);
            AssertVector(rotation * Vector3.up, Vector3.right);

            // No way along the plate given: the plate's own forward.
            ArmourLabUseCase.ComputeMarkPose(hit, Vector3.zero, out _, out rotation);
            AssertVector(rotation * Vector3.up, Vector3.forward);
        }

        [Test]
        public void FormatLine_GivesTheZoneTheNumbersAndTheOutcome()
        {
            var hit = new ArmourHit
            {
                Zone = "ВЛД",
                Result = new ArmourResult
                {
                    Outcome = ArmourOutcome.Penetration, Nominal = 80f, Effective = 113.4f, Angle = 45.2f, Penetration = 125f
                }
            };

            Assert.That(ArmourLabUseCase.FormatLine(hit),
                Is.EqualTo("ВЛД: 80 мм → 113 мм, угол 45°, пробитие 125 мм — Пробитие"));

            hit.Result.Overmatched = true;
            Assert.That(ArmourLabUseCase.FormatLine(hit), Does.Contain("125 мм, перекрытие калибром — "));

            hit.Zone = "Мотор";
            hit.Result.Outcome = ArmourOutcome.ModuleHit;
            Assert.That(ArmourLabUseCase.FormatLine(hit), Is.EqualTo("Мотор: Попадание в модуль"));
        }

        [Test]
        public void FormatLine_WithTheShell_PutsItsShortNameFirst()
        {
            var hit = new ArmourHit { Zone = "Мотор", Result = new ArmourResult { Outcome = ArmourOutcome.ModuleHit } };
            string shortName = TankAmmoConfig.Load().Get(ShellKind.ArmourPiercing).shortName;

            Assert.That(ArmourLabUseCase.FormatLine(ShellKind.ArmourPiercing, hit),
                Is.EqualTo($"[{shortName}] Мотор: Попадание в модуль"));
        }

        [Test]
        public void FormatHint_NamesTheShellAndItsNumbers()
        {
            var ammo = new ShellAmmo { fullName = "Тест", calibre = 88f, penetration = 125f };

            string hint = ArmourLabUseCase.FormatHint(ammo);

            Assert.That(hint, Does.StartWith("ЛКМ — снаряд: <b>Тест</b> (88 мм, пробитие 125 мм ±8%)"));
            Assert.That(hint, Does.EndWith("B — карта брони"));
        }

        [Test]
        public void PickOutcomeColour_ByOutcome()
        {
            Assert.That(ArmourLabUseCase.PickOutcomeColour(ArmourOutcome.Ricochet), Is.EqualTo(new Color(0.45f, 0.8f, 1f)));
            Assert.That(ArmourLabUseCase.PickOutcomeColour(ArmourOutcome.NoPenetration), Is.EqualTo(new Color(1f, 0.55f, 0.2f)));
            Assert.That(ArmourLabUseCase.PickOutcomeColour(ArmourOutcome.ModuleHit), Is.EqualTo(new Color(1f, 0.3f, 0.3f)));
            Assert.That(ArmourLabUseCase.PickOutcomeColour(ArmourOutcome.Penetration), Is.EqualTo(new Color(0.4f, 1f, 0.35f)));
            Assert.That(ArmourLabUseCase.PickOutcomeColour(ArmourOutcome.SpacedPassed), Is.EqualTo(new Color(0.4f, 1f, 0.35f)));
        }

        [Test]
        public void ComputePathLength_AddsItsLegs()
        {
            Assert.That(ArmourLabUseCase.ComputePathLength(Path), Is.EqualTo(7f).Within(EPSILON));
            Assert.That(ArmourLabUseCase.ComputePathLength(new List<Vector3>()), Is.EqualTo(0f));
        }

        [Test]
        public void SampleAlongPath_FindsThePointAndTheWayOn()
        {
            Assert.That(ArmourLabUseCase.SampleAlongPath(Path, 2f, out Vector3 position, out Vector3 direction), Is.True);
            AssertVector(position, new Vector3(1.2f, 1.6f, 0f));
            AssertVector(direction, new Vector3(0.6f, 0.8f, 0f));

            ArmourLabUseCase.SampleAlongPath(Path, 6f, out position, out direction);
            AssertVector(position, new Vector3(3f, 4f, 1f));
            AssertVector(direction, Vector3.forward);

            ArmourLabUseCase.SampleAlongPath(Path, 10f, out position, out _);
            AssertVector(position, new Vector3(3f, 4f, 2f));

            Assert.That(ArmourLabUseCase.SampleAlongPath(new List<Vector3> { Vector3.zero }, 1f, out _, out _), Is.False);
        }

        [Test]
        public void AddCapped_DropsTheOldest()
        {
            var list = new List<string> { "a", "b" };

            ArmourLabUseCase.AddCapped(list, "c", 2);

            Assert.That(list, Is.EqualTo(new[] { "b", "c" }));
        }
    }
}
