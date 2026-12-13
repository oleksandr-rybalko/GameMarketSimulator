using System.Collections.Generic;
using System.Globalization;
using System.Text;
using GameMarketSim.Data;
using GameMarketSim.Simulation;
using GameMarketSim.UI;
using GameMarketSim.World2D;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameMarketSim.Core
{
    /// <summary>
    /// Composition root. Creates core services, initializes <see cref="GameSessionState"/> from
    /// <see cref="GameDatabaseSO"/>, registers services in <see cref="ServiceLocator"/>, and injects
    /// dependencies into scene views/presenters (including <see cref="TransitionPresenter"/> and <see cref="AudioManager"/>).
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class GameBootstrap : MonoBehaviour
    {
        [SerializeField] private GameDatabaseSO gameDatabase;
        [SerializeField] private RoomEnvironmentView roomEnvironmentView;
        [SerializeField] private DebugRoomTogglePresenter debugRoomTogglePresenter;
        [SerializeField] private OfficeMonitorPresenter officeMonitorPresenter;
        [SerializeField] private DailyReportPresenter dailyReportPresenter;
        [SerializeField] private ApartmentPresenter apartmentPresenter;
        [SerializeField] private ChapterEndPresenter chapterEndPresenter;
        [SerializeField] private ConfirmModalPresenter confirmModalPresenter;
        [SerializeField] private TransitionPresenter transitionPresenter;
        [SerializeField] private ShellMenuPresenter shellMenuPresenter;
        [SerializeField] private AudioManager audioManager;
        [SerializeField] private GamePhase initialPhase = GamePhase.MainMenu;

        private EventBus _eventBus;
        private GameStateMachine _stateMachine;
        private GameSessionState _sessionState;
        private PublisherActionsService _publisherActions;
        private InboxService _inboxService;
        private MarketSimulator _marketSimulator;
        private ChapterEvaluationService _chapterEvaluationService;
        private EveningService _eveningService;

        public GameDatabaseSO GameDatabase => gameDatabase;
        public GameStateMachine StateMachine => _stateMachine;
        public GameSessionState SessionState => _sessionState;
        public PublisherActionsService PublisherActions => _publisherActions;
        public InboxService InboxService => _inboxService;
        public MarketSimulator MarketSimulator => _marketSimulator;
        public ChapterEvaluationService ChapterEvaluationService => _chapterEvaluationService;
        public EveningService EveningService => _eveningService;

        private void Awake()
        {
            ServiceLocator.Clear();

            _eventBus = new EventBus
            {
                HandlerExceptionSink = Debug.LogException
            };
            ServiceLocator.Register(_eventBus);

            GamePhase effectiveStartPhase = shellMenuPresenter != null ? GamePhase.MainMenu : initialPhase;
            _stateMachine = new GameStateMachine(_eventBus, effectiveStartPhase);
            ServiceLocator.Register(_stateMachine);

            InitializeSessionData();

            if (audioManager != null)
            {
                ServiceLocator.Register(audioManager);
                audioManager.Initialize(_eventBus, _eveningService, effectiveStartPhase);
            }

            if (roomEnvironmentView != null)
            {
                roomEnvironmentView.Initialize(_eventBus, _sessionState, gameDatabase);
            }
            else
            {
                Debug.LogError("[GameBootstrap] RoomEnvironmentView reference is missing. Re-run the scene setup tool.", this);
            }
        }

        private void Start()
        {
            if (debugRoomTogglePresenter != null)
            {
                debugRoomTogglePresenter.Initialize(
                    _eventBus,
                    _stateMachine,
                    _sessionState,
                    gameDatabase,
                    _marketSimulator,
                    _eveningService,
                    _chapterEvaluationService);
                RegisterClickAudio(debugRoomTogglePresenter);
            }
            else
            {
                Debug.LogError("[GameBootstrap] DebugRoomTogglePresenter reference is missing. Re-run the scene setup tool.", this);
            }

            bool hasReportUi = dailyReportPresenter != null;
            if (dailyReportPresenter != null)
            {
                if (_marketSimulator != null)
                {
                    dailyReportPresenter.Initialize(_eventBus, _stateMachine, _marketSimulator);
                }

                RegisterClickAudio(dailyReportPresenter);
            }
            else
            {
                Debug.LogWarning(
                    "[GameBootstrap] DailyReportPresenter reference is missing on GameBootstrap. " +
                    "Run 'Tools/Game Market Simulator/4. Setup Financial Report UI' in the Unity menu.",
                    this);
            }

            if (confirmModalPresenter != null)
            {
                ServiceLocator.Register(confirmModalPresenter);
                confirmModalPresenter.Initialize(_eventBus, _stateMachine);
                RegisterClickAudio(confirmModalPresenter);
            }

            if (apartmentPresenter != null)
            {
                if (_sessionState != null && gameDatabase != null && _eveningService != null)
                {
                    apartmentPresenter.Initialize(
                        _eventBus,
                        _sessionState,
                        gameDatabase,
                        _eveningService,
                        _stateMachine,
                        confirmModalPresenter);
                }

                RegisterClickAudio(apartmentPresenter);
            }
            else
            {
                Debug.LogWarning(
                    "[GameBootstrap] ApartmentPresenter reference is missing on GameBootstrap. " +
                    "Run 'Tools/Game Market Simulator/5. Setup Evening Apartment UI' in the Unity menu.",
                    this);
            }

            if (officeMonitorPresenter != null)
            {
                if (_sessionState != null && gameDatabase != null && _publisherActions != null)
                {
                    officeMonitorPresenter.Initialize(
                        _eventBus,
                        _sessionState,
                        gameDatabase,
                        _publisherActions,
                        _stateMachine,
                        _marketSimulator,
                        hasReportUi,
                        _chapterEvaluationService,
                        _inboxService,
                        confirmModalPresenter);
                }

                RegisterClickAudio(officeMonitorPresenter);
            }
            else
            {
                Debug.LogWarning(
                    "[GameBootstrap] OfficeMonitorPresenter reference is missing on GameBootstrap. " +
                    "Run 'Tools/Game Market Simulator/3. Setup Office Monitor UI' in the Unity menu.",
                    this);
            }

            if (chapterEndPresenter != null)
            {
                if (_chapterEvaluationService != null && gameDatabase != null)
                {
                    chapterEndPresenter.Initialize(
                        _eventBus,
                        _stateMachine,
                        gameDatabase,
                        _chapterEvaluationService);
                }

                RegisterClickAudio(chapterEndPresenter);
            }
            else
            {
                Debug.LogWarning(
                    "[GameBootstrap] ChapterEndPresenter reference is missing on GameBootstrap. " +
                    "Run 'Tools/Game Market Simulator/6. Setup Chapter Ending UI' in the Unity menu.",
                    this);
            }

            if (transitionPresenter != null && _sessionState != null && gameDatabase != null)
            {
                transitionPresenter.Initialize(_eventBus, _sessionState, gameDatabase, audioManager);
            }

            GamePhase effectiveStartPhase = shellMenuPresenter != null ? GamePhase.MainMenu : initialPhase;

            if (shellMenuPresenter != null)
            {
                shellMenuPresenter.Initialize(
                    _eventBus,
                    _stateMachine,
                    _chapterEvaluationService,
                    audioManager,
                    confirmModalPresenter);
                RegisterClickAudio(shellMenuPresenter);
            }

            _stateMachine.ForcePhase(effectiveStartPhase);

            if (transitionPresenter != null && effectiveStartPhase != GamePhase.MainMenu)
            {
                transitionPresenter.PlayOpeningTransition(effectiveStartPhase);
            }
        }

        private void OnDestroy()
        {
            _inboxService?.Dispose();
            _chapterEvaluationService?.Dispose();
            _eventBus?.Clear();
            ServiceLocator.Clear();
        }

        private void RegisterClickAudio(Component presenterComponent)
        {
            if (audioManager == null || presenterComponent == null)
            {
                return;
            }

            UIDocument doc = presenterComponent.GetComponent<UIDocument>();
            if (doc != null)
            {
                audioManager.RegisterUiDocumentForClickSfx(doc);
            }
        }

        private void InitializeSessionData()
        {
            if (gameDatabase == null)
            {
                Debug.LogError(
                    "[GameBootstrap] GameDatabaseSO reference is missing on GameBootstrap. " +
                    "Run 'Tools/Game Market Simulator/2. Generate MVP Data Assets' in the Unity menu.",
                    this);
                return;
            }

            if (gameDatabase.BalanceConfig == null)
            {
                Debug.LogError(
                    "[GameBootstrap] GameBalanceConfigSO is missing inside GameDatabaseSO. " +
                    "Re-run 'Tools/Game Market Simulator/2. Generate MVP Data Assets'.",
                    this);
                return;
            }

            ServiceLocator.Register(gameDatabase);

            _sessionState = GameSessionState.CreateNew(gameDatabase);
            ServiceLocator.Register(_sessionState);

            _publisherActions = new PublisherActionsService(_sessionState, gameDatabase, _eventBus);
            ServiceLocator.Register(_publisherActions);

            _inboxService = new InboxService(_sessionState, gameDatabase, _eventBus);
            ServiceLocator.Register(_inboxService);

            _marketSimulator = new MarketSimulator(_sessionState, gameDatabase, _eventBus);
            ServiceLocator.Register(_marketSimulator);

            _chapterEvaluationService = new ChapterEvaluationService(
                _sessionState,
                gameDatabase,
                _eventBus,
                _stateMachine,
                _marketSimulator);
            ServiceLocator.Register(_chapterEvaluationService);

            _eveningService = new EveningService(
                _sessionState,
                gameDatabase,
                _eventBus,
                _stateMachine,
                _marketSimulator,
                _chapterEvaluationService);
            ServiceLocator.Register(_eveningService);

            LogInitialSessionState();
        }

        private void LogInitialSessionState()
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            GameBalanceConfigSO balance = gameDatabase.BalanceConfig;
            MilestoneSO milestone = gameDatabase.GetMilestone(_sessionState.CurrentMilestoneIndex);
            List<GameOfferSO> availableOffers = _sessionState.GetAvailableOffers(gameDatabase);

            string milestoneLabel = milestone != null
                ? $"Milestone {milestone.DayNumber} ({milestone.DateLabel} — {milestone.Title})"
                : $"Milestone {_sessionState.CurrentMilestoneIndex + 1}";

            var offerNames = new StringBuilder();
            for (int i = 0; i < availableOffers.Count; i++)
            {
                if (i > 0)
                {
                    offerNames.Append(", ");
                }

                GameOfferSO offer = availableOffers[i];
                offerNames.Append($"{offer.Title} (${offer.LicenseCost.ToString("N0", inv)})");
            }

            Debug.Log(
                $"[GameBootstrap] Session initialized | {milestoneLabel} | " +
                $"Company: ${_sessionState.CompanyCash.ToString("N0", inv)} / " +
                $"Personal: ${_sessionState.PersonalCash.ToString("N0", inv)} " +
                $"(Salary: ${balance.PersonalSalaryPerMilestone.ToString("N0", inv)}, " +
                $"Win Target: ${balance.TargetCompanyCash.ToString("N0", inv)} & >={balance.RequiredProfitableGames} profitable games) | " +
                $"Available offers: {availableOffers.Count} [{offerNames}] | " +
                $"Inbox unread: {_sessionState.CountUnreadInboxMessages()} | " +
                $"Database loaded: {gameDatabase.Milestones.Count} milestones, " +
                $"{gameDatabase.GameOffers.Count} offers, " +
                $"{gameDatabase.Decorations.Count} decorations, " +
                $"{gameDatabase.Dialogues.Count} Jessica dialogues, " +
                $"{gameDatabase.EmailTemplates.Count} email templates.",
                this);
        }
    }
}
