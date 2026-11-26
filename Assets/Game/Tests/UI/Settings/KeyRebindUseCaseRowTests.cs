using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Tests
{
    /// <summary>The one-row part of <see cref="KeyRebindUseCase"/> that <see cref="RebindRow"/> uses.</summary>
    public sealed class KeyRebindUseCaseRowTests
    {
        private GameControls _controls;

        [SetUp]
        public void SetUp() => _controls = new GameControls();

        // GameControls.Dispose calls Object.Destroy, which edit mode refuses: destroy its asset directly.
        [TearDown]
        public void TearDown()
        {
            _controls.asset.Disable();
            Object.DestroyImmediate(_controls.asset);
        }

        [Test]
        public void CanEdit_NeedsAnActionAndABinding()
        {
            Assert.IsTrue(KeyRebindUseCase.CanEdit(_controls.Tank.FireMain, 0));
            Assert.IsFalse(KeyRebindUseCase.CanEdit(_controls.Tank.FireMain, -1));
            Assert.IsFalse(KeyRebindUseCase.CanEdit(null, 0));
        }

        [Test]
        public void CreateRebind_MakesAnOperationForTheBinding_NotStarted()
        {
            _controls.asset.Disable();
            var operation = KeyRebindUseCase.CreateRebind(_controls.Tank.FireMain, 0, _ => { }, _ => { });
            try
            {
                Assert.IsNotNull(operation);
                Assert.AreSame(_controls.Tank.FireMain, operation.action);
                Assert.IsFalse(operation.started);
            }
            finally
            {
                operation.Dispose();
            }
        }

        [Test]
        public void DisableMaps_SwitchesAllOff_AndRemembersWhichWereOn()
        {
            _controls.Tank.Enable();
            _controls.UI.Disable();
            InputActionAsset asset = _controls.asset;

            bool[] were = KeyRebindUseCase.DisableMaps(asset, null);

            Assert.AreEqual(asset.actionMaps.Count, were.Length);
            for (int i = 0; i < asset.actionMaps.Count; i++)
                Assert.AreEqual(asset.actionMaps[i] == _controls.Tank.Get(), were[i], asset.actionMaps[i].name);
            foreach (InputActionMap map in asset.actionMaps)
                Assert.IsFalse(map.enabled, map.name);
            Assert.AreSame(were, KeyRebindUseCase.DisableMaps(asset, were), "the array is reused");
        }

        [Test]
        public void RestoreMaps_SwitchesBackOnlyTheMapsThatWereOn()
        {
            _controls.Tank.Enable();
            _controls.UI.Disable();
            bool[] were = KeyRebindUseCase.DisableMaps(_controls.asset, null);

            KeyRebindUseCase.RestoreMaps(_controls.asset, were);

            Assert.IsTrue(_controls.Tank.enabled);
            Assert.IsFalse(_controls.UI.enabled);
            Assert.DoesNotThrow(() => KeyRebindUseCase.RestoreMaps(_controls.asset, null));
        }

        [Test]
        public void FlashColor_FadesFromTheAccentToTheRowsOwn()
        {
            Assert.AreEqual(Color.red, KeyRebindUseCase.FlashColor(Color.white, Color.red, 1f, 1f));
            Assert.AreEqual(Color.white, KeyRebindUseCase.FlashColor(Color.white, Color.red, 0f, 1f));
            Assert.AreEqual(Color.white, KeyRebindUseCase.FlashColor(Color.white, Color.red, 1f, 0f));
        }
    }
}
