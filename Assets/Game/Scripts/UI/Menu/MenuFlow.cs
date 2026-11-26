using System;
using ScreenNavigation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game
{
    /// <summary>
    /// Owner of the main menu's screen stack (on the MenuUi root): opens the screens on their buttons, answers
    /// Esc with Back, asks Yes/No before a new game, a purchase and quitting, hands chapter starts to IHangarSource
    /// and quitting to IGameFlow, and moves the 3D hangar's camera: the hangar framing while the hangar, the slot
    /// assembly or the upgrade is on top, the menu framing otherwise. Screens only raise events; every move between
    /// them is decided by <see cref="ScreenNavigationUseCase"/> and <see cref="MenuUseCase"/>.
    /// </summary>
    public sealed class MenuFlow : MonoBehaviour
    {
        [Header("Screens")]
        [SerializeField] private MainMenuScreen _mainMenu;
        [SerializeField] private HangarScreen _hangar;
        [SerializeField] private SlotAssemblyScreen _slotAssembly;
        [SerializeField] private UpgradeScreen _upgrade;
        [SerializeField] private ShopScreen _shop;
        [SerializeField] private ChapterSelectScreen _chapterSelect;
        [SerializeField] private SettingsScreen _settings;
        [SerializeField] private ConfirmDialog _dialog;

        [Header("Scene")]
        [Tooltip("The 3D hangar behind the menu (scene object, set by MenuUiBuilder.BuildScene); may be empty")]
        [SerializeField] private HangarStage _stage;
        [Tooltip("The core's level catalog: the stub game flow maps level ids to scenes with it")]
        [SerializeField] private LevelCatalog _levelCatalog;

        private const string SANDBOX_LEVEL = "voxel_sandbox";

        private ScreenFlow _flow;
        private IGameFlow _gameFlow;
        private IHangarSource _source;
        private InputAction _cancel;
        private Action<bool> _quitAnswer;
        private Action<bool> _newGameAnswer;
        private Action<bool> _buyAnswer;
        private string _pendingBuy;
        private MenuStageView _stageView = MenuStageView.Keep;

        private void Awake()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            _gameFlow = AppServices.GameFlow;
            _source = AppServices.Hangar;
            AppServices.RegisterLevels(_levelCatalog);

            _flow = new ScreenFlow(_dialog);
            _settings.Bind(_flow);
            _quitAnswer = HandleQuitAnswer;
            _newGameAnswer = HandleNewGameAnswer;
            _buyAnswer = HandleBuyAnswer;

            _mainMenu.ContinueClicked += HandleContinue;
            _mainMenu.NewGameClicked += HandleNewGame;
            _mainMenu.SandboxClicked += HandleSandbox;
            _mainMenu.SettingsClicked += HandleSettings;
            _mainMenu.QuitClicked += HandleQuit;
            _hangar.SlotClicked += HandleSlot;
            _hangar.ShopClicked += HandleShop;
            _hangar.UpgradeClicked += HandleUpgrade;
            _hangar.BattleClicked += HandleBattle;
            _hangar.BackClicked += HandleBack;
            _slotAssembly.CloseClicked += HandleClose;
            _upgrade.CloseClicked += HandleClose;
            _shop.BuyClicked += HandleBuy;
            _shop.BackClicked += HandleBack;
            _chapterSelect.StartClicked += HandleStart;
            _chapterSelect.BackClicked += HandleBack;
            _flow.Stack.Changed += UpdateStage;

            _cancel = AppServices.Input.Controls.UI.Cancel;
            _cancel.performed += HandleCancel;

            _mainMenu.ShowContinue(_source.HasSave);
            _flow.Push(_mainMenu);
            IScreen requested = MenuUseCase.RequestedScreen(_gameFlow.RequestedMenuScreen, _hangar, _chapterSelect);
            if (requested != null)
                _flow.Push(requested);
            UpdateStage();
        }

        private void OnDestroy()
        {
            if (_flow == null)
                return;

            _mainMenu.ContinueClicked -= HandleContinue;
            _mainMenu.NewGameClicked -= HandleNewGame;
            _mainMenu.SandboxClicked -= HandleSandbox;
            _mainMenu.SettingsClicked -= HandleSettings;
            _mainMenu.QuitClicked -= HandleQuit;
            _hangar.SlotClicked -= HandleSlot;
            _hangar.ShopClicked -= HandleShop;
            _hangar.UpgradeClicked -= HandleUpgrade;
            _hangar.BattleClicked -= HandleBattle;
            _hangar.BackClicked -= HandleBack;
            _slotAssembly.CloseClicked -= HandleClose;
            _upgrade.CloseClicked -= HandleClose;
            _shop.BuyClicked -= HandleBuy;
            _shop.BackClicked -= HandleBack;
            _chapterSelect.StartClicked -= HandleStart;
            _chapterSelect.BackClicked -= HandleBack;
            _flow.Stack.Changed -= UpdateStage;
            _cancel.performed -= HandleCancel;
            _flow.Dispose();
        }

        private bool Busy => _gameFlow.IsBusy;

        // The hangar framing for the hangar and its overlays (a dialog over them keeps it), the menu framing otherwise
        private void UpdateStage()
        {
            if (_stage == null || _flow == null)
                return;

            MenuStageView view = MenuUseCase.StageView(_flow.Stack.Top, _dialog, _hangar, _slotAssembly, _upgrade);
            if (view == MenuStageView.Keep || view == _stageView)
                return;

            _stageView = view;
            if (view == MenuStageView.Hangar)
                _stage.ShowHangar();
            else
                _stage.ShowMenu();
        }

        private void HandleCancel(InputAction.CallbackContext context) => ScreenNavigationUseCase.Back(_flow, Busy);

        private void HandleBack() => ScreenNavigationUseCase.Back(_flow, Busy);

        // An overlay's own close button: plays Close (the Esc path plays ScreenFlow's Back)
        private void HandleClose() => ScreenNavigationUseCase.Close(_flow, Busy);

        // ---------- Main menu ----------

        private void HandleContinue()
        {
            if (_source.HasSave)
                ScreenNavigationUseCase.Open(_flow, Busy, _hangar);
        }

        private void HandleNewGame()
        {
            if (Busy)
                return;

            if (_source.HasSave)
                ScreenNavigationUseCase.Ask(_flow, "hangar.new_game_title", "hangar.new_game_text", "hangar.new_game_yes",
                    _newGameAnswer);
            else
                StartNewGame();
        }

        private void HandleNewGameAnswer(bool yes)
        {
            if (yes)
                StartNewGame();
            else
                AppServices.UiSounds.Play(UiSound.Close);
        }

        private void StartNewGame()
        {
            _source.NewGame();
            _mainMenu.ShowContinue(_source.HasSave);
            ScreenNavigationUseCase.Open(_flow, Busy, _hangar);
        }

        // The voxel sandbox: its own level (the level catalog's voxel_sandbox), straight from the main menu.
        private void HandleSandbox()
        {
            if (!Busy)
                _gameFlow.StartLevel(SANDBOX_LEVEL);
        }

        private void HandleSettings() => ScreenNavigationUseCase.Open(_flow, Busy, _settings);

        private void HandleQuit()
        {
            if (!Busy)
                ScreenNavigationUseCase.Ask(_flow, "main.quit_title", "main.quit_text", "main.quit_yes", _quitAnswer);
        }

        private void HandleQuitAnswer(bool yes)
        {
            if (yes)
                _gameFlow.Quit();
            else
                AppServices.UiSounds.Play(UiSound.Close);
        }

        // ---------- Hangar ----------

        private void HandleSlot(string slotId)
        {
            _slotAssembly.ShowSlot(slotId);
            ScreenNavigationUseCase.Open(_flow, Busy, _slotAssembly);
        }

        private void HandleShop() => ScreenNavigationUseCase.Open(_flow, Busy, _shop);
        private void HandleUpgrade() => ScreenNavigationUseCase.Open(_flow, Busy, _upgrade);
        private void HandleBattle() => ScreenNavigationUseCase.Open(_flow, Busy, _chapterSelect);

        private void HandleStart(string chapterId)
        {
            if (!Busy && chapterId != null)
                _source.StartChapter(chapterId);
        }

        // ---------- Shop ----------

        private void HandleBuy(string moduleId)
        {
            if (Busy || moduleId == null)
                return;

            HangarModule module = _source.Module(moduleId);
            if (!module.IsValid)
                return;

            _pendingBuy = moduleId;
            string text = MenuUseCase.BuyQuestion(HangarLook.ModuleName(moduleId), module.PriceMarks, module.PriceSamples,
                _source.Marks, _source.Samples);
            ScreenNavigationUseCase.AskText(_flow, "hangar.buy_title", text, "hangar.shop.buy", _buyAnswer);
        }

        // The one purchase sound: the buy buttons click plainly and only open the question.
        private void HandleBuyAnswer(bool yes)
        {
            string moduleId = _pendingBuy;
            _pendingBuy = null;
            if (!yes || moduleId == null)
            {
                AppServices.UiSounds.Play(UiSound.Close);
                return;
            }

            AppServices.UiSounds.Play(MenuUseCase.PurchaseSound(_source.TryBuy(moduleId)));
        }
    }
}
