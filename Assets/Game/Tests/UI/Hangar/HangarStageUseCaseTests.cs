using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public sealed class HangarStageUseCaseTests
    {
        private const float EPSILON = 1e-5f;

        [Test]
        public void StartPose_TheRequestedOne_ElseTheScreensFraming()
        {
            var requested = new GameObject("Requested");
            var hangar = new GameObject("Hangar");
            var menu = new GameObject("Menu");
            try
            {
                Assert.AreSame(requested.transform,
                    HangarStageUseCase.StartPose(requested.transform, false, hangar.transform, menu.transform));
                Assert.AreSame(hangar.transform, HangarStageUseCase.StartPose(null, true, hangar.transform, menu.transform));
                Assert.AreSame(menu.transform, HangarStageUseCase.StartPose(null, false, hangar.transform, menu.transform));
            }
            finally
            {
                Object.DestroyImmediate(requested);
                Object.DestroyImmediate(hangar);
                Object.DestroyImmediate(menu);
            }
        }

        [Test]
        public void MoveProgress_ClampsToOne_AndZeroTimeArrivesAtOnce()
        {
            Assert.AreEqual(0.5f, HangarStageUseCase.MoveProgress(0.45f, 0.9f), EPSILON);
            Assert.AreEqual(1f, HangarStageUseCase.MoveProgress(2f, 0.9f));
            Assert.AreEqual(1f, HangarStageUseCase.MoveProgress(0f, 0f));
        }

        [Test]
        public void Ease_IsASmoothstep()
        {
            Assert.AreEqual(0f, HangarStageUseCase.Ease(0f));
            Assert.AreEqual(0.5f, HangarStageUseCase.Ease(0.5f), EPSILON);
            Assert.AreEqual(1f, HangarStageUseCase.Ease(1f));
            Assert.Less(HangarStageUseCase.Ease(0.1f), 0.1f);
        }

        [Test]
        public void IsDragging_StartsOnAPressOffTheUi_LastsWhileHeld_OnlyInTheHangar()
        {
            Assert.IsTrue(HangarStageUseCase.IsDragging(false, true, true, true, true));
            Assert.IsTrue(HangarStageUseCase.IsDragging(true, true, true, false, true));
            Assert.IsFalse(HangarStageUseCase.IsDragging(true, true, true, false, false), "let go");
            Assert.IsFalse(HangarStageUseCase.IsDragging(false, true, true, false, true), "pressed on the UI");
            Assert.IsFalse(HangarStageUseCase.IsDragging(true, false, true, true, true), "the menu");
            Assert.IsFalse(HangarStageUseCase.IsDragging(true, true, false, true, true), "no mouse");
        }

        [Test]
        public void DragDegrees_TurnAgainstTheMouse() =>
            Assert.AreEqual(-3f, HangarStageUseCase.DragDegrees(10f, 0.3f), EPSILON);

        [Test]
        public void SpinDegrees_NoneDuringTheDelay_FullASecondAfter()
        {
            Assert.AreEqual(0f, HangarStageUseCase.SpinDegrees(1f, 2f, 7f, 0.1f));
            Assert.AreEqual(0.35f, HangarStageUseCase.SpinDegrees(2.5f, 2f, 7f, 0.1f), EPSILON);
            Assert.AreEqual(0.7f, HangarStageUseCase.SpinDegrees(10f, 2f, 7f, 0.1f), EPSILON);
        }

        [Test]
        public void SeatOffset_CentresTheBoundsAndPutsTheirBottomOnTheOrigin()
        {
            var bounds = new Bounds(new Vector3(1f, 2f, 3f), new Vector3(2f, 2f, 2f));
            Assert.AreEqual(new Vector3(-1f, -1f, -3f), HangarStageUseCase.SeatOffset(bounds, true));
            Assert.AreEqual(Vector3.zero, HangarStageUseCase.SeatOffset(bounds, false));
        }

        [Test]
        public void Seat_ParentsTheVisualToTheMount_StandingOnIt()
        {
            var mount = new GameObject("Mount");
            mount.transform.position = new Vector3(5f, 0f, 0f);
            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                visual.transform.position = new Vector3(10f, 10f, 10f);
                HangarStageUseCase.Seat(visual.transform, mount.transform);
                Assert.AreSame(mount.transform, visual.transform.parent);
                Assert.AreEqual(new Vector3(0f, 0.5f, 0f), visual.transform.localPosition);
            }
            finally
            {
                Object.DestroyImmediate(visual);
                Object.DestroyImmediate(mount);
            }
        }
    }
}
