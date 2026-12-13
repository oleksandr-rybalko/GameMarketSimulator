using GameMarketSim.Core;
using GameMarketSim.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace GameMarketSim.UI
{
    /// <summary>
    /// Hybrid C Main Menu (<c>Menu powłoki</c>), Credits view (<c>Twórcy gry</c>),
    /// and in-game Pause overlay (<c>Esc</c> / top-left <c>Menu</c> button).
    /// </summary>
    public sealed class ShellMenuPresenter : MonoBehaviour
    {
        private const string HiddenClassName = "hidden";

        [SerializeField] private UIDocument uiDocument;

        private EventBus _eventBus;
        private GameStateMachine _stateMachine;
        private ChapterEvaluationService _chapterEvaluationService;
        private AudioManager _audioManager;
        private ConfirmModalPresenter _confirmModal;

        private VisualElement _documentRoot;
        private VisualElement _shellRoot;
        private Button _hudMenuButton;

        private VisualElement _mainMenuBackdrop;
        private VisualElement _mainMenuButtonsView;
        private VisualElement _mainMenuCreditsView;
        private Button _newGameButton;
        private Button _creditsButton;
        private Button _menuSoundButton;
        private Button _quitButton;
        private Button _creditsBackButton;

        private VisualElement _pauseBackdrop;
        private Button _pauseResumeButton;
        private Button _pauseSoundButton;
        private Button _pauseMainMenuButton;

        private bool _isCreditsOpen;
        private bool _isPauseOpen;
        private bool _isBound;
        private bool _pendingBind;

        public bool IsPauseOpen => _isPauseOpen;

        public void Initialize(
            EventBus eventBus,
            GameStateMachine stateMachine,
            ChapterEvaluationService chapterEvaluationService,
            AudioManager audioManager = null,
            ConfirmModalPresenter confirmModal = null)
        {
            Unbind();

            _eventBus = eventBus;
            _stateMachine = stateMachine;
            _chapterEvaluationService = chapterEvaluationService;
            _audioManager = audioManager;
            _confirmModal = confirmModal;

            if (_audioManager == null)
            {
                ServiceLocator.TryGet(out _audioManager);
            }

            if (_confirmModal == null)
            {
                ServiceLocator.TryGet(out _confirmModal);
            }

            _pendingBind = true;
            Bind();
        }

        private void OnEnable()
        {
            if (_eventBus != null)
            {
                _pendingBind = true;
                Bind();
            }
        }

        private void Update()
        {
            if (_pendingBind && !_isBound)
            {
                Bind();
            }

            if (!_isBound || _stateMachine == null)
            {
                return;
            }

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                HandleEscapePressed();
            }
        }

        private void OnDisable()
        {
            Unbind();
        }

        private void Bind()
        {
            if (_isBound ||
                !isActiveAndEnabled ||
                uiDocument == null ||
                _eventBus == null ||
                _stateMachine == null)
            {
                return;
            }

            VisualElement root = uiDocument.rootVisualElement;
            if (root == null)
            {
                _pendingBind = true;
                return;
            }

            _pendingBind = false;
            _documentRoot = root;
            _documentRoot.pickingMode = PickingMode.Ignore;
            _documentRoot.style.position = Position.Absolute;
            _documentRoot.style.left = 0f;
            _documentRoot.style.top = 0f;
            _documentRoot.style.right = 0f;
            _documentRoot.style.bottom = 0f;

            _shellRoot = root.Q<VisualElement>("shell-root");
            if (_shellRoot != null)
            {
                _shellRoot.pickingMode = PickingMode.Ignore;
            }

            _hudMenuButton = root.Q<Button>("hud-menu-button");

            _mainMenuBackdrop = root.Q<VisualElement>("main-menu-backdrop");
            _mainMenuButtonsView = root.Q<VisualElement>("main-menu-buttons-view");
            _mainMenuCreditsView = root.Q<VisualElement>("main-menu-credits-view");
            _newGameButton = root.Q<Button>("menu-new-game-button");
            _creditsButton = root.Q<Button>("menu-credits-button");
            _menuSoundButton = root.Q<Button>("menu-sound-button");
            _quitButton = root.Q<Button>("menu-quit-button");
            _creditsBackButton = root.Q<Button>("credits-back-button");

            _pauseBackdrop = root.Q<VisualElement>("pause-backdrop");
            _pauseResumeButton = root.Q<Button>("pause-resume-button");
            _pauseSoundButton = root.Q<Button>("pause-sound-button");
            _pauseMainMenuButton = root.Q<Button>("pause-main-menu-button");

            if (_mainMenuBackdrop == null || _newGameButton == null || _pauseBackdrop == null)
            {
                Debug.LogError("[ShellMenuPresenter] Required UXML elements missing in ShellMenuView.uxml.", this);
                return;
            }

            if (_hudMenuButton != null)
            {
                _hudMenuButton.clicked += HandleHudMenuClicked;
            }

            _newGameButton.clicked += HandleNewGameClicked;
            if (_creditsButton != null) _creditsButton.clicked += HandleOpenCreditsClicked;
            if (_menuSoundButton != null) _menuSoundButton.clicked += HandleSoundToggleClicked;
            if (_quitButton != null) _quitButton.clicked += HandleQuitClicked;
            if (_creditsBackButton != null) _creditsBackButton.clicked += HandleCloseCreditsClicked;

            if (_pauseResumeButton != null) _pauseResumeButton.clicked += HandlePauseResumeClicked;
            if (_pauseSoundButton != null) _pauseSoundButton.clicked += HandleSoundToggleClicked;
            if (_pauseMainMenuButton != null) _pauseMainMenuButton.clicked += HandleReturnToMainMenuClicked;

            _pauseBackdrop.RegisterCallback<PointerDownEvent>(HandlePauseBackdropPointerDown);

            _eventBus.Subscribe<PhaseChangedEvent>(HandlePhaseChanged);
            if (_audioManager != null)
            {
                _audioManager.MuteChanged += HandleMuteChanged;
            }

            _isBound = true;
            _isCreditsOpen = false;
            _isPauseOpen = false;

            RefreshSoundButtonLabels();
            RefreshViewForPhase(_stateMachine.CurrentPhase);
        }

        private void Unbind()
        {
            _pendingBind = false;
            if (!_isBound)
            {
                return;
            }

            if (_hudMenuButton != null) _hudMenuButton.clicked -= HandleHudMenuClicked;
            if (_newGameButton != null) _newGameButton.clicked -= HandleNewGameClicked;
            if (_creditsButton != null) _creditsButton.clicked -= HandleOpenCreditsClicked;
            if (_menuSoundButton != null) _menuSoundButton.clicked -= HandleSoundToggleClicked;
            if (_quitButton != null) _quitButton.clicked -= HandleQuitClicked;
            if (_creditsBackButton != null) _creditsBackButton.clicked -= HandleCloseCreditsClicked;

            if (_pauseResumeButton != null) _pauseResumeButton.clicked -= HandlePauseResumeClicked;
            if (_pauseSoundButton != null) _pauseSoundButton.clicked -= HandleSoundToggleClicked;
            if (_pauseMainMenuButton != null) _pauseMainMenuButton.clicked -= HandleReturnToMainMenuClicked;

            if (_pauseBackdrop != null)
            {
                _pauseBackdrop.UnregisterCallback<PointerDownEvent>(HandlePauseBackdropPointerDown);
            }

            if (_eventBus != null)
            {
                _eventBus.Unsubscribe<PhaseChangedEvent>(HandlePhaseChanged);
            }

            if (_audioManager != null)
            {
                _audioManager.MuteChanged -= HandleMuteChanged;
            }

            _isPauseOpen = false;
            _isCreditsOpen = false;
            _documentRoot = null;
            _isBound = false;
        }

        private void HandleEscapePressed()
        {
            GamePhase phase = _stateMachine.CurrentPhase;
            if (phase == GamePhase.MainMenu)
            {
                if (_isCreditsOpen)
                {
                    _isCreditsOpen = false;
                    RefreshCreditsSubView();
                }

                return;
            }

            if (!IsPausableGameplayPhase(phase))
            {
                return;
            }

            if (_confirmModal == null)
            {
                ServiceLocator.TryGet(out _confirmModal);
            }

            if (_confirmModal != null &&
                (_confirmModal.IsOpen || _confirmModal.LastClosedOnEscapeFrame == Time.frameCount))
            {
                return;
            }

            SetPauseOpen(!_isPauseOpen);
        }

        private void HandleHudMenuClicked()
        {
            if (IsPausableGameplayPhase(_stateMachine.CurrentPhase))
            {
                SetPauseOpen(!_isPauseOpen);
            }
        }

        private void HandleNewGameClicked()
        {
            _isCreditsOpen = false;
            _isPauseOpen = false;

            if (_chapterEvaluationService != null)
            {
                _chapterEvaluationService.RestartChapter();
            }
            else
            {
                _stateMachine.TransitionTo(GamePhase.Office);
            }
        }

        private void HandleOpenCreditsClicked()
        {
            _isCreditsOpen = true;
            RefreshCreditsSubView();
        }

        private void HandleCloseCreditsClicked()
        {
            _isCreditsOpen = false;
            RefreshCreditsSubView();
        }

        private void HandleSoundToggleClicked()
        {
            if (_audioManager == null)
            {
                ServiceLocator.TryGet(out _audioManager);
            }

            if (_audioManager != null)
            {
                _audioManager.ToggleMute();
            }

            RefreshSoundButtonLabels();
        }

        private void HandleQuitClicked()
        {
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        private void HandlePauseResumeClicked()
        {
            SetPauseOpen(false);
        }

        private void HandleReturnToMainMenuClicked()
        {
            SetPauseOpen(false);
            _isCreditsOpen = false;
            _audioManager?.StopJessicaVoiceMessage();
            _confirmModal?.Hide();
            _stateMachine.TransitionTo(GamePhase.MainMenu);
        }

        private void HandlePauseBackdropPointerDown(PointerDownEvent evt)
        {
            if (_isPauseOpen && evt.button == 0 && evt.target == _pauseBackdrop)
            {
                SetPauseOpen(false);
                evt.StopPropagation();
            }
        }

        private void HandlePhaseChanged(PhaseChangedEvent evt)
        {
            if (!IsPausableGameplayPhase(evt.Current))
            {
                _isPauseOpen = false;
            }

            if (evt.Current == GamePhase.MainMenu)
            {
                _isCreditsOpen = false;
            }

            RefreshViewForPhase(evt.Current);
        }

        private void HandleMuteChanged(bool isMuted)
        {
            RefreshSoundButtonLabels();
        }

        private void SetPauseOpen(bool open)
        {
            _isPauseOpen = open && IsPausableGameplayPhase(_stateMachine.CurrentPhase);
            RefreshViewForPhase(_stateMachine.CurrentPhase);
        }

        private void RefreshViewForPhase(GamePhase phase)
        {
            bool showMainMenu = phase == GamePhase.MainMenu;
            bool showHudButton = IsPausableGameplayPhase(phase) && !_isPauseOpen;
            bool showPause = _isPauseOpen && IsPausableGameplayPhase(phase);

            SetElementVisible(_mainMenuBackdrop, showMainMenu);
            if (_mainMenuBackdrop != null)
            {
                _mainMenuBackdrop.pickingMode = showMainMenu ? PickingMode.Position : PickingMode.Ignore;
            }

            RefreshCreditsSubView();

            SetElementVisible(_hudMenuButton, showHudButton);

            SetElementVisible(_pauseBackdrop, showPause);
            if (_pauseBackdrop != null)
            {
                _pauseBackdrop.pickingMode = showPause ? PickingMode.Position : PickingMode.Ignore;
            }

            RefreshSoundButtonLabels();
        }

        private void RefreshCreditsSubView()
        {
            SetElementVisible(_mainMenuButtonsView, !_isCreditsOpen);
            SetElementVisible(_mainMenuCreditsView, _isCreditsOpen);
        }

        private void RefreshSoundButtonLabels()
        {
            if (_audioManager == null)
            {
                ServiceLocator.TryGet(out _audioManager);
            }

            bool muted = _audioManager != null && _audioManager.IsMuted;
            string text = muted ? "Dźwięk: WYŁ" : "Dźwięk: WŁ";

            if (_menuSoundButton != null)
            {
                _menuSoundButton.text = text;
            }

            if (_pauseSoundButton != null)
            {
                _pauseSoundButton.text = text;
            }
        }

        private static bool IsPausableGameplayPhase(GamePhase phase)
        {
            return phase == GamePhase.Office ||
                   phase == GamePhase.DayReport ||
                   phase == GamePhase.Evening;
        }

        private static void SetElementVisible(VisualElement element, bool visible)
        {
            if (element == null)
            {
                return;
            }

            element.EnableInClassList(HiddenClassName, !visible);
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
