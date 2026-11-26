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
        private sealed class FakeInput : IGameInput
        {
            public GameControls Controls { get; } = new();
            public float LookSensitivity { get; set; }
            public void LoadOverrides(string json) { }
            public string SaveOverrides() => string.Empty;

            public void SetGameplayEnabled(bool enabled)
            {
                if (enabled)
                    Controls.Tank.Enable();
                else
                    Controls.Tank.Disable();
            }
        }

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
        public void IsRefreshDue_OnceTheTimeComes()
        {
            Assert.IsTrue(DebugPanelUseCase.IsRefreshDue(1f, 1f));
            Assert.IsFalse(DebugPanelUseCase.IsRefreshDue(0.9f, 1f));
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
        public void ReadToggle_OffWithoutAGetter_OrWhenItThrows()
        {
            Assert.IsTrue(DebugPanelUseCase.ReadToggle(DebugPanelRegistry.AddToggle("T", "on", () => true, _ => { })));
            Assert.IsFalse(DebugPanelUseCase.ReadToggle(DebugPanelRegistry.AddToggle("T", "none", null, _ => { })));
            Assert.IsFalse(DebugPanelUseCase.ReadToggle(
                DebugPanelRegistry.AddToggle("T", "broken", () => throw new InvalidOperationException(), _ => { })));
        }

        [Test]
        public void ReadValue_TheMinimumWithoutAGetter_OrWhenItThrows()
        {
            Assert.AreEqual(0.5f, DebugPanelUseCase.ReadValue(DebugPanelRegistry.AddSlider("S", "s", 0.2f, 1f, () => 0.5f, _ => { })));
            Assert.AreEqual(0.2f, DebugPanelUseCase.ReadValue(DebugPanelRegistry.AddSlider("S", "s", 0.2f, 1f, null, _ => { })));
            Assert.AreEqual(0.2f, DebugPanelUseCase.ReadValue(
                DebugPanelRegistry.AddSlider("S", "s", 0.2f, 1f, () => throw new InvalidOperationException(), _ => { })));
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
        public void Press_PassesTheIndex_AndLogsWhatThrows()
        {
            int pressed = -1;
            DebugPanelUseCase.Press(DebugPanelRegistry.AddButtons("B", null, new[] { "x", "y" }, i => pressed = i), 1);
            Assert.AreEqual(1, pressed);

            LogAssert.Expect(LogType.Exception, new Regex("press boom"));
            DebugPanelUseCase.Press(DebugPanelRegistry.AddButtons("B", null, new[] { "x" },
                _ => throw new InvalidOperationException("press boom")), 0);
        }

        [Test]
        public void SetToggle_PassesTheValue_AndLogsWhatThrows()
        {
            bool value = false;
            DebugPanelUseCase.SetToggle(DebugPanelRegistry.AddToggle("T", "t", () => value, v => value = v), true);
            Assert.IsTrue(value);

            LogAssert.Expect(LogType.Exception, new Regex("toggle boom"));
            DebugPanelUseCase.SetToggle(DebugPanelRegistry.AddToggle("T", "t", () => false,
                _ => throw new InvalidOperationException("toggle boom")), true);
        }

        [Test]
        public void SetValue_PassesTheValue_AndLogsWhatThrows()
        {
            float value = 0f;
            DebugPanelUseCase.SetValue(DebugPanelRegistry.AddSlider("S", "s", 0f, 1f, () => value, v => value = v), 0.7f);
            Assert.AreEqual(0.7f, value);

            LogAssert.Expect(LogType.Exception, new Regex("slider boom"));
            DebugPanelUseCase.SetValue(DebugPanelRegistry.AddSlider("S", "s", 0f, 1f, () => 0f,
                _ => throw new InvalidOperationException("slider boom")), 0.7f);
        }

        [Test]
        public void TakeInput_TurnsGameplayOff_FreesTheCursor_AndSaysWhetherItWasOn()
        {
            var input = new FakeInput();
            try
            {
                input.Controls.Tank.Enable();
                Assert.IsTrue(DebugPanelUseCase.TakeInput(input));
                Assert.IsFalse(input.Controls.Tank.enabled);
                Assert.AreEqual(CursorLockMode.None, Cursor.lockState);
                Assert.IsFalse(DebugPanelUseCase.TakeInput(input));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(input.Controls.asset);
            }
        }

        [Test]
        public void GiveBackInput_TurnsGameplayOnOnlyWhenItWasTaken_AndRestoresTheCursor()
        {
            var input = new FakeInput();
            try
            {
                DebugPanelUseCase.GiveBackInput(input, false, CursorLockMode.Confined, true);
                Assert.IsFalse(input.Controls.Tank.enabled);
                DebugPanelUseCase.GiveBackInput(input, true, CursorLockMode.None, true);
                Assert.IsTrue(input.Controls.Tank.enabled);
            }
            finally
            {
                input.Controls.Tank.Disable();
                UnityEngine.Object.DestroyImmediate(input.Controls.asset);
            }
        }
    }
}
