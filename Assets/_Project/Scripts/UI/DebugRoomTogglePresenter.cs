using System;
using GameMarketSim.Core;
using GameMarketSim.Data;
using GameMarketSim.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace GameMarketSim.UI
{
    /// <summary>
    /// Collapsible non-intrusive debug overlay presenter in the bottom-left corner.
    /// Starts collapsed as a compact <c>DEBUG [F1]</c> pill for clean presentation and toggles via <c>F1</c> or click.
    /// </summary>
    public sealed class DebugRoomTogglePresenter : MonoBehaviour
    {
        private const string HiddenClassName = "hidden";
        private const string DebugRootName = "debug-root";
        private const string DebugPanelName = "debug-panel";
        private const string OpenButtonName = "debug-open-button";
        private const string CollapseButtonName = "debug-collapse-button";
        private const string ToggleButtonName = "debug-toggle-room-button";
        private const string NextDayButtonName = "debug-next-day-button";
        private const string PhaseLabelName = "debug-phase-label";
        private const string AddCashButtonName = "debug-add-cash-button";
        private const string SubCashButtonName = "debug-sub-cash-button";
        private const string JumpDay5ButtonName = "debug-jump-day5-button";
        private const string RestartButtonName = "debug-restart-button";

        private const int DebugCompanyBonusAmount = 15000;
        private const int DebugCompanyExpenseAmount = -5000;

        [SerializeField] private UIDocument uiDocument;
        [SerializeField] private bool startExpanded;

        private EventBus _eventBus;
        private GameStateMachine _stateMachine;
        private GameSessionState _sessionState;
        private GameDatabaseSO _database;
        private MarketSimulator _marketSimulator;
        private EveningService _eveningService;
        private ChapterEvaluationService _chapterEvaluationService;

        private VisualElement _debugPanel;
        private Button _openButton;
        private Button _collapseButton;
        private Button _toggleButton;
        private Button _nextDayButton;
        private Button _addCashButton;
        private Button _subCashButton;
        private Button _jumpDay5Button;
        private Button _restartButton;
        private Label _phaseLabel;
        private VisualElement _testingGroup;

        private GamePhase _currentPhase = GamePhase.Office;
        private bool _isExpanded;
        private bool _isBound;
        private bool _pendingBind;
        private int _lastToggleFrame = -1;

        public void Initialize(
            EventBus eventBus,
            GameStateMachine stateMachine = null,
            GameSessionState sessionState = null,
            GameDatabaseSO database = null,
            MarketSimulator marketSimulator = null,
            EveningService eveningService = null,
            ChapterEvaluationService chapterEvaluationService = null)
        {
            Unbind();
            _eventBus = eventBus;
            _stateMachine = stateMachine;
            _sessionState = sessionState;
            _database = database;
            _marketSimulator = marketSimulator;
            _eveningService = eveningService;
            _chapterEvaluationService = chapterEvaluationService;
            _isExpanded = startExpanded;

            if (_stateMachine != null)
            {
                _currentPhase = _stateMachine.CurrentPhase;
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

            if (_isBound && Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame)
            {
                ToggleExpanded();
            }
        }

        private void OnDisable()
        {
            Unbind();
        }

        public void ToggleExpanded()
        {
            if (_lastToggleFrame == Time.frameCount)
            {
                return;
            }

            _lastToggleFrame = Time.frameCount;
            SetExpanded(!_isExpanded);
        }

        public void SetExpanded(bool expanded)
        {
            _isExpanded = expanded;
            ApplyExpandedState();
        }

        private void Bind()
        {
            if (_isBound || _eventBus == null || uiDocument == null || !isActiveAndEnabled)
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

            // Ensure this higher-sorting debug UIDocument never blocks pointer clicks outside interactive elements.
            root.pickingMode = PickingMode.Ignore;
            root.style.position = Position.Absolute;
            root.style.left = 0f;
            root.style.top = 0f;
            root.style.right = 0f;
            root.style.bottom = 0f;

            VisualElement debugRoot = root.Q<VisualElement>(DebugRootName);
            if (debugRoot != null)
            {
                debugRoot.pickingMode = PickingMode.Ignore;
            }

            VisualElement legacyEveningPanel = root.Q<VisualElement>("evening-panel");
            if (legacyEveningPanel != null)
            {
                legacyEveningPanel.style.display = DisplayStyle.None;
                legacyEveningPanel.pickingMode = PickingMode.Ignore;
            }

            _debugPanel = root.Q<VisualElement>(DebugPanelName);
            _openButton = root.Q<Button>(OpenButtonName);
            _collapseButton = root.Q<Button>(CollapseButtonName);
            _toggleButton = root.Q<Button>(ToggleButtonName);
            _nextDayButton = root.Q<Button>(NextDayButtonName);
            _addCashButton = root.Q<Button>(AddCashButtonName);
            _subCashButton = root.Q<Button>(SubCashButtonName);
            _jumpDay5Button = root.Q<Button>(JumpDay5ButtonName);
            _restartButton = root.Q<Button>(RestartButtonName);
            _phaseLabel = root.Q<Label>(PhaseLabelName);
            _testingGroup = root.Q<VisualElement>("debug-testing-group");

            if (_toggleButton == null || _phaseLabel == null)
            {
                Debug.LogError("[DebugRoomTogglePresenter] Debug overlay elements not found in UXML.", this);
                return;
            }

            bool canCycleDays = _sessionState != null && _database != null && _database.Milestones.Count > 0;
            bool hasEvaluationTools = _chapterEvaluationService != null;

            if (_openButton != null)
            {
                _openButton.clicked += HandleOpenClicked;
            }

            if (_collapseButton != null)
            {
                _collapseButton.clicked += HandleCollapseClicked;
            }

            _toggleButton.clicked += HandleToggleClicked;

            if (_nextDayButton != null)
            {
                _nextDayButton.style.display = canCycleDays ? DisplayStyle.Flex : DisplayStyle.None;
                _nextDayButton.clicked += HandleNextDayClicked;
            }

            if (_testingGroup != null)
            {
                SetElementVisible(_testingGroup, hasEvaluationTools);
            }

            if (_addCashButton != null)
            {
                _addCashButton.clicked += HandleAddCashClicked;
            }

            if (_subCashButton != null)
            {
                _subCashButton.clicked += HandleSubCashClicked;
            }

            if (_jumpDay5Button != null)
            {
                _jumpDay5Button.clicked += HandleJumpDay5Clicked;
            }

            if (_restartButton != null)
            {
                _restartButton.clicked += HandleRestartClicked;
            }

            _eventBus.Subscribe<PhaseChangedEvent>(HandlePhaseChanged);
            _eventBus.Subscribe<SessionStateChangedEvent>(HandleSessionStateChanged);
            _isBound = true;

            ApplyExpandedState();
            RefreshPhaseLabel();
        }

        private void Unbind()
        {
            _pendingBind = false;
            if (!_isBound)
            {
                return;
            }

            if (_openButton != null)
            {
                _openButton.clicked -= HandleOpenClicked;
            }

            if (_collapseButton != null)
            {
                _collapseButton.clicked -= HandleCollapseClicked;
            }

            if (_toggleButton != null)
            {
                _toggleButton.clicked -= HandleToggleClicked;
            }

            if (_nextDayButton != null)
            {
                _nextDayButton.clicked -= HandleNextDayClicked;
            }

            if (_addCashButton != null)
            {
                _addCashButton.clicked -= HandleAddCashClicked;
            }

            if (_subCashButton != null)
            {
                _subCashButton.clicked -= HandleSubCashClicked;
            }

            if (_jumpDay5Button != null)
            {
                _jumpDay5Button.clicked -= HandleJumpDay5Clicked;
            }

            if (_restartButton != null)
            {
                _restartButton.clicked -= HandleRestartClicked;
            }

            if (_eventBus != null)
            {
                _eventBus.Unsubscribe<PhaseChangedEvent>(HandlePhaseChanged);
                _eventBus.Unsubscribe<SessionStateChangedEvent>(HandleSessionStateChanged);
            }

            _debugPanel = null;
            _openButton = null;
            _collapseButton = null;
            _toggleButton = null;
            _nextDayButton = null;
            _addCashButton = null;
            _subCashButton = null;
            _jumpDay5Button = null;
            _restartButton = null;
            _phaseLabel = null;
            _testingGroup = null;
            _isBound = false;
        }

        private void ApplyExpandedState()
        {
            if (_currentPhase == GamePhase.MainMenu)
            {
                SetElementVisible(_openButton, false);
                SetElementVisible(_debugPanel, false);
                return;
            }

            if (_openButton != null)
            {
                // When DebugOverlay.uxml includes the compact launcher pill, toggle cleanly between pill and panel.
                SetElementVisible(_openButton, !_isExpanded);
                SetElementVisible(_debugPanel, _isExpanded);
            }
            else if (_debugPanel != null)
            {
                // Fallback if an older UXML without debug-open-button is loaded.
                SetElementVisible(_debugPanel, true);
            }
        }

        private void HandleOpenClicked() => SetExpanded(true);
        private void HandleCollapseClicked() => SetExpanded(false);

        private void HandleToggleClicked()
        {
            GamePhase next = _currentPhase == GamePhase.Evening ? GamePhase.Office : GamePhase.Evening;
            if (_stateMachine != null)
            {
                _stateMachine.TransitionTo(next);
            }
            else
            {
                _eventBus.Publish(new PhaseChangedEvent(_currentPhase, next));
            }
        }

        private void HandleNextDayClicked()
        {
            if (_sessionState == null || _database == null || _database.Milestones.Count == 0)
            {
                return;
            }

            int total = Math.Max(1, _database.Milestones.Count);
            int nextIndex;

            if (_eveningService != null)
            {
                nextIndex = _eveningService.CompleteEveningAndSleep();
                if (_stateMachine != null &&
                    (_stateMachine.CurrentPhase == GamePhase.Victory || _stateMachine.CurrentPhase == GamePhase.GameOver))
                {
                    Debug.Log(
                        $"[DebugRoomTogglePresenter] Zakończono Dzień {total}/{total} -> otwarto ekran podsumowania ({_stateMachine.CurrentPhase}).",
                        this);
                    return;
                }
            }
            else if (_marketSimulator != null)
            {
                nextIndex = _marketSimulator.AdvanceToNextMilestone();
                if (_stateMachine != null && _stateMachine.CurrentPhase != GamePhase.Office)
                {
                    _stateMachine.TransitionTo(GamePhase.Office);
                }
            }
            else
            {
                nextIndex = (_sessionState.CurrentMilestoneIndex + 1) % total;
                _sessionState.CurrentMilestoneIndex = nextIndex;
                _eventBus.Publish(new SessionStateChangedEvent());
                if (_stateMachine != null && _stateMachine.CurrentPhase != GamePhase.Office)
                {
                    _stateMachine.TransitionTo(GamePhase.Office);
                }
            }

            MilestoneSO milestone = _database.GetMilestone(nextIndex);
            string titleSuffix = milestone != null ? $" ({milestone.Title})" : string.Empty;
            Debug.Log(
                $"[DebugRoomTogglePresenter] Rozpoczęto Dzień {nextIndex + 1} / {total}{titleSuffix}.",
                this);
        }

        private void HandleAddCashClicked()
        {
            if (_chapterEvaluationService == null)
            {
                return;
            }

            _chapterEvaluationService.ApplyDebugCompanyCashDelta(DebugCompanyBonusAmount, "zastrzyk kapitału testowego");
            Debug.Log($"[DebugRoomTogglePresenter] Dodano +$15,000 do budżetu firmy (Aktualnie: ${_sessionState.CompanyCash:N0}).", this);
        }

        private void HandleSubCashClicked()
        {
            if (_chapterEvaluationService == null)
            {
                return;
            }

            _chapterEvaluationService.ApplyDebugCompanyCashDelta(DebugCompanyExpenseAmount, "nadzwyczajne koszty utrzymania wydawnictwa");
            Debug.Log($"[DebugRoomTogglePresenter] Naliczone -$5,000 kosztów firmy (Aktualnie: ${_sessionState.CompanyCash:N0}).", this);
        }

        private void HandleJumpDay5Clicked()
        {
            if (_chapterEvaluationService == null)
            {
                return;
            }

            _chapterEvaluationService.FastForwardToFinalMilestoneEvening();
            Debug.Log("[DebugRoomTogglePresenter] Przeskoczono do wieczoru Dnia 5 / 5 (Mieszkanie).", this);
        }

        private void HandleRestartClicked()
        {
            if (_chapterEvaluationService == null)
            {
                return;
            }

            _chapterEvaluationService.RestartChapter();
            Debug.Log("[DebugRoomTogglePresenter] Zresetowano sesję do Dnia 1 (Biuro).", this);
        }

        private void HandlePhaseChanged(PhaseChangedEvent phaseChanged)
        {
            _currentPhase = phaseChanged.Current;
            ApplyExpandedState();
            RefreshPhaseLabel();
        }

        private void HandleSessionStateChanged(SessionStateChangedEvent stateChanged)
        {
            RefreshPhaseLabel();
        }

        private void RefreshPhaseLabel()
        {
            if (_phaseLabel == null)
            {
                return;
            }

            string daySuffix = string.Empty;
            if (_sessionState != null && _database != null && _database.Milestones.Count > 0)
            {
                daySuffix = $" • D{_sessionState.CurrentMilestoneIndex + 1}/{_database.Milestones.Count}";
            }

            string phaseText = _currentPhase switch
            {
                GamePhase.Office => "Faza: Biuro",
                GamePhase.DayReport => "Faza: Raport P&L",
                GamePhase.Evening => "Faza: Mieszkanie",
                GamePhase.GameOver => "Faza: Porażka",
                GamePhase.Victory => "Faza: Zwycięstwo",
                _ => "Faza: Biuro"
            };

            _phaseLabel.text = $"{phaseText}{daySuffix}";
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
