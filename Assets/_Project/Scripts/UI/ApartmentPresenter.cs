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
    /// UI Toolkit presenter for the Evening Smartphone UI (<c>DomOS Mobile</c> — <c>ApartmentView.uxml</c>):
    /// 1) Strictly centered smartphone on the apartment desk,
    /// 2) Real <see cref="AudioClip.length"/> voice message duration (<c>0:05</c>) + live playback equalizer bars,
    /// 3) Chat-gated <c>Zaplanuj wieczór →</c> button opening 3 wide vertical activity cards that immediately execute &amp; end the night.
    /// </summary>
    public sealed class ApartmentPresenter : MonoBehaviour
    {
        private enum PhoneTab
        {
            Chat = 0,
            Rent = 1,
            Shop = 2,
            Souvenirs = 3
        }

        private const string HiddenClassName = "hidden";
        private const string ActiveTabClassName = "phone-tab-active";

        private static readonly float[] DefaultWaveHeights =
        {
            6f, 14f, 18f, 10f, 22f, 14f, 6f, 18f, 22f, 10f, 14f, 6f
        };

        [SerializeField] private UIDocument uiDocument;
        [SerializeField] private Sprite fallbackKittenPhoto;
        [SerializeField] private Sprite eveningCoffeeSprite;
        [SerializeField] private Sprite eveningWorkSprite;
        [SerializeField] private Sprite eveningRestSprite;

        private readonly List<ShopButtonBinding> _shopBindings = new List<ShopButtonBinding>();
        private readonly List<VisualElement> _voiceWaveBars = new List<VisualElement>();

        private EventBus _eventBus;
        private GameSessionState _sessionState;
        private GameDatabaseSO _database;
        private EveningService _eveningService;
        private GameStateMachine _stateMachine;
        private ConfirmModalPresenter _confirmModal;

        private VisualElement _documentRoot;
        private VisualElement _overlayRoot;
        private VisualElement _phoneBezel;

        private Label _phoneDayLabel;
        private Label _personalCashLabel;
        private Label _affinityCaptionLabel;
        private Label _affinityValueLabel;
        private VisualElement _affinityBarFill;
        private Label _affinityMoodLabel;

        private Button _tabChatButton;
        private Button _tabRentButton;
        private Button _tabShopButton;
        private Button _tabSouvenirsButton;

        private VisualElement _sectionChat;
        private VisualElement _sectionRent;
        private VisualElement _sectionShop;
        private VisualElement _sectionSouvenirs;

        // Chat & Editable Nickname elements
        private VisualElement _chatAvatar;
        private VisualElement _chatNameDisplayRow;
        private Label _chatHeaderTitle;
        private Button _chatEditNameButton;
        private VisualElement _chatNameEditRow;
        private TextField _chatNameInput;
        private Button _chatSaveNameButton;
        private Button _chatCancelNameButton;
        private Label _chatHeaderSubtitle;
        private Label _chatStatusPill;
        private ScrollView _chatScroll;
        private VisualElement _chatJessicaBubble;
        private Label _chatJessicaSenderLabel;
        private Label _chatJessicaMessageLabel;

        // Voice & Photo attachment cards
        private VisualElement _chatVoiceCard;
        private Button _chatVoicePlayButton;
        private VisualElement _chatVoiceWaveform;
        private Label _chatVoiceDurationLabel;
        private Label _chatVoiceTranscriptLabel;
        private VisualElement _chatPhotoCard;
        private VisualElement _chatPhotoImage;
        private Label _chatPhotoCaptionLabel;

        private VisualElement _chatPlayerBubble;
        private Label _chatPlayerReplyLabel;
        private VisualElement _chatFollowupBubble;
        private Label _chatFollowupSenderLabel;
        private Label _chatFollowupMessageLabel;
        private Label _chatDeltaPill;
        private VisualElement _chatChoicesContainer;
        private Button _chatChoice0Button;
        private Button _chatChoice1Button;
        private Label _chatAnsweredNote;

        // Rent elements
        private Label _rentStatusBadge;
        private Label _rentPersonalCashLabel;
        private Label _rentSalaryLabel;
        private Label _rentCurrentDueLabel;
        private VisualElement _rentArrearsRow;
        private Label _rentArrearsLabel;
        private VisualElement _rentPaidRow;
        private Label _rentPaidTodayLabel;
        private Label _rentTotalOwedLabel;
        private Label _rentInfoLabel;
        private Button _payRentButton;
        private Label _rentInsufficientWarning;

        // Shop & Souvenirs elements
        private Label _shopOwnedBadge;
        private ScrollView _shopItemsScroll;
        private Label _souvenirsOwnedBadge;
        private ScrollView _souvenirsItemsScroll;

        // Day 1 Evening Tutorial (Preserved for Step 9B)
        private VisualElement _phoneTutorialCard;
        private Label _phoneTutorialStepBadge;
        private Label _phoneTutorialTitleLabel;
        private Label _phoneTutorialBodyLabel;
        private Button _phoneTutorialNextButton;
        private Button _phoneTutorialSkipButton;

        // Clean Footer & 3-Card Evening Planner Overlay
        private Label _feedbackLabel;
        private Label _eveningLockedHintLabel;
        private Button _openEveningPlannerButton;

        private VisualElement _eveningPlannerOverlay;
        private Button _eveningPlannerCloseButton;
        private Button _plannerCardCoffee;
        private Label _plannerCoffeeTitle;
        private Label _plannerCoffeeSubtitle;
        private Button _plannerCardOverwork;
        private Label _plannerOverworkTitle;
        private Label _plannerOverworkSubtitle;
        private Button _plannerCardRest;
        private Label _plannerRestTitle;
        private Label _plannerRestSubtitle;

        // Fullscreen Before-Sleep Scene Overlay
        private VisualElement _eveningSceneOverlay;
        private Image _eveningSceneBgImage;
        private Label _eveningSceneHeaderLabel;
        private Label _eveningSceneCaptionLabel;
        private VisualElement _eveningSceneSouvenirBox;
        private Label _eveningSceneSouvenirLabel;
        private Button _eveningSceneFinishButton;

        private PhoneTab _activeTab = PhoneTab.Chat;
        private int _phoneTutorialStepIndex;
        private bool _isEditingContactName;
        private bool _isEveningPlannerOpen;
        private bool _isEveningSceneOpen;
        private string _tonightSouvenirName;
        private bool _voicePlayedTonight;
        private bool _wasVoicePlayingLastFrame;
        private float _cachedVoiceClipDurationSeconds = 5f;
        private bool _isBound;
        private bool _pendingBind;

        public void Initialize(
            EventBus eventBus,
            GameSessionState sessionState,
            GameDatabaseSO database,
            EveningService eveningService,
            GameStateMachine stateMachine,
            ConfirmModalPresenter confirmModal = null)
        {
            Unbind();

            _eventBus = eventBus;
            _sessionState = sessionState;
            _database = database;
            _eveningService = eveningService;
            _stateMachine = stateMachine;
            _confirmModal = confirmModal;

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

            if (!_isBound)
            {
                return;
            }

            TickVoicePlaybackUi();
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
                _eveningService == null ||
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

            _overlayRoot = root.Q<VisualElement>("apartment-overlay-root");
            _phoneBezel = root.Q<VisualElement>("phone-bezel");

            _phoneDayLabel = root.Q<Label>("phone-day-label");
            _personalCashLabel = root.Q<Label>("phone-personal-cash-label");
            _affinityCaptionLabel = root.Q<Label>("phone-affinity-caption-label");
            _affinityValueLabel = root.Q<Label>("phone-affinity-value-label");
            _affinityBarFill = root.Q<VisualElement>("phone-affinity-bar-fill");
            _affinityMoodLabel = root.Q<Label>("phone-affinity-mood-label");

            _tabChatButton = root.Q<Button>("tab-chat-button");
            _tabRentButton = root.Q<Button>("tab-rent-button");
            _tabShopButton = root.Q<Button>("tab-shop-button");
            _tabSouvenirsButton = root.Q<Button>("tab-souvenirs-button");

            _sectionChat = root.Q<VisualElement>("section-chat");
            _sectionRent = root.Q<VisualElement>("section-rent");
            _sectionShop = root.Q<VisualElement>("section-shop");
            _sectionSouvenirs = root.Q<VisualElement>("section-souvenirs");

            _chatAvatar = root.Q<VisualElement>("chat-avatar");
            _chatNameDisplayRow = root.Q<VisualElement>("chat-name-display-row");
            _chatHeaderTitle = root.Q<Label>("chat-header-title");
            _chatEditNameButton = root.Q<Button>("chat-edit-name-button");
            _chatNameEditRow = root.Q<VisualElement>("chat-name-edit-row");
            _chatNameInput = root.Q<TextField>("chat-name-input");
            _chatSaveNameButton = root.Q<Button>("chat-save-name-button");
            _chatCancelNameButton = root.Q<Button>("chat-cancel-name-button");
            _chatHeaderSubtitle = root.Q<Label>("chat-header-subtitle");
            _chatStatusPill = root.Q<Label>("chat-status-pill");
            _chatScroll = root.Q<ScrollView>("chat-messages-scroll");
            _chatJessicaBubble = root.Q<VisualElement>("chat-jessica-bubble");
            _chatJessicaSenderLabel = root.Q<Label>("chat-jessica-sender-label");
            _chatJessicaMessageLabel = root.Q<Label>("chat-jessica-message-label");

            _chatVoiceCard = root.Q<VisualElement>("chat-voice-card");
            _chatVoicePlayButton = root.Q<Button>("chat-voice-play-button");
            _chatVoiceWaveform = root.Q<VisualElement>("chat-voice-waveform");
            _chatVoiceDurationLabel = root.Q<Label>("chat-voice-duration-label");
            _chatVoiceTranscriptLabel = root.Q<Label>("chat-voice-transcript-label");
            _chatPhotoCard = root.Q<VisualElement>("chat-photo-card");
            _chatPhotoImage = root.Q<VisualElement>("chat-photo-image");
            _chatPhotoCaptionLabel = root.Q<Label>("chat-photo-caption-label");

            _voiceWaveBars.Clear();
            if (_chatVoiceWaveform != null)
            {
                _chatVoiceWaveform.Query<VisualElement>(className: "wave-bar").ToList(_voiceWaveBars);
            }

            _chatPlayerBubble = root.Q<VisualElement>("chat-player-bubble");
            _chatPlayerReplyLabel = root.Q<Label>("chat-player-reply-label");
            _chatFollowupBubble = root.Q<VisualElement>("chat-followup-bubble");
            _chatFollowupSenderLabel = root.Q<Label>("chat-followup-sender-label");
            _chatFollowupMessageLabel = root.Q<Label>("chat-followup-message-label");
            _chatDeltaPill = root.Q<Label>("chat-delta-pill");
            _chatChoicesContainer = root.Q<VisualElement>("chat-choices-container");
            _chatChoice0Button = root.Q<Button>("chat-choice-0-button");
            _chatChoice1Button = root.Q<Button>("chat-choice-1-button");
            _chatAnsweredNote = root.Q<Label>("chat-answered-note");

            _rentStatusBadge = root.Q<Label>("rent-status-badge");
            _rentPersonalCashLabel = root.Q<Label>("rent-personal-cash-label");
            _rentSalaryLabel = root.Q<Label>("rent-salary-label");
            _rentCurrentDueLabel = root.Q<Label>("rent-current-due-label");
            _rentArrearsRow = root.Q<VisualElement>("rent-arrears-row");
            _rentArrearsLabel = root.Q<Label>("rent-arrears-label");
            _rentPaidRow = root.Q<VisualElement>("rent-paid-row");
            _rentPaidTodayLabel = root.Q<Label>("rent-paid-today-label");
            _rentTotalOwedLabel = root.Q<Label>("rent-total-owed-label");
            _rentInfoLabel = root.Q<Label>("rent-info-label");
            _payRentButton = root.Q<Button>("pay-rent-button");
            _rentInsufficientWarning = root.Q<Label>("rent-insufficient-warning");

            _shopOwnedBadge = root.Q<Label>("shop-owned-badge");
            _shopItemsScroll = root.Q<ScrollView>("shop-items-scroll");
            _souvenirsOwnedBadge = root.Q<Label>("souvenirs-owned-badge");
            _souvenirsItemsScroll = root.Q<ScrollView>("souvenirs-items-scroll");

            _phoneTutorialCard = root.Q<VisualElement>("phone-tutorial-card");
            _phoneTutorialStepBadge = root.Q<Label>("phone-tutorial-step-badge");
            _phoneTutorialTitleLabel = root.Q<Label>("phone-tutorial-title-label");
            _phoneTutorialBodyLabel = root.Q<Label>("phone-tutorial-body-label");
            _phoneTutorialNextButton = root.Q<Button>("phone-tutorial-next-button");
            _phoneTutorialSkipButton = root.Q<Button>("phone-tutorial-skip-button");

            _feedbackLabel = root.Q<Label>("phone-feedback-label");
            _eveningLockedHintLabel = root.Q<Label>("evening-locked-hint-label");
            _openEveningPlannerButton = root.Q<Button>("open-evening-planner-button");

            _eveningPlannerOverlay = root.Q<VisualElement>("evening-planner-overlay");
            _eveningPlannerCloseButton = root.Q<Button>("evening-planner-close-button");
            _plannerCardCoffee = root.Q<Button>("planner-card-coffee");
            _plannerCoffeeTitle = root.Q<Label>("planner-coffee-title");
            _plannerCoffeeSubtitle = root.Q<Label>("planner-coffee-subtitle");
            _plannerCardOverwork = root.Q<Button>("planner-card-overwork");
            _plannerOverworkTitle = root.Q<Label>("planner-overwork-title");
            _plannerOverworkSubtitle = root.Q<Label>("planner-overwork-subtitle");
            _plannerCardRest = root.Q<Button>("planner-card-rest");
            _plannerRestTitle = root.Q<Label>("planner-rest-title");
            _plannerRestSubtitle = root.Q<Label>("planner-rest-subtitle");

            _eveningSceneOverlay = root.Q<VisualElement>("evening-scene-overlay");
            _eveningSceneBgImage = root.Q<Image>("evening-scene-bg-image");
            _eveningSceneHeaderLabel = root.Q<Label>("evening-scene-header-label");
            _eveningSceneCaptionLabel = root.Q<Label>("evening-scene-caption-label");
            _eveningSceneSouvenirBox = root.Q<VisualElement>("evening-scene-souvenir-box");
            _eveningSceneSouvenirLabel = root.Q<Label>("evening-scene-souvenir-label");
            _eveningSceneFinishButton = root.Q<Button>("evening-scene-finish-button");

            if (_overlayRoot == null ||
                _phoneBezel == null ||
                _tabChatButton == null ||
                _tabRentButton == null ||
                _tabShopButton == null ||
                _sectionChat == null ||
                _sectionRent == null ||
                _sectionShop == null ||
                _openEveningPlannerButton == null)
            {
                Debug.LogError("[ApartmentPresenter] Required UXML elements are missing in ApartmentView.uxml.", this);
                return;
            }

            _overlayRoot.pickingMode = PickingMode.Ignore;
            _phoneBezel.pickingMode = PickingMode.Position;

            ConfigureScrollView(_chatScroll);
            ConfigureScrollView(_shopItemsScroll);
            ConfigureScrollView(_souvenirsItemsScroll);

            _tabChatButton.clicked += HandleTabChatClicked;
            _tabRentButton.clicked += HandleTabRentClicked;
            _tabShopButton.clicked += HandleTabShopClicked;
            if (_tabSouvenirsButton != null)
            {
                _tabSouvenirsButton.clicked += HandleTabSouvenirsClicked;
            }

            if (_chatEditNameButton != null)
            {
                _chatEditNameButton.clicked += HandleStartEditContactName;
            }

            if (_chatSaveNameButton != null)
            {
                _chatSaveNameButton.clicked += HandleSaveContactName;
            }

            if (_chatCancelNameButton != null)
            {
                _chatCancelNameButton.clicked += HandleCancelEditContactName;
            }

            if (_chatNameInput != null)
            {
                _chatNameInput.RegisterCallback<KeyDownEvent>(HandleContactNameInputKeyDown);
            }

            if (_chatVoicePlayButton != null)
            {
                _chatVoicePlayButton.clicked += HandlePlayVoiceClicked;
            }

            if (_chatChoice0Button != null)
            {
                _chatChoice0Button.clicked += HandleChoice0Clicked;
            }

            if (_chatChoice1Button != null)
            {
                _chatChoice1Button.clicked += HandleChoice1Clicked;
            }

            if (_payRentButton != null)
            {
                _payRentButton.clicked += HandlePayRentClicked;
            }

            if (_phoneTutorialNextButton != null)
            {
                _phoneTutorialNextButton.clicked += HandleTutorialNextClicked;
            }

            if (_phoneTutorialSkipButton != null)
            {
                _phoneTutorialSkipButton.clicked += HandleTutorialSkipClicked;
            }

            _openEveningPlannerButton.clicked += HandleOpenEveningPlannerClicked;

            if (_eveningPlannerCloseButton != null)
            {
                _eveningPlannerCloseButton.clicked += HandleCloseEveningPlannerClicked;
            }

            if (_eveningPlannerOverlay != null)
            {
                _eveningPlannerOverlay.RegisterCallback<PointerDownEvent>(HandlePlannerBackdropPointerDown);
            }

            if (_plannerCardCoffee != null)
            {
                _plannerCardCoffee.clicked += HandlePlannerCoffeeSelected;
            }

            if (_plannerCardOverwork != null)
            {
                _plannerCardOverwork.clicked += HandlePlannerOverworkSelected;
            }

            if (_plannerCardRest != null)
            {
                _plannerCardRest.clicked += HandlePlannerRestSelected;
            }

            if (_eveningSceneFinishButton != null)
            {
                _eveningSceneFinishButton.clicked += HandleEveningSceneFinishClicked;
            }

            _eventBus.Subscribe<PhaseChangedEvent>(HandlePhaseChanged);
            _eventBus.Subscribe<SessionStateChangedEvent>(HandleSessionStateChanged);
            _eventBus.Subscribe<SessionRestartedEvent>(HandleSessionRestarted);
            _eventBus.Subscribe<JessicaDialogueAnsweredEvent>(HandleDialogueAnswered);
            _eventBus.Subscribe<EveningActivityExecutedEvent>(HandleEveningActivityExecuted);
            _eventBus.Subscribe<RentPaidEvent>(HandleRentPaid);
            _eventBus.Subscribe<DecorationPurchasedEvent>(HandleDecorationPurchased);

            _isBound = true;

            SetEveningPlannerVisible(false);
            SetEveningSceneVisible(false);
            SwitchTab(PhoneTab.Chat);
            RefreshAll();
            UpdateVisibility(_stateMachine.CurrentPhase);
        }

        private void Unbind()
        {
            _pendingBind = false;
            UnbindShopButtons();

            if (!_isBound)
            {
                return;
            }

            if (_tabChatButton != null)
            {
                _tabChatButton.clicked -= HandleTabChatClicked;
            }

            if (_tabRentButton != null)
            {
                _tabRentButton.clicked -= HandleTabRentClicked;
            }

            if (_tabShopButton != null)
            {
                _tabShopButton.clicked -= HandleTabShopClicked;
            }

            if (_tabSouvenirsButton != null)
            {
                _tabSouvenirsButton.clicked -= HandleTabSouvenirsClicked;
            }

            if (_chatEditNameButton != null)
            {
                _chatEditNameButton.clicked -= HandleStartEditContactName;
            }

            if (_chatSaveNameButton != null)
            {
                _chatSaveNameButton.clicked -= HandleSaveContactName;
            }

            if (_chatCancelNameButton != null)
            {
                _chatCancelNameButton.clicked -= HandleCancelEditContactName;
            }

            if (_chatNameInput != null)
            {
                _chatNameInput.UnregisterCallback<KeyDownEvent>(HandleContactNameInputKeyDown);
            }

            if (_chatVoicePlayButton != null)
            {
                _chatVoicePlayButton.clicked -= HandlePlayVoiceClicked;
            }

            if (_chatChoice0Button != null)
            {
                _chatChoice0Button.clicked -= HandleChoice0Clicked;
            }

            if (_chatChoice1Button != null)
            {
                _chatChoice1Button.clicked -= HandleChoice1Clicked;
            }

            if (_payRentButton != null)
            {
                _payRentButton.clicked -= HandlePayRentClicked;
            }

            if (_phoneTutorialNextButton != null)
            {
                _phoneTutorialNextButton.clicked -= HandleTutorialNextClicked;
            }

            if (_phoneTutorialSkipButton != null)
            {
                _phoneTutorialSkipButton.clicked -= HandleTutorialSkipClicked;
            }

            if (_openEveningPlannerButton != null)
            {
                _openEveningPlannerButton.clicked -= HandleOpenEveningPlannerClicked;
            }

            if (_eveningPlannerCloseButton != null)
            {
                _eveningPlannerCloseButton.clicked -= HandleCloseEveningPlannerClicked;
            }

            if (_eveningPlannerOverlay != null)
            {
                _eveningPlannerOverlay.UnregisterCallback<PointerDownEvent>(HandlePlannerBackdropPointerDown);
            }

            if (_plannerCardCoffee != null)
            {
                _plannerCardCoffee.clicked -= HandlePlannerCoffeeSelected;
            }

            if (_plannerCardOverwork != null)
            {
                _plannerCardOverwork.clicked -= HandlePlannerOverworkSelected;
            }

            if (_plannerCardRest != null)
            {
                _plannerCardRest.clicked -= HandlePlannerRestSelected;
            }

            if (_eveningSceneFinishButton != null)
            {
                _eveningSceneFinishButton.clicked -= HandleEveningSceneFinishClicked;
            }

            if (_eventBus != null)
            {
                _eventBus.Unsubscribe<PhaseChangedEvent>(HandlePhaseChanged);
                _eventBus.Unsubscribe<SessionStateChangedEvent>(HandleSessionStateChanged);
                _eventBus.Unsubscribe<SessionRestartedEvent>(HandleSessionRestarted);
                _eventBus.Unsubscribe<JessicaDialogueAnsweredEvent>(HandleDialogueAnswered);
                _eventBus.Unsubscribe<EveningActivityExecutedEvent>(HandleEveningActivityExecuted);
                _eventBus.Unsubscribe<RentPaidEvent>(HandleRentPaid);
                _eventBus.Unsubscribe<DecorationPurchasedEvent>(HandleDecorationPurchased);
            }

            _voiceWaveBars.Clear();
            _documentRoot = null;
            _overlayRoot = null;
            _phoneBezel = null;
            _isBound = false;
        }

        // ------------------------------------------------------------------ Tab & Nickname Handlers

        private void HandleTabChatClicked() => SwitchTab(PhoneTab.Chat);
        private void HandleTabRentClicked() => SwitchTab(PhoneTab.Rent);
        private void HandleTabShopClicked() => SwitchTab(PhoneTab.Shop);
        private void HandleTabSouvenirsClicked() => SwitchTab(PhoneTab.Souvenirs);

        private void HandleStartEditContactName()
        {
            _isEditingContactName = true;
            if (_chatNameInput != null)
            {
                _chatNameInput.SetValueWithoutNotify(_eveningService.GetJessicaContactName());
            }

            RefreshContactNameHeader();
            _chatNameInput?.Focus();
        }

        private void HandleSaveContactName()
        {
            string entered = _chatNameInput != null ? _chatNameInput.value : string.Empty;
            _isEditingContactName = false;
            _eveningService.SetJessicaContactName(entered);
            SetFeedback($"Zapisano kontakt: {_eveningService.GetJessicaContactName()}.");
        }

        private void HandleCancelEditContactName()
        {
            _isEditingContactName = false;
            RefreshContactNameHeader();
        }

        private void HandleContactNameInputKeyDown(KeyDownEvent evt)
        {
            if (!_isEditingContactName)
            {
                return;
            }

            if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
            {
                HandleSaveContactName();
                evt.StopPropagation();
            }
            else if (evt.keyCode == KeyCode.Escape)
            {
                HandleCancelEditContactName();
                evt.StopPropagation();
            }
        }

        // ------------------------------------------------------------------ Day 1 Evening Tutorial (Preserved for Step 9B)

        private void HandleTutorialNextClicked()
        {
            if (_phoneTutorialStepIndex < 2)
            {
                _phoneTutorialStepIndex++;
                if (_phoneTutorialStepIndex == 1)
                {
                    SwitchTab(PhoneTab.Rent);
                }

                RefreshPhoneTutorialCard();
            }
            else
            {
                DismissPhoneTutorial();
            }
        }

        private void HandleTutorialSkipClicked()
        {
            DismissPhoneTutorial();
        }

        private void DismissPhoneTutorial()
        {
            _sessionState.HasShownEveningPhoneTutorial = true;
            _phoneTutorialStepIndex = 0;
            if (_eveningService.HasUnreadDialogueForCurrentMilestone())
            {
                SwitchTab(PhoneTab.Chat);
            }

            RefreshPhoneTutorialCard();
        }

        private void RefreshPhoneTutorialCard()
        {
            if (_phoneTutorialCard == null)
            {
                return;
            }

            if (_sessionState.CurrentMilestoneIndex > 0)
            {
                _sessionState.HasShownEveningPhoneTutorial = true;
            }

            bool shouldShow = _stateMachine.CurrentPhase == GamePhase.Evening &&
                              _sessionState.CurrentMilestoneIndex == 0 &&
                              !_sessionState.HasShownEveningPhoneTutorial;

            SetElementVisible(_phoneTutorialCard, shouldShow);
            if (!shouldShow)
            {
                return;
            }

            int clampedStep = Mathf.Clamp(_phoneTutorialStepIndex, 0, 2);
            if (_phoneTutorialStepBadge != null)
            {
                _phoneTutorialStepBadge.text = $"WSKAZÓWKA {clampedStep + 1}/3";
            }

            if (_phoneTutorialSkipButton != null)
            {
                _phoneTutorialSkipButton.text = _database.PhoneTutorialSkipButton;
            }

            string title;
            string body;
            bool isLastStep = clampedStep >= 2;

            switch (clampedStep)
            {
                case 0:
                    title = _database.PhoneTutorialCard1Title;
                    body = _database.PhoneTutorialCard1Body;
                    break;
                case 1:
                    title = _database.PhoneTutorialCard2Title;
                    body = _database.PhoneTutorialCard2Body;
                    break;
                default:
                    title = _database.PhoneTutorialCard3Title;
                    body = _database.PhoneTutorialCard3Body;
                    break;
            }

            if (_phoneTutorialTitleLabel != null)
            {
                _phoneTutorialTitleLabel.text = title;
            }

            if (_phoneTutorialBodyLabel != null)
            {
                _phoneTutorialBodyLabel.text = body;
            }

            if (_phoneTutorialNextButton != null)
            {
                _phoneTutorialNextButton.text = isLastStep
                    ? _database.PhoneTutorialFinishButton
                    : _database.PhoneTutorialNextButton;
            }
        }

        // ------------------------------------------------------------------ Voice Playback & Live Equalizer Synchronization

        private AudioClip ResolveCurrentVoiceClip(out AudioManager audioManager)
        {
            AudioClip customOrDefault = _database.GetJessicaVoiceClipForMilestone(_sessionState.CurrentMilestoneIndex);
            if (ServiceLocator.TryGet(out audioManager) && audioManager != null)
            {
                AudioClip resolved = audioManager.ResolveJessicaVoiceClip(customOrDefault, _sessionState.CurrentMilestoneIndex);
                if (resolved != null)
                {
                    return resolved;
                }
            }

            return customOrDefault;
        }

        private void HandlePlayVoiceClicked()
        {
            AudioClip clip = ResolveCurrentVoiceClip(out AudioManager audio);
            bool nowPlaying = false;

            if (audio != null)
            {
                nowPlaying = audio.ToggleJessicaVoiceMessage(clip, _sessionState.CurrentMilestoneIndex);
                _wasVoicePlayingLastFrame = nowPlaying;
            }
            else
            {
                nowPlaying = !_voicePlayedTonight;
            }

            if (nowPlaying)
            {
                _voicePlayedTonight = true;
            }

            UpdateVoicePlayButtonLabel(nowPlaying);
            TickVoicePlaybackUi();
        }

        private void TickVoicePlaybackUi()
        {
            bool isPlayingNow = false;
            float progress = 0f;
            float playbackTime = 0f;

            if (ServiceLocator.TryGet<AudioManager>(out AudioManager audio) && audio != null)
            {
                isPlayingNow = audio.IsJessicaVoicePlaying;
                progress = audio.JessicaVoiceNormalizedProgress;
                playbackTime = audio.JessicaVoicePlaybackTime;
                if (isPlayingNow && audio.JessicaVoiceDuration > 0.05f)
                {
                    _cachedVoiceClipDurationSeconds = audio.JessicaVoiceDuration;
                }
            }

            if (_wasVoicePlayingLastFrame != isPlayingNow)
            {
                _wasVoicePlayingLastFrame = isPlayingNow;
                UpdateVoicePlayButtonLabel(isPlayingNow);

                if (!isPlayingNow)
                {
                    ResetVoiceEqualizerBars();
                    if (_chatVoiceDurationLabel != null)
                    {
                        _chatVoiceDurationLabel.text = FormatVoiceDurationSeconds(_cachedVoiceClipDurationSeconds);
                    }
                }
            }

            if (!isPlayingNow)
            {
                return;
            }

            if (_chatVoiceDurationLabel != null)
            {
                _chatVoiceDurationLabel.text = FormatVoiceDurationSeconds(playbackTime);
            }

            int count = _voiceWaveBars.Count;
            for (int i = 0; i < count; i++)
            {
                VisualElement bar = _voiceWaveBars[i];
                if (bar == null)
                {
                    continue;
                }

                float barPos = (i + 0.5f) / count;
                bool reached = barPos <= progress;
                float osc = 0.5f + 0.5f * Mathf.Sin(playbackTime * 15f + i * 0.9f);
                float baseH = DefaultWaveHeights[i % DefaultWaveHeights.Length];
                float animatedHeight = reached
                    ? Mathf.Lerp(6f, 22f, osc)
                    : Mathf.Max(5f, baseH * 0.65f);

                bar.style.height = animatedHeight;
                bar.EnableInClassList("wave-bar-active", reached);
                bar.EnableInClassList("wave-bar-dim", !reached);
            }
        }

        private void ResetVoiceEqualizerBars()
        {
            for (int i = 0; i < _voiceWaveBars.Count; i++)
            {
                VisualElement bar = _voiceWaveBars[i];
                if (bar == null)
                {
                    continue;
                }

                bar.style.height = DefaultWaveHeights[i % DefaultWaveHeights.Length];
                bar.RemoveFromClassList("wave-bar-active");
                bar.RemoveFromClassList("wave-bar-dim");
            }
        }

        private void UpdateVoicePlayButtonLabel(bool isPlaying)
        {
            if (_chatVoicePlayButton == null)
            {
                return;
            }

            if (isPlaying)
            {
                _chatVoicePlayButton.text = "⏹ Stop";
            }
            else if (_voicePlayedTonight)
            {
                _chatVoicePlayButton.text = "✓ Odtwórz";
            }
            else
            {
                _chatVoicePlayButton.text = "▶ Głosówka";
            }
        }

        private static string FormatVoiceDurationSeconds(float durationSeconds)
        {
            int totalSeconds = Mathf.Max(0, Mathf.RoundToInt(durationSeconds));
            if (totalSeconds == 0 && durationSeconds > 0.05f)
            {
                totalSeconds = 1;
            }

            int minutes = totalSeconds / 60;
            int seconds = totalSeconds % 60;
            return $"{minutes}:{seconds.ToString("D2", CultureInfo.InvariantCulture)}";
        }

        // ------------------------------------------------------------------ Chat & Evening Planner Handlers

        private void HandleChoice0Clicked() => SelectChatChoice(0);
        private void HandleChoice1Clicked() => SelectChatChoice(1);

        private void SelectChatChoice(int choiceIndex)
        {
            DialogueAnswerResult result = _eveningService.TrySelectDialogueChoice(choiceIndex);
            if (result == DialogueAnswerResult.JessicaDistanced)
            {
                SetFeedback("Brak kontaktu — przejdź do planowania wieczoru.");
            }
        }

        private void HandleOpenEveningPlannerClicked()
        {
            RefreshEveningPlannerModal();
            SetEveningPlannerVisible(true);
        }

        private void HandleCloseEveningPlannerClicked()
        {
            SetEveningPlannerVisible(false);
        }

        private void HandlePlannerBackdropPointerDown(PointerDownEvent evt)
        {
            if (!_isEveningPlannerOpen || evt.button != 0)
            {
                return;
            }

            if (evt.target == _eveningPlannerOverlay)
            {
                SetEveningPlannerVisible(false);
                evt.StopPropagation();
            }
        }

        private void HandlePlannerCoffeeSelected() => ExecutePlannerCardAndFinishNight(EveningActivityType.CoffeeOrGiftForJessica);
        private void HandlePlannerOverworkSelected() => ExecutePlannerCardAndFinishNight(EveningActivityType.OverworkReports);
        private void HandlePlannerRestSelected() => ExecutePlannerCardAndFinishNight(EveningActivityType.RestAndChatWithJessica);

        private void ExecutePlannerCardAndFinishNight(EveningActivityType activityType)
        {
            if (_stateMachine != null && _stateMachine.CurrentPhase != GamePhase.Evening)
            {
                return;
            }

            _tonightSouvenirName = null;
            EveningActivityResult res = _eveningService.TryPerformEveningActivity(activityType);
            if (res == EveningActivityResult.InsufficientFunds)
            {
                SetFeedback("Za mało środków na Koncie osobistym ($150).");
                RefreshEveningPlannerModal();
                return;
            }

            if (res == EveningActivityResult.JessicaDistanced)
            {
                SetFeedback("Jessica nie ma dziś nastroju na wyjście...");
                RefreshEveningPlannerModal();
                return;
            }

            SetEveningPlannerVisible(false);
            ShowEveningSleepSceneOrFinish(activityType);
        }

        private void ShowEveningSleepSceneOrFinish(EveningActivityType activityType)
        {
            if (ServiceLocator.TryGet<AudioManager>(out AudioManager audio) && audio != null)
            {
                audio.StopJessicaVoiceMessage();
            }

            if (_eveningSceneOverlay == null || _eveningSceneFinishButton == null)
            {
                CompleteNightAndAdvanceDay();
                return;
            }

            Sprite sceneSprite;
            string headerText;
            string captionText;

            switch (activityType)
            {
                case EveningActivityType.CoffeeOrGiftForJessica:
                    sceneSprite = eveningCoffeeSprite;
                    headerText = "WIECZÓR • Spotkanie z Jessicą";
                    captionText = "Ciepłe światło kawiarni, zapach świeżo mielonego espresso i rozmowa z Jessicą pozwalają odetchnąć po długim dniu w biurze.";
                    break;

                case EveningActivityType.OverworkReports:
                    sceneSprite = eveningWorkSprite;
                    headerText = "NOCNA ZMIANA • Praca po godzinach";
                    captionText = "Cisza nocnego mieszkania, chłodna kawa i kolejne tabele sprzedażowe — jutrzejsza zmiana ruszy z premią popytu (+18%).";
                    break;

                default:
                    sceneSprite = eveningRestSprite;
                    headerText = "WIECZÓR • Odpoczynek w domu";
                    captionText = "Spokojny wieczór bez wykresów i pośpiechu. Regenerujesz siły przed kolejnym porankiem w wydawnictwie.";
                    break;
            }

            if (_eveningSceneBgImage != null)
            {
                _eveningSceneBgImage.sprite = sceneSprite;
                _eveningSceneBgImage.scaleMode = ScaleMode.ScaleAndCrop;
                _eveningSceneBgImage.style.display = sceneSprite != null ? DisplayStyle.Flex : DisplayStyle.None;
            }

            if (_eveningSceneHeaderLabel != null)
            {
                _eveningSceneHeaderLabel.text = headerText;
            }

            if (_eveningSceneCaptionLabel != null)
            {
                _eveningSceneCaptionLabel.text = captionText;
            }

            bool hasSouvenir = !string.IsNullOrWhiteSpace(_tonightSouvenirName);
            SetElementVisible(_eveningSceneSouvenirBox, hasSouvenir);
            if (hasSouvenir && _eveningSceneSouvenirLabel != null)
            {
                _eveningSceneSouvenirLabel.text = $"Nowa pamiątka na biurko: „{_tonightSouvenirName}”!";
            }

            _eveningSceneFinishButton.text = "Zakończ dzień →";
            SetEveningSceneVisible(true);
        }

        private void HandleEveningSceneFinishClicked()
        {
            if (!_isEveningSceneOpen)
            {
                return;
            }

            SetEveningSceneVisible(false);
            CompleteNightAndAdvanceDay();
        }

        private void CompleteNightAndAdvanceDay()
        {
            if (ServiceLocator.TryGet<AudioManager>(out AudioManager audio) && audio != null)
            {
                audio.StopJessicaVoiceMessage();
            }

            bool hadUnpaidRent = _sessionState.CurrentRentOwed > 0;
            int previousRentOwed = _sessionState.CurrentRentOwed;
            int nextIndex = _eveningService.CompleteEveningAndSleep();

            if (_stateMachine != null &&
                (_stateMachine.CurrentPhase == GamePhase.Victory || _stateMachine.CurrentPhase == GamePhase.GameOver))
            {
                Debug.Log(
                    $"[ApartmentPresenter] Zakończono finałowy wieczór Dnia 5 -> {_stateMachine.CurrentPhase}.",
                    this);
                return;
            }

            int totalDays = Math.Max(1, _database.Milestones.Count);
            if (hadUnpaidRent)
            {
                Debug.LogWarning(
                    $"[ApartmentPresenter] Koniec wieczoru z nieopłaconym czynszem ({FormatCurrency(previousRentOwed)}) -> Dzień {nextIndex + 1}/{totalDays}.",
                    this);
            }
            else
            {
                Debug.Log($"[ApartmentPresenter] Koniec wieczoru -> Dzień {nextIndex + 1}/{totalDays}.", this);
            }
        }

        private void HandlePayRentClicked()
        {
            RentPaymentResult result = _eveningService.TryPayRent();
            if (result == RentPaymentResult.InsufficientFunds)
            {
                SetFeedback("Za mało środków na koncie osobistym na opłacenie czynszu!");
            }
        }

        private void HandleBuyDecorationClicked(string decorId)
        {
            DecorationPurchaseResult result = _eveningService.TryBuyDecoration(decorId);
            if (result == DecorationPurchaseResult.InsufficientFunds)
            {
                SetFeedback("Za mało środków na koncie osobistym.");
            }
        }

        private void HandlePhaseChanged(PhaseChangedEvent phaseChanged)
        {
            if (phaseChanged.Current == GamePhase.Evening)
            {
                _voicePlayedTonight = false;
                _wasVoicePlayingLastFrame = false;
                _isEditingContactName = false;
                _tonightSouvenirName = null;
                SetEveningPlannerVisible(false);
                SetEveningSceneVisible(false);
                UpdateVisibility(phaseChanged.Current);
                SetFeedback(string.Empty);
                _eveningService.ApplyEveningMtxReactionIfNeeded();
                SwitchTab(PhoneTab.Chat);
                RefreshAll();
            }
            else
            {
                SetEveningPlannerVisible(false);
                SetEveningSceneVisible(false);
                UpdateVisibility(phaseChanged.Current);
            }
        }

        private void HandleSessionRestarted(SessionRestartedEvent restarted)
        {
            _phoneTutorialStepIndex = 0;
            _isEditingContactName = false;
            _voicePlayedTonight = false;
            _wasVoicePlayingLastFrame = false;
            _tonightSouvenirName = null;
            SetEveningPlannerVisible(false);
            SetEveningSceneVisible(false);
            SetFeedback(string.Empty);
            SwitchTab(PhoneTab.Chat);
            if (_isBound)
            {
                RefreshAll();
            }
        }

        private void HandleEveningActivityExecuted(EveningActivityExecutedEvent evt)
        {
            if (!string.IsNullOrEmpty(evt.AwardedDecorationName))
            {
                _tonightSouvenirName = evt.AwardedDecorationName;
            }
        }

        private void HandleSessionStateChanged(SessionStateChangedEvent stateChanged)
        {
            if (_isBound)
            {
                RefreshAll();
            }
        }

        private void HandleDialogueAnswered(JessicaDialogueAnsweredEvent answered)
        {
            SetFeedback(string.Empty);
            RefreshAll();
        }

        private void HandleRentPaid(RentPaidEvent paid)
        {
            SetFeedback($"Opłacono czynsz (-{FormatCurrency(paid.AmountPaid)}).");
        }

        private void HandleDecorationPurchased(DecorationPurchasedEvent purchased)
        {
            if (purchased.Price > 0)
            {
                SetFeedback($"Kupiono „{purchased.DisplayName}” (-{FormatCurrency(purchased.Price)}).");
            }
        }

        // ------------------------------------------------------------------ Rendering

        private void SwitchTab(PhoneTab tab)
        {
            _activeTab = tab;

            SetElementVisible(_sectionChat, tab == PhoneTab.Chat);
            SetElementVisible(_sectionRent, tab == PhoneTab.Rent);
            SetElementVisible(_sectionShop, tab == PhoneTab.Shop);
            SetElementVisible(_sectionSouvenirs, tab == PhoneTab.Souvenirs);

            _tabChatButton?.EnableInClassList(ActiveTabClassName, tab == PhoneTab.Chat);
            _tabRentButton?.EnableInClassList(ActiveTabClassName, tab == PhoneTab.Rent);
            _tabShopButton?.EnableInClassList(ActiveTabClassName, tab == PhoneTab.Shop);
            _tabSouvenirsButton?.EnableInClassList(ActiveTabClassName, tab == PhoneTab.Souvenirs);
        }

        private void UpdateVisibility(GamePhase phase)
        {
            bool visible = phase == GamePhase.Evening;
            DisplayStyle targetDisplay = visible ? DisplayStyle.Flex : DisplayStyle.None;

            if (_documentRoot != null)
            {
                _documentRoot.style.display = targetDisplay;
            }

            if (_overlayRoot != null)
            {
                _overlayRoot.EnableInClassList(HiddenClassName, !visible);
                _overlayRoot.style.display = targetDisplay;
            }

            if (_phoneBezel != null)
            {
                bool showPhone = visible && !_isEveningSceneOpen;
                _phoneBezel.style.display = showPhone ? DisplayStyle.Flex : DisplayStyle.None;
                _phoneBezel.SetEnabled(showPhone);
            }

            if (!visible)
            {
                SetEveningPlannerVisible(false);
                SetEveningSceneVisible(false);
            }
        }

        private void SetEveningPlannerVisible(bool visible)
        {
            _isEveningPlannerOpen = visible;
            SetElementVisible(_eveningPlannerOverlay, visible);
            if (_eveningPlannerOverlay != null)
            {
                _eveningPlannerOverlay.pickingMode = visible ? PickingMode.Position : PickingMode.Ignore;
            }
        }

        private void SetEveningSceneVisible(bool visible)
        {
            _isEveningSceneOpen = visible;
            SetElementVisible(_eveningSceneOverlay, visible);
            if (_eveningSceneOverlay != null)
            {
                _eveningSceneOverlay.pickingMode = visible ? PickingMode.Position : PickingMode.Ignore;
            }

            if (_phoneBezel != null && _stateMachine != null && _stateMachine.CurrentPhase == GamePhase.Evening)
            {
                bool showPhone = !visible;
                _phoneBezel.style.display = showPhone ? DisplayStyle.Flex : DisplayStyle.None;
                _phoneBezel.SetEnabled(showPhone);
            }
        }

        public void RefreshAll()
        {
            if (!_isBound)
            {
                return;
            }

            RefreshHeaderAndTabs();
            RefreshContactNameHeader();
            RefreshChatSection();
            RefreshRentSection();
            RefreshShopSection();
            RefreshSouvenirsSection();
            RefreshFooterAndPlannerState();
            RefreshPhoneTutorialCard();
        }

        private void RefreshContactNameHeader()
        {
            string contactName = _eveningService.GetJessicaContactName();
            if (_chatHeaderTitle != null)
            {
                _chatHeaderTitle.text = contactName;
            }

            SetElementVisible(_chatNameDisplayRow, !_isEditingContactName);
            SetElementVisible(_chatNameEditRow, _isEditingContactName);
        }

        private void RefreshHeaderAndTabs()
        {
            int totalDays = Math.Max(1, _database.Milestones.Count);
            MilestoneSO milestone = _database.GetMilestone(_sessionState.CurrentMilestoneIndex);
            int dayNumber = milestone != null ? milestone.DayNumber : _sessionState.CurrentMilestoneIndex + 1;
            string contactName = _eveningService.GetJessicaContactName();

            if (_phoneDayLabel != null)
            {
                _phoneDayLabel.text = $"Dzień {dayNumber} / {totalDays}";
            }

            if (_personalCashLabel != null)
            {
                _personalCashLabel.text = FormatCurrency(_sessionState.PersonalCash);
            }

            int affinity = _sessionState.JessicaAffinity;
            if (_affinityCaptionLabel != null)
            {
                _affinityCaptionLabel.text = $"Relacja • {contactName}";
            }

            if (_affinityValueLabel != null)
            {
                _affinityValueLabel.text = $"{affinity}%";
            }

            if (_affinityBarFill != null)
            {
                _affinityBarFill.style.width = Length.Percent(Mathf.Clamp(affinity, 0, 100));
            }

            if (_affinityMoodLabel != null)
            {
                _affinityMoodLabel.text = EveningService.GetRelationshipMoodLabel(affinity, _sessionState.HasJessicaDistanced);
            }

            bool hasUnreadChat = _eveningService.HasUnreadDialogueForCurrentMilestone();
            if (_tabChatButton != null)
            {
                _tabChatButton.text = hasUnreadChat ? "Czat [1]" : "Czat";
            }

            if (_tabRentButton != null)
            {
                _tabRentButton.text = _sessionState.CurrentRentOwed > 0
                    ? $"Czynsz ({FormatCurrency(_sessionState.CurrentRentOwed)})"
                    : "Czynsz";
            }

            (int ownedShopCount, int totalShopCount, int ownedTotalCount, int totalDecorCount) = CountDecorationTotals();

            if (_tabShopButton != null)
            {
                _tabShopButton.text = $"Sklep ({ownedShopCount}/{totalShopCount})";
            }

            if (_tabSouvenirsButton != null)
            {
                _tabSouvenirsButton.text = $"Twoje pamiątki ({ownedTotalCount}/{totalDecorCount})";
            }
        }

        private (int OwnedShop, int TotalShop, int OwnedTotal, int TotalAll) CountDecorationTotals()
        {
            IReadOnlyList<DecorationItemSO> decorations = _database.Decorations;
            if (decorations == null)
            {
                return (0, 0, 0, 0);
            }

            int ownedShop = 0;
            int totalShop = 0;
            int ownedTotal = 0;
            int totalAll = 0;

            for (int i = 0; i < decorations.Count; i++)
            {
                DecorationItemSO item = decorations[i];
                if (item == null)
                {
                    continue;
                }

                totalAll++;
                bool owned = _sessionState.HasDecoration(item.Id);
                if (owned)
                {
                    ownedTotal++;
                }

                if (!_eveningService.IsSouvenirDecoration(item))
                {
                    totalShop++;
                    if (owned)
                    {
                        ownedShop++;
                    }
                }
            }

            return (ownedShop, totalShop, ownedTotal, totalAll);
        }

        private void RefreshChatSection()
        {
            EveningDialogueSnapshot snapshot = _eveningService.GetCurrentDialogue();
            Sprite avatarSprite = ResolveJessicaAvatar(_sessionState.CurrentMilestoneIndex);
            if (_chatAvatar != null && avatarSprite != null)
            {
                _chatAvatar.style.backgroundImage = new StyleBackground(avatarSprite);
            }

            if (snapshot == null)
            {
                return;
            }

            string contactName = _eveningService.GetJessicaContactName();

            if (_chatJessicaSenderLabel != null)
            {
                _chatJessicaSenderLabel.text = contactName;
            }

            if (_chatFollowupSenderLabel != null)
            {
                _chatFollowupSenderLabel.text = contactName;
            }

            if (_chatJessicaBubble != null)
            {
                _chatJessicaBubble.EnableInClassList("chat-bubble-cold", snapshot.IsColdMood || snapshot.IsJessicaDistanced);
            }

            if (_chatHeaderSubtitle != null)
            {
                if (snapshot.IsJessicaDistanced)
                {
                    _chatHeaderSubtitle.text = "Zerwany kontakt";
                }
                else if (snapshot.IsColdMood)
                {
                    _chatHeaderSubtitle.text = "Chłodny ton rozmowy";
                }
                else
                {
                    _chatHeaderSubtitle.text = snapshot.IsAnswered
                        ? "Po zmianie w kawiarni"
                        : "Czeka na odpowiedź";
                }
            }

            if (_chatStatusPill != null)
            {
                if (snapshot.IsJessicaDistanced)
                {
                    _chatStatusPill.text = "Brak kontaktu";
                }
                else if (snapshot.IsColdMood && !snapshot.IsAnswered)
                {
                    _chatStatusPill.text = "Urażona";
                }
                else
                {
                    _chatStatusPill.text = snapshot.IsAnswered ? "Odpowiedziano" : "Nowa wiadomość";
                }
            }

            if (_chatJessicaMessageLabel != null)
            {
                _chatJessicaMessageLabel.text = snapshot.MessageText;
            }

            // Voice message card bound directly to real AudioClip.length (strictly Day 1 only)
            bool showVoice = _sessionState.CurrentMilestoneIndex == 0 &&
                             snapshot.HasVoiceMessage &&
                             !string.IsNullOrWhiteSpace(snapshot.VoiceTranscript);
            SetElementVisible(_chatVoiceCard, showVoice);
            if (showVoice)
            {
                AudioClip resolvedVoiceClip = ResolveCurrentVoiceClip(out AudioManager audio);
                float clipSeconds = resolvedVoiceClip != null && resolvedVoiceClip.length > 0.05f
                    ? resolvedVoiceClip.length
                    : 5f;
                _cachedVoiceClipDurationSeconds = clipSeconds;

                bool voicePlaying = audio != null && audio.IsJessicaVoicePlaying;
                if (_chatVoiceDurationLabel != null)
                {
                    _chatVoiceDurationLabel.text = FormatVoiceDurationSeconds(
                        voicePlaying ? audio.JessicaVoicePlaybackTime : clipSeconds);
                }

                if (_chatVoiceTranscriptLabel != null)
                {
                    _chatVoiceTranscriptLabel.text = $"Transkrypcja: {snapshot.VoiceTranscript}";
                }

                UpdateVoicePlayButtonLabel(voicePlaying);
                if (!voicePlaying)
                {
                    ResetVoiceEqualizerBars();
                }
            }

            // Kitten Pianka photo attachment card
            Sprite kittenPhoto = ResolveKittenPhoto(_sessionState.CurrentMilestoneIndex);
            bool showPhoto = snapshot.ShowKittenPhotoAttachment && kittenPhoto != null;
            SetElementVisible(_chatPhotoCard, showPhoto);
            if (showPhoto)
            {
                if (_chatPhotoImage != null)
                {
                    _chatPhotoImage.style.backgroundImage = new StyleBackground(kittenPhoto);
                }

                if (_chatPhotoCaptionLabel != null)
                {
                    _chatPhotoCaptionLabel.text = snapshot.AttachmentCaption;
                }
            }

            if (snapshot.IsJessicaDistanced)
            {
                SetElementVisible(_chatPlayerBubble, false);
                SetElementVisible(_chatFollowupBubble, false);
                SetElementVisible(_chatChoicesContainer, false);
                SetElementVisible(_chatAnsweredNote, true);
                if (_chatAnsweredNote != null)
                {
                    _chatAnsweredNote.text = $"{contactName} zdystansowała się — rozmowa niedostępna.";
                }

                return;
            }

            bool isAnswered = snapshot.IsAnswered && snapshot.AnsweredRecord != null;
            SetElementVisible(_chatPlayerBubble, isAnswered);
            SetElementVisible(_chatFollowupBubble, isAnswered);
            SetElementVisible(_chatAnsweredNote, isAnswered);
            SetElementVisible(_chatChoicesContainer, !isAnswered && snapshot.Options.Count > 0);

            if (isAnswered)
            {
                if (_chatAnsweredNote != null)
                {
                    _chatAnsweredNote.text = $"Rozmowa z {contactName} na dziś zakończona.";
                }

                AnsweredDialogueRecord record = snapshot.AnsweredRecord;
                if (_chatPlayerReplyLabel != null)
                {
                    _chatPlayerReplyLabel.text = record.PlayerReplyText;
                }

                if (_chatFollowupMessageLabel != null)
                {
                    _chatFollowupMessageLabel.text = record.JessicaFollowUpText;
                }

                if (_chatDeltaPill != null)
                {
                    int delta = record.RelationshipDelta;
                    _chatDeltaPill.text = delta >= 0 ? "Cieplejsza relacja" : "Chłodny dystans";
                    _chatDeltaPill.RemoveFromClassList("chat-delta-positive");
                    _chatDeltaPill.RemoveFromClassList("chat-delta-negative");
                    _chatDeltaPill.AddToClassList(delta >= 0 ? "chat-delta-positive" : "chat-delta-negative");
                }
            }
            else
            {
                ConfigureChoiceButton(_chatChoice0Button, snapshot.Options, 0);
                ConfigureChoiceButton(_chatChoice1Button, snapshot.Options, 1);
            }
        }

        private void RefreshFooterAndPlannerState()
        {
            EveningDialogueSnapshot snapshot = _eveningService.GetCurrentDialogue();
            bool isChatCompletedTonight = snapshot == null ||
                                          snapshot.IsAnswered ||
                                          snapshot.IsJessicaDistanced ||
                                          snapshot.Options.Count == 0;

            SetElementVisible(_eveningLockedHintLabel, !isChatCompletedTonight);
            if (_eveningLockedHintLabel != null)
            {
                _eveningLockedHintLabel.text = "Najpierw dokończ rozmowę z Jessicą...";
            }

            SetElementVisible(_openEveningPlannerButton, isChatCompletedTonight);
            if (_openEveningPlannerButton != null)
            {
                _openEveningPlannerButton.text = "Zaplanuj wieczór →";
            }

            RefreshEveningPlannerModal();
        }

        private void RefreshEveningPlannerModal()
        {
            EveningDialogueSnapshot snapshot = _eveningService.GetCurrentDialogue();
            bool wasRudeReply = snapshot?.AnsweredRecord != null && snapshot.AnsweredRecord.RelationshipDelta < 0;
            bool lowMood = wasRudeReply ||
                           _sessionState.JessicaAffinity < EveningService.MinCoffeeMoodAffinity ||
                           _sessionState.HasJessicaDistanced;
            bool canAffordCoffee = _sessionState.PersonalCash >= EveningService.CoffeeGiftPersonalCost;

            if (_plannerCoffeeTitle != null)
            {
                _plannerCoffeeTitle.text = "Wyskocz na kawę z Jessicą (-$150)";
            }

            if (_plannerCardCoffee != null)
            {
                bool enableCoffee = !lowMood && canAffordCoffee;
                _plannerCardCoffee.SetEnabled(enableCoffee);
                _plannerCardCoffee.EnableInClassList("planner-card-blocked", !enableCoffee);
            }

            if (_plannerCoffeeSubtitle != null)
            {
                if (lowMood)
                {
                    _plannerCoffeeSubtitle.text = "Jessica nie ma dziś nastroju na wyjście...";
                }
                else if (!canAffordCoffee)
                {
                    _plannerCoffeeSubtitle.text = "Za mało środków na Koncie osobistym ($150)";
                }
                else
                {
                    _plannerCoffeeSubtitle.text = "+Relacja, szansa na pamiątkę z kawiarni";
                }
            }

            if (_plannerOverworkTitle != null)
            {
                _plannerOverworkTitle.text = "Zarwij noc nad raportami ($0)";
            }

            if (_plannerOverworkSubtitle != null)
            {
                _plannerOverworkSubtitle.text = "+18% sprzedaży jutro, -Relacja";
            }

            if (_plannerRestTitle != null)
            {
                _plannerRestTitle.text = "Odpocznij w domu ($0)";
            }

            if (_plannerRestSubtitle != null)
            {
                _plannerRestSubtitle.text = "Spokojny sen, brak zmęczenia";
            }
        }

        private static void ConfigureChoiceButton(Button button, IReadOnlyList<EveningDialogueOption> options, int index)
        {
            if (button == null)
            {
                return;
            }

            bool exists = options != null && index < options.Count;
            SetElementVisible(button, exists);
            if (exists)
            {
                button.text = options[index].ReplyText;
            }
        }

        private void RefreshRentSection()
        {
            EveningRentSnapshot rent = _eveningService.GetCurrentRentSnapshot();

            if (_rentPersonalCashLabel != null)
            {
                _rentPersonalCashLabel.text = FormatCurrency(rent.PersonalCash);
            }

            if (_rentSalaryLabel != null)
            {
                _rentSalaryLabel.text = $"+{FormatCurrency(rent.SalaryPerMilestone)}";
            }

            if (_rentCurrentDueLabel != null)
            {
                _rentCurrentDueLabel.text = FormatCurrency(rent.CurrentMilestoneRent);
            }

            bool hasArrears = rent.ArrearsFromPreviousMilestones > 0;
            SetElementVisible(_rentArrearsRow, hasArrears);
            if (hasArrears && _rentArrearsLabel != null)
            {
                _rentArrearsLabel.text = FormatCurrency(rent.ArrearsFromPreviousMilestones);
            }

            bool showPaidToday = rent.PaidThisMilestone > 0;
            SetElementVisible(_rentPaidRow, showPaidToday);
            if (showPaidToday && _rentPaidTodayLabel != null)
            {
                _rentPaidTodayLabel.text = FormatCurrency(rent.PaidThisMilestone);
            }

            if (_rentTotalOwedLabel != null)
            {
                _rentTotalOwedLabel.text = FormatCurrency(rent.TotalOwedNow);
            }

            if (_rentStatusBadge != null)
            {
                _rentStatusBadge.RemoveFromClassList("rent-badge-due");
                _rentStatusBadge.RemoveFromClassList("rent-badge-paid");
                _rentStatusBadge.RemoveFromClassList("rent-badge-danger");

                if (rent.HasAmountDue && rent.UnpaidRentCount > 0)
                {
                    _rentStatusBadge.text = $"ZALEGŁOŚĆ ({rent.UnpaidRentCount})";
                    _rentStatusBadge.AddToClassList("rent-badge-danger");
                }
                else if (rent.HasAmountDue)
                {
                    _rentStatusBadge.text = $"DO ZAPŁATY: {FormatCurrency(rent.TotalOwedNow)}";
                    _rentStatusBadge.AddToClassList("rent-badge-due");
                }
                else if (rent.WasPaidThisMilestone)
                {
                    _rentStatusBadge.text = "OPŁACONO";
                    _rentStatusBadge.AddToClassList("rent-badge-paid");
                }
                else
                {
                    _rentStatusBadge.text = "BRAK OPŁAT";
                    _rentStatusBadge.AddToClassList("rent-badge-paid");
                }
            }

            if (_rentInfoLabel != null)
            {
                if (rent.HasAmountDue)
                {
                    _rentInfoLabel.text = $"Termin płatności czynszu ({FormatCurrency(rent.TotalOwedNow)}). Ureguluj rachunek przed snem.";
                }
                else if (rent.WasPaidThisMilestone)
                {
                    _rentInfoLabel.text = "Czynsz został opłacony.";
                }
                else if (rent.NextScheduledRentAmount > 0)
                {
                    _rentInfoLabel.text = $"Kolejny czynsz ({FormatCurrency(rent.NextScheduledRentAmount)}): Dzień {rent.NextScheduledRentDayNumber}.";
                }
                else
                {
                    _rentInfoLabel.text = "Wszystkie rachunki są uregulowane.";
                }
            }

            bool insufficient = rent.HasAmountDue && !rent.CanAffordPayment;
            SetElementVisible(_rentInsufficientWarning, insufficient);

            if (_payRentButton != null)
            {
                _payRentButton.SetEnabled(rent.CanAffordPayment);
                if (rent.HasAmountDue)
                {
                    _payRentButton.text = $"Zapłać czynsz ({FormatCurrency(rent.TotalOwedNow)})";
                }
                else if (rent.WasPaidThisMilestone)
                {
                    _payRentButton.text = "Czynsz opłacony ✓";
                }
                else
                {
                    _payRentButton.text = "Brak rachunków do opłacenia";
                }
            }
        }

        // ------------------------------------------------------------------ Sklep & Twoje pamiątki

        private void RefreshShopSection()
        {
            UnbindShopButtons();
            if (_shopItemsScroll == null)
            {
                return;
            }

            _shopItemsScroll.Clear();

            (int ownedShopCount, int totalShopCount, _, _) = CountDecorationTotals();
            if (_shopOwnedBadge != null)
            {
                _shopOwnedBadge.text = $"Kupione: {ownedShopCount} / {totalShopCount}";
            }

            IReadOnlyList<DecorationItemSO> decorations = _database.Decorations;
            if (decorations == null)
            {
                return;
            }

            for (int i = 0; i < decorations.Count; i++)
            {
                DecorationItemSO item = decorations[i];
                if (item == null || _eveningService.IsSouvenirDecoration(item))
                {
                    continue;
                }

                bool isOwned = _sessionState.HasDecoration(item.Id);
                bool canBuy = _eveningService.CanPurchaseDecoration(item);

                var card = new VisualElement();
                card.AddToClassList("shop-item-card");
                if (isOwned)
                {
                    card.AddToClassList("shop-item-card-owned");
                }

                var icon = new VisualElement();
                icon.AddToClassList("shop-item-icon");
                if (item.Sprite != null)
                {
                    icon.style.backgroundImage = new StyleBackground(item.Sprite);
                }

                var infoCol = new VisualElement();
                infoCol.AddToClassList("shop-item-info");

                var titleRow = new VisualElement();
                titleRow.AddToClassList("shop-item-title-row");

                var titleLabel = new Label(item.DisplayName);
                titleLabel.AddToClassList("shop-item-title");

                var slotBadge = new Label($"Biurko #{item.SlotIndex + 1}");
                slotBadge.AddToClassList("shop-item-slot-badge");

                titleRow.Add(titleLabel);
                titleRow.Add(slotBadge);

                var descLabel = new Label(item.Description);
                descLabel.AddToClassList("shop-item-desc");

                infoCol.Add(titleRow);
                infoCol.Add(descLabel);

                var rightCol = new VisualElement();
                rightCol.AddToClassList("shop-item-right");

                if (isOwned)
                {
                    var ownedTag = new Label("NA BIURKU ✓");
                    ownedTag.AddToClassList("shop-item-owned-tag");
                    rightCol.Add(ownedTag);
                }
                else
                {
                    var priceLabel = new Label(FormatCurrency(item.Price));
                    priceLabel.AddToClassList("shop-item-price");
                    rightCol.Add(priceLabel);
                }

                var buyButton = new Button();
                buyButton.AddToClassList("shop-buy-button");
                buyButton.SetEnabled(canBuy);

                if (isOwned)
                {
                    buyButton.AddToClassList("shop-buy-button-owned");
                    buyButton.text = "Kupiono ✓";
                }
                else if (canBuy)
                {
                    buyButton.text = $"Kup ({FormatCurrency(item.Price)})";
                }
                else
                {
                    buyButton.text = "Za mało środków";
                }

                string capturedId = item.Id;
                Action clickHandler = () => HandleBuyDecorationClicked(capturedId);
                buyButton.clicked += clickHandler;
                _shopBindings.Add(new ShopButtonBinding(buyButton, clickHandler));

                rightCol.Add(buyButton);

                card.Add(icon);
                card.Add(infoCol);
                card.Add(rightCol);

                _shopItemsScroll.Add(card);
            }
        }

        private void RefreshSouvenirsSection()
        {
            if (_souvenirsItemsScroll == null)
            {
                return;
            }

            _souvenirsItemsScroll.Clear();

            (_, _, int ownedTotal, int totalAll) = CountDecorationTotals();
            if (_souvenirsOwnedBadge != null)
            {
                _souvenirsOwnedBadge.text = $"Kolekcja: {ownedTotal} / {totalAll}";
            }

            IReadOnlyList<DecorationItemSO> decorations = _database.Decorations;
            if (decorations == null)
            {
                return;
            }

            var deskHeader = new Label("Przedmioty na Twoim biurku:");
            deskHeader.AddToClassList("souvenirs-group-title");
            _souvenirsItemsScroll.Add(deskHeader);

            int ownedRegularRendered = 0;
            for (int i = 0; i < decorations.Count; i++)
            {
                DecorationItemSO item = decorations[i];
                if (item == null || _eveningService.IsSouvenirDecoration(item) || !_sessionState.HasDecoration(item.Id))
                {
                    continue;
                }

                ownedRegularRendered++;
                _souvenirsItemsScroll.Add(BuildUnlockedCollectionCard(item, isJessicaGift: false));
            }

            if (ownedRegularRendered == 0)
            {
                var emptyNote = new Label("Brak zakupionych dodatków ze Sklepu.");
                emptyNote.AddToClassList("souvenirs-empty-note");
                _souvenirsItemsScroll.Add(emptyNote);
            }

            string contactName = _eveningService.GetJessicaContactName();
            var jessicaHeader = new Label($"Pamiątki ({contactName}):");
            jessicaHeader.AddToClassList("souvenirs-group-title");
            _souvenirsItemsScroll.Add(jessicaHeader);

            for (int i = 0; i < decorations.Count; i++)
            {
                DecorationItemSO item = decorations[i];
                if (item == null || !_eveningService.IsSouvenirDecoration(item))
                {
                    continue;
                }

                bool isUnlocked = _sessionState.HasDecoration(item.Id);
                _souvenirsItemsScroll.Add(isUnlocked
                    ? BuildUnlockedCollectionCard(item, isJessicaGift: true)
                    : BuildLockedSouvenirCard(item));
            }
        }

        private static VisualElement BuildUnlockedCollectionCard(DecorationItemSO item, bool isJessicaGift)
        {
            var card = new VisualElement();
            card.AddToClassList("shop-item-card");
            card.AddToClassList(isJessicaGift ? "souvenir-card-unlocked" : "shop-item-card-owned");

            var icon = new VisualElement();
            icon.AddToClassList("shop-item-icon");
            if (item.Sprite != null)
            {
                icon.style.backgroundImage = new StyleBackground(item.Sprite);
            }

            var infoCol = new VisualElement();
            infoCol.AddToClassList("shop-item-info");

            var titleRow = new VisualElement();
            titleRow.AddToClassList("shop-item-title-row");

            var titleLabel = new Label(item.DisplayName);
            titleLabel.AddToClassList("shop-item-title");

            var slotBadge = new Label($"Biurko #{item.SlotIndex + 1}");
            slotBadge.AddToClassList("shop-item-slot-badge");

            titleRow.Add(titleLabel);
            titleRow.Add(slotBadge);

            var descLabel = new Label(item.Description);
            descLabel.AddToClassList("shop-item-desc");

            infoCol.Add(titleRow);
            infoCol.Add(descLabel);

            var rightCol = new VisualElement();
            rightCol.AddToClassList("shop-item-right");

            var statusBadge = new Label(isJessicaGift ? "PAMIĄTKA ♥" : "NA BIURKU ✓");
            statusBadge.AddToClassList(isJessicaGift ? "souvenir-tag-unlocked" : "shop-item-owned-tag");
            rightCol.Add(statusBadge);

            card.Add(icon);
            card.Add(infoCol);
            card.Add(rightCol);
            return card;
        }

        private static VisualElement BuildLockedSouvenirCard(DecorationItemSO item)
        {
            var card = new VisualElement();
            card.AddToClassList("shop-item-card");
            card.AddToClassList("souvenir-card-locked");

            var mysteryIcon = new VisualElement();
            mysteryIcon.AddToClassList("souvenir-locked-icon");
            var qmark = new Label("?");
            qmark.AddToClassList("souvenir-locked-qmark");
            mysteryIcon.Add(qmark);

            var infoCol = new VisualElement();
            infoCol.AddToClassList("shop-item-info");

            var titleRow = new VisualElement();
            titleRow.AddToClassList("shop-item-title-row");

            var titleLabel = new Label("??? — Ukryta pamiątka");
            titleLabel.AddToClassList("shop-item-title");
            titleRow.Add(titleLabel);

            var descLabel = new Label(item.LockedHintText);
            descLabel.AddToClassList("shop-item-desc");

            infoCol.Add(titleRow);
            infoCol.Add(descLabel);

            var rightCol = new VisualElement();
            rightCol.AddToClassList("shop-item-right");

            var lockedTag = new Label("ZABLOKOWANA");
            lockedTag.AddToClassList("souvenir-tag-locked");
            rightCol.Add(lockedTag);

            card.Add(mysteryIcon);
            card.Add(infoCol);
            card.Add(rightCol);
            return card;
        }

        private Sprite ResolveJessicaAvatar(int milestoneIndex)
        {
            DialogueNodeSO currentNode = _database.GetDialogueForMilestone(milestoneIndex);
            if (currentNode != null && currentNode.SenderAvatar != null)
            {
                return currentNode.SenderAvatar;
            }

            IReadOnlyList<DialogueNodeSO> allDialogues = _database.Dialogues;
            if (allDialogues != null)
            {
                for (int i = 0; i < allDialogues.Count; i++)
                {
                    if (allDialogues[i] != null && allDialogues[i].SenderAvatar != null)
                    {
                        return allDialogues[i].SenderAvatar;
                    }
                }
            }

            return null;
        }

        private Sprite ResolveKittenPhoto(int milestoneIndex)
        {
            DialogueNodeSO currentNode = _database.GetDialogueForMilestone(milestoneIndex);
            if (currentNode != null && currentNode.AttachmentPhoto != null)
            {
                return currentNode.AttachmentPhoto;
            }

            if (fallbackKittenPhoto != null)
            {
                return fallbackKittenPhoto;
            }

            IReadOnlyList<DialogueNodeSO> allDialogues = _database.Dialogues;
            if (allDialogues != null)
            {
                for (int i = 0; i < allDialogues.Count; i++)
                {
                    if (allDialogues[i] != null && allDialogues[i].AttachmentPhoto != null)
                    {
                        return allDialogues[i].AttachmentPhoto;
                    }
                }
            }

            return null;
        }

        private void UnbindShopButtons()
        {
            for (int i = 0; i < _shopBindings.Count; i++)
            {
                ShopButtonBinding binding = _shopBindings[i];
                if (binding.Button != null && binding.Handler != null)
                {
                    binding.Button.clicked -= binding.Handler;
                }
            }

            _shopBindings.Clear();
        }

        private void SetFeedback(string message)
        {
            if (_feedbackLabel == null)
            {
                return;
            }

            bool hasText = !string.IsNullOrWhiteSpace(message);
            SetElementVisible(_feedbackLabel, hasText);
            _feedbackLabel.text = hasText ? message : string.Empty;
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

        private readonly struct ShopButtonBinding
        {
            public readonly Button Button;
            public readonly Action Handler;

            public ShopButtonBinding(Button button, Action handler)
            {
                Button = button;
                Handler = handler;
            }
        }
    }
}
