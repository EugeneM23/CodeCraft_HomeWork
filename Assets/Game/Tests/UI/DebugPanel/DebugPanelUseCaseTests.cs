using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests
{
    public sealed class DebugPanelUseCaseTests
    {
        private List<DebugEntry> _saved;
        private CursorLockMode _lock;
        private bool _visible;

        [SetUp]
        public void SetUp()
        {
            _saved = new List<DebugEntry>(DebugPanelRegistry.Entries);
            DebugPanelRegistry.Clear();
            _lock = Cursor.lockState;
            _visible = Cursor.visible;
        }

        [TearDown]
        public void TearDown()
        {
            DebugPanelRegistry.Clear();
            foreach (DebugEntry entry in _saved)
                DebugPanelRegistry.Add(entry);
            Cursor.lockState = _lock;
            Cursor.visible = _visible;
        }

        [Test]
        public void IsSandboxScene_OnlyTheSandboxes()
        {
            Assert.IsTrue(DebugPanelUseCase.IsSandboxScene("VoxelSandbox"));
            Assert.IsTrue(DebugPanelUseCase.IsSandboxScene("TestTown"));
            Assert.IsFalse(DebugPanelUseCase.IsSandboxScene("MainMenu"));
            Assert.IsFalse(DebugPanelUseCase.IsSandboxScene(null));
        }

        [Test]
        public void IsAllowed_AlwaysInADebugBuild() => Assert.IsTrue(DebugPanelUseCase.IsAllowed(true));

        [Test]
        public void SmoothFrame_MovesAShareTowardsTheNewFrame() =>
            Assert.AreEqual(16f + (36f - 16f) * DebugPanelUseCase.FRAME_SMOOTHING, DebugPanelUseCase.SmoothFrame(16f, 36f), 1e-4f);

        [Test]
        public void Fps_OfAFrameTime_NeverDividesByZero()
        {
            Assert.AreEqual(50f, DebugPanelUseCase.Fps(20f), 1e-3f);
            Assert.AreEqual(10000f, DebugPanelUseCase.Fps(0f), 1e-3f);
        }

        [Test]
        public void PickCategory_KeepsTheCurrentTab_ElseTheFirst_ElseNone()
        {
            var categories = new[] { "A", "B" };
            Assert.AreEqual("B", DebugPanelUseCase.PickCategory("B", categories));
            Assert.AreEqual("A", DebugPanelUseCase.PickCategory("Gone", categories));
            Assert.AreEqual("A", DebugPanelUseCase.PickCategory(null, categories));
            Assert.IsNull(DebugPanelUseCase.PickCategory("A", new string[0]));
        }

        [Test]
        public void Read_TheGettersValue_OrTheFallbackWithoutOne_OrWhenItThrows()
        {
            Assert.IsTrue(DebugPanelUseCase.Read(() => true, false));
            Assert.AreEqual(0.5f, DebugPanelUseCase.Read(() => 0.5f, 0.2f));
            Assert.AreEqual(0.2f, DebugPanelUseCase.Read<float>(null, 0.2f));
            Assert.IsFalse(DebugPanelUseCase.Read<bool>(() => throw new InvalidOperationException(), false));
        }

        [Test]
        public void RowLabel_ASliderShowsItsValue()
        {
            Assert.AreEqual($"speed: {0.5f:0.##}", DebugPanelUseCase.RowLabel(DebugPanelRegistry.AddSlider("S", "speed", 0f, 1f, () => 0.5f, _ => { })));
            Assert.AreEqual("flag", DebugPanelUseCase.RowLabel(DebugPanelRegistry.AddToggle("T", "flag", () => true, _ => { })));
        }

        [Test]
        public void IsButtonShown_OnlyWithText()
        {
            Assert.IsTrue(DebugPanelUseCase.IsButtonShown("Go"));
            Assert.IsFalse(DebugPanelUseCase.IsButtonShown(""));
            Assert.IsFalse(DebugPanelUseCase.IsButtonShown(null));
        }

        [Test]
        public void Invoke_PassesTheValue_AndLogsWhatThrows()
        {
            int pressed = -1;
            DebugPanelUseCase.Invoke<int>(i => pressed = i, 1);
            Assert.AreEqual(1, pressed);
            Assert.DoesNotThrow(() => DebugPanelUseCase.Invoke<bool>(null, true));

            LogAssert.Expect(LogType.Exception, new Regex("invoke boom"));
            DebugPanelUseCase.Invoke<float>(_ => throw new InvalidOperationException("invoke boom"), 0.7f);
        }
    }
}
