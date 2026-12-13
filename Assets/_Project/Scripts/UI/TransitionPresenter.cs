using System;
using System.Globalization;
using GameMarketSim.Core;
using GameMarketSim.Data;
using GameMarketSim.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameMarketSim.UI
{
    /// <summary>
    /// Full-screen illustrated transition presenter (<c>TransitionView.uxml</c>) in Hybrid C style:
    /// 1) Morning (<c>Poranek w biurze</c>): <c>bg_transition_morning.png</c> + right-side firm card + <c>Rozpocznij zmianę</c> (zero rent/home mentions),
    /// 2) Evening (<c>Powrót do mieszkania</c>): <c>bg_transition_evening.png</c> + salary &amp; personal cash card + Day 2/4 rent notice + <c>Wejdź do domu</c>.
    /// </summary>
    public sealed class TransitionPresenter : MonoBehaviour
    {
        private enum SequenceState
        {
            Idle = 0,
            FadingIn = 1,
            WaitingForConfirm = 2,
            FadingOut = 3
        }

        private const string HiddenClassName = "hidden";
        private const float FadeInDuration = 0.28f;
        private const float FadeOutDuration = 0.24f;

        [SerializeField] private UIDocument uiDocument;
        [SerializeField] private Sprite morningBackgroundSprite;
        [SerializeField] private Sprite eveningBackgroundSprite;

        private EventBus _eventBus;
        private GameSessionState _sessionState;
        private GameDatabaseSO _database;
        private AudioManager _audioManager;

        private VisualElement _documentRoot;
        private VisualElement _backdrop;
        private Image _backgroundImage;
        private Label _headerLabel;
        private Label _bodyLabel;
        private Label _balanceLabel;
        private VisualElement _saleAlertBox;
        private Label _saleAlertLabel;
        private VisualElement _rentAlertBox;
        private Label _rentAlertLabel;
        private Button _actionButton;

        private SequenceState _sequenceState = SequenceState.Idle;
        private float _stateTimer;
        private float _currentAlpha;
        private bool _suppressNextAutoPhaseTrigger;
        private bool _isBound;
        private bool _pendingBind;
        private bool _pendingOpeningCard;
        private GamePhase _pendingOpeningPhase = GamePhase.Office;

        public void Initialize(
            EventBus eventBus,
            GameSessionState sessionState,
            GameDatabaseSO database,
            AudioManager audioManager = null)
        {
            Unbind();

            _eventBus = eventBus;
            _sessionState = sessionState;
            _database = database;
            _audioManager = audioManager;

            if (_audioManager == null)
            {
                ServiceLocator.TryGet(out _audioManager);
            }

            _pendingBind = true;
            Bind();
        }

        public void PlayOpeningTransition(GamePhase startingPhase)
        {
            _suppressNextAutoPhaseTrigger = false;
            if (!_isBound)
            {
                _pendingOpeningCard = true;
                _pendingOpeningPhase = startingPhase;
                return;
            }

            ShowTransitionForPhase(startingPhase, instantAppear: true);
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

            if (!_isBound || _sequenceState == SequenceState.Idle || _sequenceState == SequenceState.WaitingForConfirm)
            {
                return;
            }

            TickFade(Mathf.Min(Time.unscaledDeltaTime, 0.08f));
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
                _sessionState == null ||
                _database == null)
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

            _backdrop = root.Q<VisualElement>("transition-backdrop");
            _backgroundImage = root.Q<Image>("transition-bg-image");
            _headerLabel = root.Q<Label>("transition-header-label");
            _bodyLabel = root.Q<Label>("transition-body-label");
            _balanceLabel = root.Q<Label>("transition-balance-label");
            _saleAlertBox = root.Q<VisualElement>("transition-sale-alert-box");
            _saleAlertLabel = root.Q<Label>("transition-sale-alert-label");
            _rentAlertBox = root.Q<VisualElement>("transition-rent-alert-box");
            _rentAlertLabel = root.Q<Label>("transition-rent-alert-label");
            _actionButton = root.Q<Button>("transition-action-button");

            if (_backdrop == null || _headerLabel == null || _bodyLabel == null || _balanceLabel == null || _actionButton == null)
            {
                Debug.LogError("[TransitionPresenter] Required UXML elements are missing in TransitionView.uxml.", this);
                return;
            }

            _actionButton.clicked += HandleActionButtonClicked;

            _eventBus.Subscribe<PhaseChangedEvent>(HandlePhaseChanged);
            _eventBus.Subscribe<SessionRestartedEvent>(HandleSessionRestarted);

            _isBound = true;
            HideImmediately();

            if (_pendingOpeningCard)
            {
                _pendingOpeningCard = false;
                ShowTransitionForPhase(_pendingOpeningPhase, instantAppear: true);
            }
        }

        private void Unbind()
        {
            _pendingBind = false;
            if (!_isBound)
            {
                return;
            }

            if (_actionButton != null)
            {
                _actionButton.clicked -= HandleActionButtonClicked;
            }

            if (_eventBus != null)
            {
                _eventBus.Unsubscribe<PhaseChangedEvent>(HandlePhaseChanged);
                _eventBus.Unsubscribe<SessionRestartedEvent>(HandleSessionRestarted);
            }

            _sequenceState = SequenceState.Idle;
            _documentRoot = null;
            _backdrop = null;
            _actionButton = null;
            _isBound = false;
        }

        private void HandleActionButtonClicked()
        {
            if (_sequenceState == SequenceState.Idle || _sequenceState == SequenceState.FadingOut)
            {
                return;
            }

            if (_audioManager == null)
            {
                ServiceLocator.TryGet(out _audioManager);
            }

            _audioManager?.PlayClick();
            _sequenceState = SequenceState.FadingOut;
            _stateTimer = 0f;
        }

        private void HandleSessionRestarted(SessionRestartedEvent restarted)
        {
            _suppressNextAutoPhaseTrigger = true;
            ShowTransitionForPhase(GamePhase.Office, instantAppear: true);
        }

        private void HandlePhaseChanged(PhaseChangedEvent phaseChanged)
        {
            if (phaseChanged.Current == GamePhase.MainMenu)
            {
                _suppressNextAutoPhaseTrigger = false;
                HideImmediately();
                return;
            }

            if (_suppressNextAutoPhaseTrigger)
            {
                _suppressNextAutoPhaseTrigger = false;
                return;
            }

            if (phaseChanged.Current == GamePhase.Evening && phaseChanged.Previous != GamePhase.Evening)
            {
                ShowTransitionForPhase(GamePhase.Evening, instantAppear: false);
            }
            else if (phaseChanged.Current == GamePhase.Office && phaseChanged.Previous != GamePhase.Office)
            {
                ShowTransitionForPhase(GamePhase.Office, instantAppear: false);
            }
        }

        private void ShowTransitionForPhase(GamePhase phase, bool instantAppear)
        {
            if (!_isBound)
            {
                return;
            }

            int totalDays = Math.Max(1, _database.Milestones.Count);
            MilestoneSO milestone = _database.GetMilestone(_sessionState.CurrentMilestoneIndex);
            int dayNumber = milestone != null ? milestone.DayNumber : _sessionState.CurrentMilestoneIndex + 1;
            bool isEvening = phase == GamePhase.Evening;

            if (_backgroundImage != null)
            {
                Sprite targetSprite = isEvening ? eveningBackgroundSprite : morningBackgroundSprite;
                _backgroundImage.sprite = targetSprite;
                _backgroundImage.scaleMode = ScaleMode.ScaleAndCrop;
                _backgroundImage.style.display = targetSprite != null ? DisplayStyle.Flex : DisplayStyle.None;
            }

            if (isEvening)
            {
                int salary = _database.BalanceConfig != null
                    ? Math.Max(0, _database.BalanceConfig.PlayerSalary)
                    : 800;

                _headerLabel.text = "WIECZÓR • Powrót do mieszkania";
                _bodyLabel.text = $"Praca zakończona. Wynagrodzenie +{FormatCurrency(salary)} zostało przelane na Twoje konto.";
                _balanceLabel.text = $"Konto osobiste: {FormatCurrency(_sessionState.PersonalCash)}";
                _actionButton.text = "Wejdź do domu";
                SetElementVisible(_saleAlertBox, false);

                int scheduledRentToday = milestone != null ? milestone.RentDueAmount : 0;
                bool isRentDueDay = scheduledRentToday > 0 || dayNumber == 2 || dayNumber == 4;
                SetElementVisible(_rentAlertBox, isRentDueDay);
                if (isRentDueDay && _rentAlertLabel != null)
                {
                    int displayRent = scheduledRentToday > 0 ? scheduledRentToday : 600;
                    _rentAlertLabel.text = $"Dzisiaj musisz zapłacić czynsz w kwocie {FormatCurrency(displayRent)}.";
                }
            }
            else
            {
                _headerLabel.text = $"DZIEŃ {dayNumber} / {totalDays} • Poranek w biurze";
                _bodyLabel.text = "Czas na pracę! Marek czeka na poranne raporty i nowe umowy.";
                _balanceLabel.text = $"Budżet firmy: {FormatCurrency(_sessionState.CompanyCash)}";
                _actionButton.text = "Rozpocznij zmianę";

                bool isSaleMorning = (milestone != null && milestone.IsSaleEvent) || dayNumber == 4;
                SetElementVisible(_saleAlertBox, isSaleMorning);
                if (isSaleMorning && _saleAlertLabel != null)
                {
                    _saleAlertLabel.text = "SEZONOWA WYPRZEDAŻ! Dziś ruch w sklepach jest znacznie wyższy — sprawdź ceny i serwery.";
                }

                // Strictly NO rent or domestic mentions in the morning!
                SetElementVisible(_rentAlertBox, false);
            }

            _stateTimer = 0f;
            _documentRoot.style.display = DisplayStyle.Flex;
            _backdrop.EnableInClassList(HiddenClassName, false);
            _backdrop.style.display = DisplayStyle.Flex;
            _backdrop.pickingMode = PickingMode.Position;

            if (instantAppear)
            {
                _currentAlpha = 1f;
                _backdrop.style.opacity = 1f;
                _sequenceState = SequenceState.WaitingForConfirm;
            }
            else
            {
                _currentAlpha = 0f;
                _backdrop.style.opacity = 0f;
                _sequenceState = SequenceState.FadingIn;
            }
        }

        private void TickFade(float dt)
        {
            _stateTimer += dt;

            switch (_sequenceState)
            {
                case SequenceState.FadingIn:
                    _currentAlpha = Mathf.Clamp01(_stateTimer / FadeInDuration);
                    _backdrop.style.opacity = _currentAlpha;
                    if (_stateTimer >= FadeInDuration)
                    {
                        _currentAlpha = 1f;
                        _backdrop.style.opacity = 1f;
                        _sequenceState = SequenceState.WaitingForConfirm;
                        _stateTimer = 0f;
                    }

                    break;

                case SequenceState.FadingOut:
                    _currentAlpha = 1f - Mathf.Clamp01(_stateTimer / FadeOutDuration);
                    _backdrop.style.opacity = _currentAlpha;
                    if (_stateTimer >= FadeOutDuration)
                    {
                        HideImmediately();
                    }

                    break;
            }
        }

        private void HideImmediately()
        {
            _sequenceState = SequenceState.Idle;
            _stateTimer = 0f;
            _currentAlpha = 0f;

            if (_backdrop != null)
            {
                _backdrop.style.opacity = 0f;
                _backdrop.EnableInClassList(HiddenClassName, true);
                _backdrop.style.display = DisplayStyle.None;
                _backdrop.pickingMode = PickingMode.Ignore;
            }

            if (_documentRoot != null)
            {
                _documentRoot.style.display = DisplayStyle.None;
            }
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

        private static string FormatCurrency(int amount)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            return amount < 0
                ? $"-${Math.Abs(amount).ToString("N0", inv)}"
                : $"${amount.ToString("N0", inv)}";
        }
    }
}
