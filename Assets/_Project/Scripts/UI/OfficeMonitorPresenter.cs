using System;
using System.Collections.Generic;
using System.Globalization;
using GameMarketSim.Core;
using GameMarketSim.Data;
using GameMarketSim.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameMarketSim.UI
{
    /// <summary>
    /// UI Toolkit presenter for the daytime Office Monitor (Style "Hybrid C").
    /// Supports 3 distinct tabs:
    /// 1) Rynek licencji (3-column offer cards with cover art, Singleplayer/Multiplayer badge, and buy button),
    /// 2) Moje gry (X) (owned games with cover art, live audience price reaction indicator, server slider, and 3 actions),
    /// 3) Poczta (X) (split email list + warm paper reader with sender portrait).
    /// Strictly displays firm-only metrics (zero personal finance elements).
    /// </summary>
    public sealed class OfficeMonitorPresenter : MonoBehaviour
    {
        private enum OfficeTab
        {
            Market = 0,
            Portfolio = 1,
            Inbox = 2
        }

        private const string HiddenClassName = "hidden";
        private const string ActiveNavTabClass = "office-nav-tab-active";
        private const int ServerBudgetStep = 10;
        private const int LowCompanyCashThreshold = 2000;

        [SerializeField] private UIDocument uiDocument;
        [SerializeField] private VisualTreeAsset offerCardTemplate;
        [SerializeField] private VisualTreeAsset ownedGameCardTemplate;

        private readonly List<OfferCardBinding> _offerBindings = new List<OfferCardBinding>();
        private readonly List<PortfolioCardBinding> _portfolioBindings = new List<PortfolioCardBinding>();
        private readonly List<InboxRowBinding> _inboxBindings = new List<InboxRowBinding>();

        private EventBus _eventBus;
        private GameSessionState _sessionState;
        private GameDatabaseSO _database;
        private PublisherActionsService _publisherActions;
        private GameStateMachine _stateMachine;
        private MarketSimulator _marketSimulator;
        private ChapterEvaluationService _chapterEvaluation;
        private InboxService _inboxService;
        private ConfirmModalPresenter _confirmModal;
        private bool _hasReportUi;

        private VisualElement _documentRoot;
        private VisualElement _overlayRoot;
        private VisualElement _monitorAssembly;
        private VisualElement _monitorBezel;
        private VisualElement _monitorFrame;
        private Label _milestoneDayLabel;
        private Label _milestoneSaleBadge;
        private Label _companyCashLabel;
        private Label _reputationLabel;
        private Button _endShiftButton;

        // 3 Navigation Tabs
        private Button _tabMarketButton;
        private Button _tabPortfolioButton;
        private Button _tabInboxButton;
        private Label _inboxUnreadBadge;

        private VisualElement _marketWorkspace;
        private VisualElement _portfolioWorkspace;
        private VisualElement _inboxWorkspace;

        // Tab 1: Rynek licencji
        private VisualElement _offersEmptyState;
        private ScrollView _offersScroll;
        private VisualElement _offersGrid;

        // Tab 2: Moje gry
        private VisualElement _portfolioEmptyState;
        private ScrollView _portfolioScroll;

        // Tab 3: Poczta
        private ScrollView _inboxListScroll;
        private VisualElement _inboxReaderAvatar;
        private Label _inboxReaderCategory;
        private Label _inboxReaderDate;
        private Label _inboxReaderSubject;
        private Label _inboxReaderSender;
        private VisualElement _inboxReaderContent;
        private Label _inboxReaderBody;

        // Day 1 Morning Operational Briefing (Preserved for Step 9B)
        private VisualElement _briefingCard;
        private Label _briefingTagLabel;
        private VisualElement _briefingAvatar;
        private Label _briefingSenderLabel;
        private Label _briefingTitleLabel;
        private Label _briefingBodyLabel;
        private Button _briefingConfirmButton;

        private Label _statusMessageLabel;
        private OfficeTab _activeTab = OfficeTab.Market;
        private string _selectedMessageId;
        private bool _isBound;
        private bool _pendingBind;

        public void Initialize(
            EventBus eventBus,
            GameSessionState sessionState,
            GameDatabaseSO database,
            PublisherActionsService publisherActions,
            GameStateMachine stateMachine,
            MarketSimulator marketSimulator = null,
            bool hasReportUi = false,
            ChapterEvaluationService chapterEvaluation = null,
            InboxService inboxService = null,
            ConfirmModalPresenter confirmModal = null)
        {
            Unbind();

            _eventBus = eventBus;
            _sessionState = sessionState;
            _database = database;
            _publisherActions = publisherActions;
            _stateMachine = stateMachine;
            _marketSimulator = marketSimulator;
            _hasReportUi = hasReportUi;
            _chapterEvaluation = chapterEvaluation;
            _inboxService = inboxService;
            _confirmModal = confirmModal;

            if (_inboxService == null)
            {
                ServiceLocator.TryGet(out _inboxService);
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
                _database == null ||
                _publisherActions == null)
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

            _overlayRoot = root.Q<VisualElement>("office-overlay-root");
            _monitorAssembly = root.Q<VisualElement>("office-monitor-assembly");
            _monitorBezel = root.Q<VisualElement>("office-monitor-bezel");
            _monitorFrame = root.Q<VisualElement>("office-monitor-frame");
            _milestoneDayLabel = root.Q<Label>("milestone-day-label");
            _milestoneSaleBadge = root.Q<Label>("milestone-sale-badge");
            _companyCashLabel = root.Q<Label>("company-cash-label");
            _reputationLabel = root.Q<Label>("reputation-label");
            _endShiftButton = root.Q<Button>("end-shift-button");

            _tabMarketButton = root.Q<Button>("office-tab-market-button");
            _tabPortfolioButton = root.Q<Button>("office-tab-portfolio-button");
            _tabInboxButton = root.Q<Button>("office-tab-inbox-button");
            _inboxUnreadBadge = root.Q<Label>("inbox-unread-badge");

            _marketWorkspace = root.Q<VisualElement>("office-market-workspace");
            _portfolioWorkspace = root.Q<VisualElement>("office-portfolio-workspace");
            _inboxWorkspace = root.Q<VisualElement>("office-inbox-workspace");

            _offersEmptyState = root.Q<VisualElement>("offers-empty-state");
            _offersScroll = root.Q<ScrollView>("offers-scroll");
            _offersGrid = root.Q<VisualElement>("offers-grid");

            _portfolioEmptyState = root.Q<VisualElement>("portfolio-empty-state");
            _portfolioScroll = root.Q<ScrollView>("portfolio-scroll");

            _inboxListScroll = root.Q<ScrollView>("inbox-list-scroll");
            _inboxReaderAvatar = root.Q<VisualElement>("inbox-reader-avatar");
            _inboxReaderCategory = root.Q<Label>("inbox-reader-category");
            _inboxReaderDate = root.Q<Label>("inbox-reader-date");
            _inboxReaderSubject = root.Q<Label>("inbox-reader-subject");
            _inboxReaderSender = root.Q<Label>("inbox-reader-sender");
            _inboxReaderContent = root.Q<VisualElement>("inbox-reader-content");
            _inboxReaderBody = root.Q<Label>("inbox-reader-body");

            _briefingCard = root.Q<VisualElement>("office-briefing-card");
            _briefingTagLabel = root.Q<Label>("office-briefing-tag-label");
            _briefingAvatar = root.Q<VisualElement>("office-briefing-avatar");
            _briefingSenderLabel = root.Q<Label>("office-briefing-sender-label");
            _briefingTitleLabel = root.Q<Label>("office-briefing-title-label");
            _briefingBodyLabel = root.Q<Label>("office-briefing-body-label");
            _briefingConfirmButton = root.Q<Button>("office-briefing-confirm-button");

            _statusMessageLabel = root.Q<Label>("status-message-label");

            if (_monitorFrame == null ||
                _milestoneDayLabel == null ||
                _companyCashLabel == null ||
                _endShiftButton == null ||
                _offersScroll == null ||
                _portfolioScroll == null)
            {
                Debug.LogError("[OfficeMonitorPresenter] Required UXML elements are missing in OfficeView.uxml.", this);
                return;
            }

            if (_overlayRoot != null)
            {
                _overlayRoot.pickingMode = PickingMode.Ignore;
            }

            if (_monitorAssembly != null)
            {
                _monitorAssembly.pickingMode = PickingMode.Ignore;
            }

            if (_monitorBezel != null)
            {
                _monitorBezel.pickingMode = PickingMode.Position;
            }

            _monitorFrame.pickingMode = PickingMode.Position;

            ConfigureScrollView(_offersScroll);
            ConfigureScrollView(_portfolioScroll);
            ConfigureScrollView(_inboxListScroll);
            ConfigureScrollView(root.Q<ScrollView>("inbox-reader-scroll"));

            _endShiftButton.clicked += HandleEndShiftClicked;
            if (_tabMarketButton != null)
            {
                _tabMarketButton.clicked += HandleMarketTabClicked;
            }

            if (_tabPortfolioButton != null)
            {
                _tabPortfolioButton.clicked += HandlePortfolioTabClicked;
            }

            if (_tabInboxButton != null)
            {
                _tabInboxButton.clicked += HandleInboxTabClicked;
            }

            if (_briefingConfirmButton != null)
            {
                _briefingConfirmButton.clicked += HandleBriefingConfirmClicked;
            }

            _eventBus.Subscribe<PhaseChangedEvent>(HandlePhaseChanged);
            _eventBus.Subscribe<MilestoneAdvancedEvent>(HandleMilestoneAdvanced);
            _eventBus.Subscribe<GameLicensePurchasedEvent>(HandleGameLicensePurchased);
            _eventBus.Subscribe<GameActionExecutedEvent>(HandleGameActionExecuted);
            _eventBus.Subscribe<InboxMessageAddedEvent>(HandleInboxMessageAdded);
            _eventBus.Subscribe<CompetitorPoachedOfferEvent>(HandleCompetitorPoachedOffer);
            _eventBus.Subscribe<SessionStateChangedEvent>(HandleSessionStateChanged);
            _eventBus.Subscribe<SessionRestartedEvent>(HandleSessionRestarted);

            _isBound = true;

            SwitchTab(OfficeTab.Market);
            GamePhase activePhase = _stateMachine != null ? _stateMachine.CurrentPhase : GamePhase.Office;
            UpdateMonitorVisibility(activePhase);
            RefreshAll();
        }

        private void Unbind()
        {
            _pendingBind = false;
            UnbindOfferCards();
            UnbindPortfolioCards();
            UnbindInboxItems();

            if (!_isBound)
            {
                return;
            }

            if (_endShiftButton != null)
            {
                _endShiftButton.clicked -= HandleEndShiftClicked;
            }

            if (_tabMarketButton != null)
            {
                _tabMarketButton.clicked -= HandleMarketTabClicked;
            }

            if (_tabPortfolioButton != null)
            {
                _tabPortfolioButton.clicked -= HandlePortfolioTabClicked;
            }

            if (_tabInboxButton != null)
            {
                _tabInboxButton.clicked -= HandleInboxTabClicked;
            }

            if (_briefingConfirmButton != null)
            {
                _briefingConfirmButton.clicked -= HandleBriefingConfirmClicked;
            }

            if (_eventBus != null)
            {
                _eventBus.Unsubscribe<PhaseChangedEvent>(HandlePhaseChanged);
                _eventBus.Unsubscribe<MilestoneAdvancedEvent>(HandleMilestoneAdvanced);
                _eventBus.Unsubscribe<GameLicensePurchasedEvent>(HandleGameLicensePurchased);
                _eventBus.Unsubscribe<GameActionExecutedEvent>(HandleGameActionExecuted);
                _eventBus.Unsubscribe<InboxMessageAddedEvent>(HandleInboxMessageAdded);
                _eventBus.Unsubscribe<CompetitorPoachedOfferEvent>(HandleCompetitorPoachedOffer);
                _eventBus.Unsubscribe<SessionStateChangedEvent>(HandleSessionStateChanged);
                _eventBus.Unsubscribe<SessionRestartedEvent>(HandleSessionRestarted);
            }

            _documentRoot = null;
            _endShiftButton = null;
            _isBound = false;
        }

        private void HandleMarketTabClicked() => SwitchTab(OfficeTab.Market);

        private void HandlePortfolioTabClicked() => SwitchTab(OfficeTab.Portfolio);

        private void HandleInboxTabClicked()
        {
            SwitchTab(OfficeTab.Inbox);
            EnsureSelectedEmailMarkedRead();
            RefreshInboxSection();
            RefreshNavigationBadges();
        }

        private void SwitchTab(OfficeTab tab)
        {
            _activeTab = tab;

            SetElementVisible(_marketWorkspace, tab == OfficeTab.Market);
            SetElementVisible(_portfolioWorkspace, tab == OfficeTab.Portfolio);
            SetElementVisible(_inboxWorkspace, tab == OfficeTab.Inbox);

            _tabMarketButton?.EnableInClassList(ActiveNavTabClass, tab == OfficeTab.Market);
            _tabPortfolioButton?.EnableInClassList(ActiveNavTabClass, tab == OfficeTab.Portfolio);
            _tabInboxButton?.EnableInClassList(ActiveNavTabClass, tab == OfficeTab.Inbox);
        }

        public void RefreshAll()
        {
            if (!_isBound)
            {
                return;
            }

            RefreshTopBar();
            RefreshNavigationBadges();
            RebuildOffersList();
            RebuildPortfolioList();
            RefreshInboxSection();
            RefreshMorningBriefingCard();
        }

        private void HandleBriefingConfirmClicked()
        {
            _sessionState.HasShownOfficeMorningTutorial = true;
            RefreshMorningBriefingCard();
            SetStatusMessage("Odprawa zakończona — sprawdź Pocztę lub kup licencję na Rynku.");
        }

        private void RefreshMorningBriefingCard()
        {
            if (_briefingCard == null)
            {
                return;
            }

            if (_sessionState.CurrentMilestoneIndex > 0)
            {
                _sessionState.HasShownOfficeMorningTutorial = true;
            }

            GamePhase currentPhase = _stateMachine != null ? _stateMachine.CurrentPhase : GamePhase.Office;
            bool shouldShow = currentPhase == GamePhase.Office &&
                              _sessionState.CurrentMilestoneIndex == 0 &&
                              !_sessionState.HasShownOfficeMorningTutorial;

            SetElementVisible(_briefingCard, shouldShow);
            if (!shouldShow)
            {
                return;
            }

            if (_briefingTagLabel != null)
            {
                _briefingTagLabel.text = _database.OfficeBriefingTag;
            }

            if (_briefingSenderLabel != null)
            {
                _briefingSenderLabel.text = _database.OfficeBriefingSender;
            }

            if (_briefingTitleLabel != null)
            {
                _briefingTitleLabel.text = _database.OfficeBriefingTitle;
            }

            if (_briefingBodyLabel != null)
            {
                _briefingBodyLabel.text = _database.OfficeBriefingBody;
            }

            if (_briefingConfirmButton != null)
            {
                _briefingConfirmButton.text = _database.OfficeBriefingConfirmButton;
            }

            if (_briefingAvatar != null)
            {
                Sprite marekSprite = _database.MarekAvatar;
                SetElementVisible(_briefingAvatar, marekSprite != null);
                if (marekSprite != null)
                {
                    _briefingAvatar.style.backgroundImage = new StyleBackground(marekSprite);
                }
            }
        }

        private void RefreshTopBar()
        {
            int totalMilestones = Math.Max(1, _database.Milestones.Count);
            MilestoneSO milestone = _database.GetMilestone(_sessionState.CurrentMilestoneIndex);
            int dayNumber = milestone != null ? milestone.DayNumber : _sessionState.CurrentMilestoneIndex + 1;

            _milestoneDayLabel.text = $"Dzień {dayNumber} / {totalMilestones}";

            bool isSale = milestone != null && milestone.IsSaleEvent;
            SetElementVisible(_milestoneSaleBadge, isSale);

            int companyCash = _sessionState.CompanyCash;
            _companyCashLabel.text = $"Budżet firmy: {FormatCurrency(companyCash)}";

            int startingCash = _database.BalanceConfig != null ? _database.BalanceConfig.StartingCompanyCash : 10000;
            bool hadPositiveLastReport = _marketSimulator?.LastReport != null && _marketSimulator.LastReport.CompanyNetChange > 0;

            _companyCashLabel.RemoveFromClassList("stat-pill-company-up");
            _companyCashLabel.RemoveFromClassList("stat-pill-company-low");

            if (companyCash < LowCompanyCashThreshold)
            {
                _companyCashLabel.AddToClassList("stat-pill-company-low");
            }
            else if (companyCash > startingCash || (hadPositiveLastReport && companyCash >= 5000))
            {
                _companyCashLabel.AddToClassList("stat-pill-company-up");
            }

            if (_reputationLabel != null)
            {
                _reputationLabel.text = $"Reputacja: {_sessionState.Reputation}%";
            }
        }

        private void RefreshNavigationBadges()
        {
            int ownedCount = _sessionState.OwnedGames.Count;
            int unread = _sessionState.CountUnreadInboxMessages();
            int totalMessages = _sessionState.InboxMessages.Count;

            if (_tabMarketButton != null)
            {
                _tabMarketButton.text = "RYNEK LICENCJI";
            }

            if (_tabPortfolioButton != null)
            {
                _tabPortfolioButton.text = $"MOJE GRY ({ownedCount})";
            }

            if (_tabInboxButton != null)
            {
                _tabInboxButton.text = $"POCZTA ({totalMessages})";
            }

            if (_inboxUnreadBadge != null)
            {
                SetElementVisible(_inboxUnreadBadge, unread > 0);
                if (unread > 0)
                {
                    _inboxUnreadBadge.text = unread.ToString(CultureInfo.InvariantCulture);
                }
            }
        }

        private void RebuildOffersList()
        {
            UnbindOfferCards();
            VisualElement container = _offersGrid ?? (VisualElement)_offersScroll;
            container.Clear();

            if (offerCardTemplate == null)
            {
                Debug.LogError("[OfficeMonitorPresenter] OfferCardTemplate reference is missing.", this);
                return;
            }

            List<GameOfferSO> availableOffers = _sessionState.GetAvailableOffers(_database);

            bool hasOffers = availableOffers.Count > 0;
            SetElementVisible(_offersEmptyState, !hasOffers);
            SetElementVisible(_offersScroll, hasOffers);

            for (int i = 0; i < availableOffers.Count; i++)
            {
                GameOfferSO offer = availableOffers[i];
                TemplateContainer cardInstance = offerCardTemplate.Instantiate();
                cardInstance.style.flexShrink = 0f;

                SetLabelText(cardInstance, "offer-title", offer.Title);
                SetLabelText(cardInstance, "offer-developer", offer.DeveloperName);
                SetLabelText(cardInstance, "offer-genre", offer.Genre);
                SetLabelText(cardInstance, "offer-demand", $"Popyt: {offer.BaseDemand}");
                SetLabelText(cardInstance, "offer-quality", $"Jakość: {offer.QualityScore}%");
                SetLabelText(cardInstance, "offer-cost", FormatCurrency(offer.LicenseCost));

                BindCoverArtImage(cardInstance.Q<Image>("offer-cover-image"), offer.CoverArt);

                Label modeBadge = cardInstance.Q<Label>("offer-mode-badge");
                if (modeBadge != null)
                {
                    modeBadge.text = offer.IsMultiplayer ? "Multiplayer" : "Singleplayer";
                    modeBadge.EnableInClassList("mode-badge-multi", offer.IsMultiplayer);
                    modeBadge.EnableInClassList("mode-badge-single", !offer.IsMultiplayer);
                }

                Label expiryBadge = cardInstance.Q<Label>("offer-expiry-badge");
                bool isSecondDayOnMarket = _sessionState.GetOfferUnpurchasedDays(offer.Id) >= 1;
                SetElementVisible(expiryBadge, isSecondDayOnMarket);
                if (expiryBadge != null && isSecondDayOnMarket)
                {
                    expiryBadge.text = "OSTATNI DZIEŃ!";
                }

                bool canPurchase = _publisherActions.CanPurchaseOffer(offer);
                Label fundsWarning = cardInstance.Q<Label>("offer-funds-warning");
                SetElementVisible(fundsWarning, !canPurchase);

                Button buyButton = cardInstance.Q<Button>("buy-license-button");
                if (buyButton != null)
                {
                    buyButton.SetEnabled(canPurchase);
                    buyButton.text = "KUP LICENCJĘ";
                    string capturedOfferId = offer.Id;
                    Action onBuyClicked = () => HandleBuyOfferClicked(capturedOfferId);
                    buyButton.clicked += onBuyClicked;
                    _offerBindings.Add(new OfferCardBinding(buyButton, onBuyClicked));
                }

                container.Add(cardInstance);
            }
        }

        private void RebuildPortfolioList()
        {
            UnbindPortfolioCards();
            _portfolioScroll.Clear();

            if (ownedGameCardTemplate == null)
            {
                Debug.LogError("[OfficeMonitorPresenter] OwnedGameCardTemplate reference is missing.", this);
                return;
            }

            IReadOnlyList<OwnedGameRuntime> ownedGames = _sessionState.OwnedGames;
            bool hasOwnedGames = ownedGames.Count > 0;
            SetElementVisible(_portfolioEmptyState, !hasOwnedGames);
            SetElementVisible(_portfolioScroll, hasOwnedGames);

            int fallbackSuggested = _database.BalanceConfig != null ? Math.Max(5, _database.BalanceConfig.DefaultGamePrice) : 20;

            for (int i = 0; i < ownedGames.Count; i++)
            {
                OwnedGameRuntime ownedGame = ownedGames[i];
                GameOfferSO offer = ownedGame.Offer;
                if (offer == null)
                {
                    continue;
                }

                TemplateContainer cardInstance = ownedGameCardTemplate.Instantiate();
                cardInstance.style.flexShrink = 0f;

                SetLabelText(cardInstance, "owned-title", offer.Title);
                SetLabelText(cardInstance, "owned-genre", $"{offer.DeveloperName} • {offer.Genre}");
                SetLabelText(cardInstance, "owned-rating-badge", $"Ocena graczy: {ownedGame.CurrentRating}%");
                SetLabelText(cardInstance, "owned-license-paid", FormatCurrency(ownedGame.LicenseCostPaid));
                SetLabelText(cardInstance, "owned-active-players", ownedGame.ActivePlayers.ToString(CultureInfo.InvariantCulture));

                Label netProfitLabel = cardInstance.Q<Label>("owned-net-profit-chip");
                if (netProfitLabel != null)
                {
                    int netProfit = ownedGame.NetProfit;
                    netProfitLabel.text = netProfit > 0
                        ? $"+{FormatCurrency(netProfit)}"
                        : FormatCurrency(netProfit);
                    netProfitLabel.EnableInClassList("portfolio-profit-positive", netProfit > 0);
                    netProfitLabel.EnableInClassList("portfolio-profit-negative", netProfit < 0);
                }

                BindCoverArtImage(cardInstance.Q<Image>("owned-cover-image"), offer.CoverArt);

                Label modeBadge = cardInstance.Q<Label>("owned-mode-badge");
                if (modeBadge != null)
                {
                    modeBadge.text = offer.IsMultiplayer ? "Multiplayer" : "Singleplayer";
                    modeBadge.EnableInClassList("mode-badge-multi", offer.IsMultiplayer);
                    modeBadge.EnableInClassList("mode-badge-single", !offer.IsMultiplayer);
                }

                string capturedOfferId = ownedGame.OfferId;
                string capturedTitle = offer.Title;
                int suggestedPrice = offer.SuggestedPrice > 0 ? offer.SuggestedPrice : fallbackSuggested;

                // Price slider ($5 - $60) + live audience reaction pill
                Label priceValueLabel = cardInstance.Q<Label>("price-slider-value");
                Label priceReactionLabel = cardInstance.Q<Label>("price-reaction-label");
                Slider priceSlider = cardInstance.Q<Slider>("price-slider");
                EventCallback<ChangeEvent<float>> onPriceChanged = null;

                if (priceValueLabel != null)
                {
                    priceValueLabel.text = FormatCurrency(ownedGame.CurrentPrice);
                }

                UpdatePriceReactionIndicator(priceReactionLabel, ownedGame.CurrentPrice, suggestedPrice);

                if (priceSlider != null)
                {
                    priceSlider.lowValue = PublisherActionsService.MinGamePrice;
                    priceSlider.highValue = PublisherActionsService.MaxGamePrice;
                    priceSlider.SetValueWithoutNotify(ownedGame.CurrentPrice);

                    onPriceChanged = evt =>
                    {
                        int roundedPrice = Mathf.RoundToInt(evt.newValue);
                        priceSlider.SetValueWithoutNotify(roundedPrice);
                        _publisherActions.SetGamePrice(capturedOfferId, roundedPrice);

                        OwnedGameRuntime updated = _sessionState.FindOwnedGame(capturedOfferId);
                        int appliedPrice = updated != null ? updated.CurrentPrice : roundedPrice;
                        if (priceValueLabel != null)
                        {
                            priceValueLabel.text = FormatCurrency(appliedPrice);
                        }

                        UpdatePriceReactionIndicator(priceReactionLabel, appliedPrice, suggestedPrice);
                        SetStatusMessage($"Cena gry „{capturedTitle}”: {FormatCurrency(appliedPrice)}.");
                    };
                    priceSlider.RegisterValueChangedCallback(onPriceChanged);
                }

                // Server budget slider ($0 - $2,000), shown strictly when isMultiplayer == true
                VisualElement serverBudgetGroup = cardInstance.Q<VisualElement>("server-budget-group");
                Label serverValueLabel = cardInstance.Q<Label>("server-slider-value");
                Slider serverSlider = cardInstance.Q<Slider>("server-slider");
                EventCallback<ChangeEvent<float>> onServerChanged = null;

                SetElementVisible(serverBudgetGroup, offer.IsMultiplayer);

                if (offer.IsMultiplayer)
                {
                    if (serverValueLabel != null)
                    {
                        serverValueLabel.text = FormatCurrency(ownedGame.ServerBudget);
                    }

                    if (serverSlider != null)
                    {
                        serverSlider.lowValue = PublisherActionsService.MinServerBudget;
                        serverSlider.highValue = PublisherActionsService.MaxServerBudget;
                        serverSlider.SetValueWithoutNotify(ownedGame.ServerBudget);

                        onServerChanged = evt =>
                        {
                            int snappedBudget = Mathf.RoundToInt(evt.newValue / ServerBudgetStep) * ServerBudgetStep;
                            serverSlider.SetValueWithoutNotify(snappedBudget);
                            _publisherActions.SetServerBudget(capturedOfferId, snappedBudget);

                            OwnedGameRuntime updated = _sessionState.FindOwnedGame(capturedOfferId);
                            int appliedBudget = updated != null ? updated.ServerBudget : snappedBudget;
                            if (serverValueLabel != null)
                            {
                                serverValueLabel.text = FormatCurrency(appliedBudget);
                            }

                            SetStatusMessage($"Budżet serwerów „{capturedTitle}”: {FormatCurrency(appliedBudget)}.");
                        };
                        serverSlider.RegisterValueChangedCallback(onServerChanged);
                    }
                }

                // Tactical Action 1: Kampania marketingowa (-$1,000)
                Button marketingBtn = cardInstance.Q<Button>("action-marketing-button");
                Action onMarketingClicked = null;
                if (marketingBtn != null)
                {
                    bool canMarket = !ownedGame.MarketingActiveThisShift &&
                                     _sessionState.CompanyCash >= PublisherActionsService.MarketingCampaignCost;
                    marketingBtn.SetEnabled(canMarket);
                    marketingBtn.text = ownedGame.MarketingActiveThisShift
                        ? "Kampania marketingowa ✓"
                        : "Kampania marketingowa (-$1,000)";

                    onMarketingClicked = () => HandleMarketingClicked(capturedOfferId);
                    marketingBtn.clicked += onMarketingClicked;
                }

                // Tactical Action 2: Patch i optymalizacja (-$800)
                Button patchBtn = cardInstance.Q<Button>("action-patch-button");
                Action onPatchClicked = null;
                if (patchBtn != null)
                {
                    bool canPatch = !ownedGame.IsPatched &&
                                    _sessionState.CompanyCash >= PublisherActionsService.PatchOptimizationCost;
                    patchBtn.SetEnabled(canPatch);
                    patchBtn.text = ownedGame.IsPatched
                        ? "Patch i optymalizacja ✓"
                        : "Patch i optymalizacja (-$800)";

                    onPatchClicked = () => HandlePatchClicked(capturedOfferId);
                    patchBtn.clicked += onPatchClicked;
                }

                // Tactical Action 3: Agresywne mikropłatności (toggle)
                Button mtxBtn = cardInstance.Q<Button>("action-mtx-toggle-button");
                Action onMtxClicked = null;
                if (mtxBtn != null)
                {
                    bool mtxOn = ownedGame.AggressiveMicrotransactionsEnabled;
                    mtxBtn.EnableInClassList("tactical-btn-mtx-active", mtxOn);
                    mtxBtn.text = mtxOn
                        ? "Agresywne mikropłatności (Aktywne)"
                        : "Agresywne mikropłatności";

                    onMtxClicked = () => HandleToggleMtxClicked(capturedOfferId);
                    mtxBtn.clicked += onMtxClicked;
                }

                _portfolioBindings.Add(new PortfolioCardBinding(
                    priceSlider,
                    onPriceChanged,
                    serverSlider,
                    onServerChanged,
                    marketingBtn,
                    onMarketingClicked,
                    patchBtn,
                    onPatchClicked,
                    mtxBtn,
                    onMtxClicked));

                _portfolioScroll.Add(cardInstance);
            }
        }

        private static void UpdatePriceReactionIndicator(Label reactionLabel, int currentPrice, int suggestedPrice)
        {
            if (reactionLabel == null)
            {
                return;
            }

            float ratio = (float)currentPrice / Math.Max(1, suggestedPrice);

            reactionLabel.RemoveFromClassList("price-reaction-fair");
            reactionLabel.RemoveFromClassList("price-reaction-expensive");
            reactionLabel.RemoveFromClassList("price-reaction-ripoff");

            if (ratio <= 1.15f)
            {
                reactionLabel.text = "Uczciwa cena";
                reactionLabel.AddToClassList("price-reaction-fair");
            }
            else if (ratio < 1.45f)
            {
                reactionLabel.text = "Trochę drogo...";
                reactionLabel.AddToClassList("price-reaction-expensive");
            }
            else
            {
                reactionLabel.text = "Zdzierstwo! Gracze są wściekli";
                reactionLabel.AddToClassList("price-reaction-ripoff");
            }
        }

        private static void BindCoverArtImage(Image imageElement, Sprite sprite)
        {
            if (imageElement == null)
            {
                return;
            }

            imageElement.sprite = sprite;
            imageElement.scaleMode = ScaleMode.ScaleAndCrop;
            imageElement.style.display = sprite != null ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void RefreshInboxSection()
        {
            UnbindInboxItems();
            if (_inboxListScroll == null)
            {
                return;
            }

            _inboxListScroll.Clear();

            if (_inboxReaderAvatar != null)
            {
                Sprite marekSprite = _database.MarekAvatar;
                SetElementVisible(_inboxReaderAvatar, marekSprite != null);
                if (marekSprite != null)
                {
                    _inboxReaderAvatar.style.backgroundImage = new StyleBackground(marekSprite);
                }
            }

            IReadOnlyList<InboxMessage> messages = _sessionState.InboxMessages;
            if (messages.Count == 0)
            {
                _selectedMessageId = null;
                if (_inboxReaderSubject != null)
                {
                    _inboxReaderSubject.text = "Brak wiadomości";
                }

                _inboxReaderContent?.Clear();
                if (_inboxReaderBody != null)
                {
                    SetElementVisible(_inboxReaderBody, true);
                    _inboxReaderBody.text = "Nowe raporty od Marka pojawią się tutaj automatycznie.";
                }

                return;
            }

            if (string.IsNullOrEmpty(_selectedMessageId) || _sessionState.FindInboxMessage(_selectedMessageId) == null)
            {
                _selectedMessageId = messages[0].MessageId;
                if (_activeTab == OfficeTab.Inbox)
                {
                    EnsureSelectedEmailMarkedRead();
                }
            }

            for (int i = 0; i < messages.Count; i++)
            {
                InboxMessage msg = messages[i];
                bool isSelected = string.Equals(msg.MessageId, _selectedMessageId, StringComparison.Ordinal);

                var card = new VisualElement();
                card.AddToClassList("inbox-item-card");
                if (!msg.IsRead)
                {
                    card.AddToClassList("inbox-item-unread");
                }

                if (isSelected)
                {
                    card.AddToClassList("inbox-item-selected");
                }

                var topRow = new VisualElement();
                topRow.AddToClassList("inbox-item-top-row");

                string shortTag = ResolveCategoryShortTag(msg.Category);
                var catPill = new Label(msg.IsRead ? shortTag : $"{shortTag} • NOWA");
                catPill.AddToClassList("inbox-item-tag-pill");
                topRow.Add(catPill);

                var senderLbl = new Label(ShortenSenderName(msg.SenderName));
                senderLbl.AddToClassList("inbox-item-sender");

                var subjectLbl = new Label(msg.Subject);
                subjectLbl.AddToClassList("inbox-item-subject");

                card.Add(topRow);
                card.Add(senderLbl);
                card.Add(subjectLbl);

                string capturedId = msg.MessageId;
                EventCallback<ClickEvent> onClick = _ => SelectEmailMessage(capturedId);
                card.RegisterCallback(onClick);
                _inboxBindings.Add(new InboxRowBinding(card, onClick));

                _inboxListScroll.Add(card);
            }

            RenderSelectedEmail();
        }

        private void SelectEmailMessage(string messageId)
        {
            _selectedMessageId = messageId;
            EnsureSelectedEmailMarkedRead();
            RefreshInboxSection();
            RefreshNavigationBadges();
        }

        private void EnsureSelectedEmailMarkedRead()
        {
            if (string.IsNullOrEmpty(_selectedMessageId))
            {
                return;
            }

            if (_inboxService != null)
            {
                _inboxService.MarkAsRead(_selectedMessageId);
            }
            else
            {
                InboxMessage found = _sessionState.FindInboxMessage(_selectedMessageId);
                if (found != null)
                {
                    found.IsRead = true;
                }
            }
        }

        private void RenderSelectedEmail()
        {
            InboxMessage msg = _sessionState.FindInboxMessage(_selectedMessageId);
            if (msg == null)
            {
                return;
            }

            if (_inboxReaderAvatar != null)
            {
                bool isDorota = msg.Category == EmailCategory.CommunityReport ||
                                (!string.IsNullOrEmpty(msg.SenderName) &&
                                 msg.SenderName.StartsWith("Dorota", StringComparison.OrdinalIgnoreCase));
                Sprite senderSprite = isDorota && _database.DorotaAvatar != null
                    ? _database.DorotaAvatar
                    : _database.MarekAvatar;
                SetElementVisible(_inboxReaderAvatar, senderSprite != null);
                if (senderSprite != null)
                {
                    _inboxReaderAvatar.style.backgroundImage = new StyleBackground(senderSprite);
                }
            }

            if (_inboxReaderCategory != null)
            {
                _inboxReaderCategory.RemoveFromClassList("inbox-cat-strategy");
                _inboxReaderCategory.RemoveFromClassList("inbox-cat-morning");
                _inboxReaderCategory.RemoveFromClassList("inbox-cat-analysis");
                _inboxReaderCategory.RemoveFromClassList("inbox-cat-alert");
                _inboxReaderCategory.RemoveFromClassList("inbox-cat-community");

                switch (msg.Category)
                {
                    case EmailCategory.WelcomeStrategy:
                        _inboxReaderCategory.text = "STRATEGIA";
                        _inboxReaderCategory.AddToClassList("inbox-cat-strategy");
                        break;
                    case EmailCategory.MarketNotice:
                        _inboxReaderCategory.text = "RAPORT PORANNY";
                        _inboxReaderCategory.AddToClassList("inbox-cat-morning");
                        break;
                    case EmailCategory.CompetitorAlert:
                        _inboxReaderCategory.text = "ALERT RYNKOWY";
                        _inboxReaderCategory.AddToClassList("inbox-cat-alert");
                        break;
                    case EmailCategory.CommunityReport:
                        _inboxReaderCategory.text = "SPOŁECZNOŚĆ";
                        _inboxReaderCategory.AddToClassList("inbox-cat-community");
                        break;
                    default:
                        _inboxReaderCategory.text = "ANALIZA GRY";
                        _inboxReaderCategory.AddToClassList("inbox-cat-analysis");
                        break;
                }
            }

            if (_inboxReaderDate != null)
            {
                _inboxReaderDate.text = $"Dzień {msg.DayNumber}";
            }

            if (_inboxReaderSubject != null)
            {
                _inboxReaderSubject.text = msg.Subject;
            }

            if (_inboxReaderSender != null)
            {
                _inboxReaderSender.text = $"Od: {msg.SenderName}";
            }

            if (_inboxReaderContent != null)
            {
                SetElementVisible(_inboxReaderBody, false);
                RenderFormattedEmailBody(_inboxReaderContent, msg.Body);
            }
            else if (_inboxReaderBody != null)
            {
                SetElementVisible(_inboxReaderBody, true);
                _inboxReaderBody.text = msg.Body;
            }
        }

        private static string ResolveCategoryShortTag(EmailCategory category)
        {
            return category switch
            {
                EmailCategory.WelcomeStrategy => "STRATEGIA",
                EmailCategory.MarketNotice => "RAPORT",
                EmailCategory.CompetitorAlert => "KONKURENCJA",
                EmailCategory.CommunityReport => "SPOŁECZNOŚĆ",
                _ => "ANALIZA GRY"
            };
        }

        private static string ShortenSenderName(string sender)
        {
            if (string.IsNullOrWhiteSpace(sender))
            {
                return "Marek Kowalski";
            }

            int dashIdx = sender.IndexOf(" — ", StringComparison.Ordinal);
            return dashIdx > 0 ? sender.Substring(0, dashIdx) : sender;
        }

        private static void RenderFormattedEmailBody(VisualElement container, string rawBody)
        {
            container.Clear();
            if (string.IsNullOrWhiteSpace(rawBody))
            {
                return;
            }

            string normalized = rawBody.Replace("\r\n", "\n");
            string[] blocks = normalized.Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries);

            for (int i = 0; i < blocks.Length; i++)
            {
                string block = blocks[i].Trim();
                if (string.IsNullOrEmpty(block))
                {
                    continue;
                }

                bool isWarning = block.StartsWith("UWAGA", StringComparison.OrdinalIgnoreCase) ||
                                 block.StartsWith("ALERT", StringComparison.OrdinalIgnoreCase);

                bool isRecommendation = !isWarning &&
                                        (block.IndexOf("•", StringComparison.Ordinal) >= 0 ||
                                         block.StartsWith("Rekomendacj", StringComparison.OrdinalIgnoreCase) ||
                                         block.StartsWith("Wskazówk", StringComparison.OrdinalIgnoreCase) ||
                                         block.StartsWith("Taktyk", StringComparison.OrdinalIgnoreCase));

                if (isWarning)
                {
                    var warnBox = new VisualElement();
                    warnBox.AddToClassList("inbox-warning-card");
                    var warnLbl = new Label(block);
                    warnLbl.AddToClassList("inbox-warning-label");
                    warnBox.Add(warnLbl);
                    container.Add(warnBox);
                }
                else if (isRecommendation)
                {
                    var recBox = new VisualElement();
                    recBox.AddToClassList("inbox-recommendation-card");
                    var recLbl = new Label(block);
                    recLbl.AddToClassList("inbox-recommendation-label");
                    recBox.Add(recLbl);
                    container.Add(recBox);
                }
                else
                {
                    var paraLbl = new Label(block);
                    paraLbl.AddToClassList("inbox-paragraph-label");
                    container.Add(paraLbl);
                }
            }
        }

        // ------------------------------------------------------------------ Action Handlers

        private void HandleBuyOfferClicked(string offerId)
        {
            LicensePurchaseResult result = _publisherActions.TryBuyGameLicense(offerId);
            if (result != LicensePurchaseResult.Success)
            {
                SetStatusMessage("Za mało środków w budżecie firmy.");
            }
        }

        private void HandleMarketingClicked(string offerId)
        {
            OwnedGameRuntime ownedGame = _sessionState.FindOwnedGame(offerId);
            if (ownedGame?.Offer == null)
            {
                return;
            }

            string gameTitle = ownedGame.Offer.Title;
            ShowOrExecuteConfirmation(new ConfirmModalRequest(
                categoryTag: "PROMOCJA GRY",
                title: $"Kampania marketingowa — „{gameTitle}”",
                costLabel: "-$1,000 (Budżet firmy)",
                description: "Zwiększa sprzedaż gry w bieżącej zmianie (szczególnie skuteczne podczas wyprzedaży).",
                tone: ConfirmModalTone.Office,
                onConfirmed: () =>
                {
                    GameActionResult result = _publisherActions.TryRunMarketingCampaign(offerId);
                    if (result == GameActionResult.InsufficientFunds)
                    {
                        SetStatusMessage("Za mało środków na kampanię marketingową ($1,000).");
                    }
                }));
        }

        private void HandlePatchClicked(string offerId)
        {
            OwnedGameRuntime ownedGame = _sessionState.FindOwnedGame(offerId);
            if (ownedGame?.Offer == null)
            {
                return;
            }

            string gameTitle = ownedGame.Offer.Title;
            ShowOrExecuteConfirmation(new ConfirmModalRequest(
                categoryTag: "AKTUALIZACJA",
                title: $"Patch i optymalizacja — „{gameTitle}”",
                costLabel: "-$800 (Budżet firmy)",
                description: "Podnosi ocenę graczy (+8%) i na stałe zmniejsza obciążenie serwerów o 30%.",
                tone: ConfirmModalTone.Office,
                onConfirmed: () =>
                {
                    GameActionResult result = _publisherActions.TryApplyPatchOptimization(offerId);
                    if (result == GameActionResult.InsufficientFunds)
                    {
                        SetStatusMessage("Za mało środków na patch i optymalizację ($800).");
                    }
                }));
        }

        private void HandleToggleMtxClicked(string offerId)
        {
            OwnedGameRuntime ownedGame = _sessionState.FindOwnedGame(offerId);
            if (ownedGame?.Offer == null)
            {
                return;
            }

            string gameTitle = ownedGame.Offer.Title;
            bool willEnable = !ownedGame.AggressiveMicrotransactionsEnabled;

            if (willEnable)
            {
                ShowOrExecuteConfirmation(new ConfirmModalRequest(
                    categoryTag: "MONETYZACJA",
                    title: $"Agresywne mikropłatności — „{gameTitle}”",
                    costLabel: ownedGame.HasGrantedMtxLaunchBonus ? "Ponowne włączenie" : "Premia +$950 i wyższy przychód",
                    description: "Zwiększa przychód z gry, ale mocno obniża oceny graczy i reputację wydawnictwa.",
                    tone: ConfirmModalTone.Warning,
                    onConfirmed: () => _publisherActions.ToggleAggressiveMicrotransactions(offerId)));
            }
            else
            {
                _publisherActions.ToggleAggressiveMicrotransactions(offerId);
            }
        }

        private void ShowOrExecuteConfirmation(ConfirmModalRequest request)
        {
            if (_confirmModal == null)
            {
                ServiceLocator.TryGet(out _confirmModal);
            }

            if (_confirmModal != null)
            {
                _confirmModal.Show(request);
            }
            else
            {
                request.OnConfirmed?.Invoke();
            }
        }

        private void HandleGameLicensePurchased(GameLicensePurchasedEvent purchased)
        {
            RefreshAll();

            string summary = $"Kupiono licencję „{purchased.GameTitle}” (-{FormatCurrency(purchased.LicenseCost)}).";
            SetStatusMessage(summary);
            Debug.Log($"[OfficeMonitorPresenter] {summary}", this);
        }

        private void HandleGameActionExecuted(GameActionExecutedEvent actionEvt)
        {
            RefreshAll();

            switch (actionEvt.ActionType)
            {
                case GameTacticalActionType.MarketingCampaign:
                    SetStatusMessage($"Uruchomiono kampanię marketingową: „{actionEvt.GameTitle}” (-$1,000).");
                    break;
                case GameTacticalActionType.PatchOptimization:
                    SetStatusMessage($"Wdrożono patch i optymalizację: „{actionEvt.GameTitle}” (-$800).");
                    break;
                case GameTacticalActionType.ToggleAggressiveMicrotransactions:
                    SetStatusMessage(actionEvt.IsToggleEnabled
                        ? $"Włączono agresywne mikropłatności w „{actionEvt.GameTitle}”."
                        : $"Wyłączono agresywne mikropłatności w „{actionEvt.GameTitle}”.");
                    break;
            }
        }

        private void HandleInboxMessageAdded(InboxMessageAddedEvent inboxEvt)
        {
            _selectedMessageId = inboxEvt.MessageId;
            RefreshNavigationBadges();
            RefreshInboxSection();
        }

        private void HandleCompetitorPoachedOffer(CompetitorPoachedOfferEvent poached)
        {
            SetStatusMessage($"Konkurencja ({poached.RivalCorporationName}) przejęła grę „{poached.GameTitle}”!");
        }

        private void HandleSessionStateChanged(SessionStateChangedEvent stateChanged)
        {
            RefreshAll();
        }

        private void HandleMilestoneAdvanced(MilestoneAdvancedEvent evt)
        {
            SetStatusMessage(string.Empty);
        }

        private void HandleSessionRestarted(SessionRestartedEvent restarted)
        {
            _selectedMessageId = null;
            SwitchTab(OfficeTab.Market);
            RefreshAll();
            SetStatusMessage(string.Empty);
        }

        private void HandlePhaseChanged(PhaseChangedEvent phaseChanged)
        {
            UpdateMonitorVisibility(phaseChanged.Current);
            if (phaseChanged.Current == GamePhase.Office)
            {
                if (phaseChanged.Previous != GamePhase.Office)
                {
                    SetStatusMessage(string.Empty);
                }

                RefreshAll();
            }
        }

        private void HandleEndShiftClicked()
        {
            if (_stateMachine != null && _stateMachine.CurrentPhase != GamePhase.Office)
            {
                return;
            }

            if (_marketSimulator == null)
            {
                Debug.LogError("[OfficeMonitorPresenter] MarketSimulator is not initialized on GameBootstrap.", this);
                SetStatusMessage("Błąd symulacji rynku.");
                return;
            }

            DailySimulationReport report = _marketSimulator.SimulateCurrentDay();

            Debug.Log(
                $"[OfficeMonitorPresenter] Zakończono zmianę | Dzień {report.DayNumber}/{report.TotalDays} | " +
                $"Sprzedane kopie: {report.TotalUnitsSold} | Wynik dnia: {report.CompanyNetChange} | " +
                $"Budżet firmy: {FormatCurrency(report.NewCompanyCash)}.",
                this);

            if (_chapterEvaluation != null && _chapterEvaluation.CheckAndTriggerBankruptcy())
            {
                SetStatusMessage("Bankructwo wydawnictwa!");
                return;
            }

            if (_stateMachine != null &&
                (_stateMachine.CurrentPhase == GamePhase.GameOver || _stateMachine.CurrentPhase == GamePhase.Victory))
            {
                return;
            }

            if (_hasReportUi && _stateMachine != null)
            {
                SetStatusMessage($"Podsumowanie Dnia {report.DayNumber} / {report.TotalDays}.");
                _stateMachine.TransitionTo(GamePhase.DayReport);
            }
            else
            {
                SetStatusMessage($"Budżet firmy: {FormatCurrency(report.NewCompanyCash)}.");
            }
        }

        private void UpdateMonitorVisibility(GamePhase phase)
        {
            bool showOfficeMonitor = phase == GamePhase.Office;
            DisplayStyle targetDisplay = showOfficeMonitor ? DisplayStyle.Flex : DisplayStyle.None;

            if (_documentRoot != null)
            {
                _documentRoot.style.display = targetDisplay;
            }

            if (_overlayRoot != null)
            {
                _overlayRoot.style.display = targetDisplay;
            }

            if (_monitorFrame != null)
            {
                _monitorFrame.style.display = targetDisplay;
                _monitorFrame.SetEnabled(showOfficeMonitor);
            }
        }

        private void UnbindOfferCards()
        {
            for (int i = 0; i < _offerBindings.Count; i++)
            {
                OfferCardBinding binding = _offerBindings[i];
                if (binding.BuyButton != null && binding.ClickHandler != null)
                {
                    binding.BuyButton.clicked -= binding.ClickHandler;
                }
            }

            _offerBindings.Clear();
        }

        private void UnbindPortfolioCards()
        {
            for (int i = 0; i < _portfolioBindings.Count; i++)
            {
                PortfolioCardBinding binding = _portfolioBindings[i];
                if (binding.PriceSlider != null && binding.PriceHandler != null)
                {
                    binding.PriceSlider.UnregisterValueChangedCallback(binding.PriceHandler);
                }

                if (binding.ServerSlider != null && binding.ServerHandler != null)
                {
                    binding.ServerSlider.UnregisterValueChangedCallback(binding.ServerHandler);
                }

                if (binding.MarketingButton != null && binding.MarketingHandler != null)
                {
                    binding.MarketingButton.clicked -= binding.MarketingHandler;
                }

                if (binding.PatchButton != null && binding.PatchHandler != null)
                {
                    binding.PatchButton.clicked -= binding.PatchHandler;
                }

                if (binding.MtxButton != null && binding.MtxHandler != null)
                {
                    binding.MtxButton.clicked -= binding.MtxHandler;
                }
            }

            _portfolioBindings.Clear();
        }

        private void UnbindInboxItems()
        {
            for (int i = 0; i < _inboxBindings.Count; i++)
            {
                InboxRowBinding binding = _inboxBindings[i];
                if (binding.Element != null && binding.ClickCallback != null)
                {
                    binding.Element.UnregisterCallback(binding.ClickCallback);
                }
            }

            _inboxBindings.Clear();
        }

        private void SetStatusMessage(string message)
        {
            if (_statusMessageLabel != null)
            {
                _statusMessageLabel.text = message;
            }
        }

        private static void ConfigureScrollView(ScrollView scrollView)
        {
            if (scrollView == null)
            {
                return;
            }

            scrollView.mode = ScrollViewMode.Vertical;
            scrollView.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scrollView.verticalScrollerVisibility = ScrollerVisibility.Auto;
        }

        private static void SetLabelText(VisualElement parent, string labelName, string text)
        {
            Label label = parent.Q<Label>(labelName);
            if (label != null)
            {
                label.text = text;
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

        private readonly struct OfferCardBinding
        {
            public readonly Button BuyButton;
            public readonly Action ClickHandler;

            public OfferCardBinding(Button buyButton, Action clickHandler)
            {
                BuyButton = buyButton;
                ClickHandler = clickHandler;
            }
        }

        private readonly struct PortfolioCardBinding
        {
            public readonly Slider PriceSlider;
            public readonly EventCallback<ChangeEvent<float>> PriceHandler;
            public readonly Slider ServerSlider;
            public readonly EventCallback<ChangeEvent<float>> ServerHandler;
            public readonly Button MarketingButton;
            public readonly Action MarketingHandler;
            public readonly Button PatchButton;
            public readonly Action PatchHandler;
            public readonly Button MtxButton;
            public readonly Action MtxHandler;

            public PortfolioCardBinding(
                Slider priceSlider,
                EventCallback<ChangeEvent<float>> priceHandler,
                Slider serverSlider,
                EventCallback<ChangeEvent<float>> serverHandler,
                Button marketingButton,
                Action marketingHandler,
                Button patchButton,
                Action patchHandler,
                Button mtxButton,
                Action mtxHandler)
            {
                PriceSlider = priceSlider;
                PriceHandler = priceHandler;
                ServerSlider = serverSlider;
                ServerHandler = serverHandler;
                MarketingButton = marketingButton;
                MarketingHandler = marketingHandler;
                PatchButton = patchButton;
                PatchHandler = patchHandler;
                MtxButton = mtxButton;
                MtxHandler = mtxHandler;
            }
        }

        private readonly struct InboxRowBinding
        {
            public readonly VisualElement Element;
            public readonly EventCallback<ClickEvent> ClickCallback;

            public InboxRowBinding(VisualElement element, EventCallback<ClickEvent> clickCallback)
            {
                Element = element;
                ClickCallback = clickCallback;
            }
        }
    }
}
