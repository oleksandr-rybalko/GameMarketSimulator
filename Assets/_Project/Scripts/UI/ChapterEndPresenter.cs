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
    /// UI Toolkit presenter for the Chapter 1 Ending Summary screen (<c>ChapterEndView.uxml</c>).
    /// Shown strictly in <see cref="GamePhase.Victory"/> and <see cref="GamePhase.GameOver"/>.
    /// Renders pre-evaluated <see cref="ChapterEvaluationResult"/> data with A/B/C/D ranks and transparent
    /// <c>Wynik Wydawcy</c> breakdown without business math in the UI layer.
    /// </summary>
    public sealed class ChapterEndPresenter : MonoBehaviour
    {
        private const string HiddenClassName = "hidden";

        [SerializeField] private UIDocument uiDocument;

        private EventBus _eventBus;
        private GameStateMachine _stateMachine;
        private GameDatabaseSO _database;
        private ChapterEvaluationService _evaluationService;
        private ChapterEvaluationResult _latestResult;

        private VisualElement _documentRoot;
        private VisualElement _backdrop;
        private VisualElement _modal;
        private VisualElement _header;
        private Label _statusLabel;
        private Label _progressLabel;
        private Label _scoreBreakdownLabel;

        private VisualElement _rankBox;
        private Label _rankLetterLabel;
        private Label _rankTitleLabel;

        private VisualElement _outcomeBanner;
        private Label _outcomeHeadlineLabel;
        private Label _outcomeDetailLabel;

        private Label _companyCashValue;
        private Label _companyCashSub;
        private Label _personalCashValue;
        private Label _personalCashSub;
        private Label _gamesValue;
        private Label _gamesSub;
        private Label _rentValue;
        private Label _rentSub;
        private Label _reputationValue;
        private Label _affinityValue;
        private Label _affinitySub;

        private VisualElement _epilogueAvatar;
        private Label _epilogueTitleLabel;
        private Label _epilogueMoodBadge;
        private Label _epilogueBodyLabel;

        private Button _mainMenuButton;
        private Button _restartButton;
        private bool _isBound;
        private bool _pendingBind;

        public void Initialize(
            EventBus eventBus,
            GameStateMachine stateMachine,
            GameDatabaseSO database,
            ChapterEvaluationService evaluationService)
        {
            Unbind();

            _eventBus = eventBus;
            _stateMachine = stateMachine;
            _database = database;
            _evaluationService = evaluationService;
            _latestResult = evaluationService?.LastEvaluation;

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
                _stateMachine == null ||
                _evaluationService == null)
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

            _backdrop = root.Q<VisualElement>("chapter-end-backdrop");
            _modal = root.Q<VisualElement>("chapter-end-modal");
            _header = root.Q<VisualElement>("chapter-end-header");
            _statusLabel = root.Q<Label>("chapter-end-status-label");
            _progressLabel = root.Q<Label>("chapter-end-progress-label");
            _scoreBreakdownLabel = root.Q<Label>("chapter-end-score-breakdown");

            _rankBox = root.Q<VisualElement>("chapter-end-rank-box");
            _rankLetterLabel = root.Q<Label>("chapter-end-rank-letter");
            _rankTitleLabel = root.Q<Label>("chapter-end-rank-title");

            _outcomeBanner = root.Q<VisualElement>("outcome-reason-banner");
            _outcomeHeadlineLabel = root.Q<Label>("outcome-headline-label");
            _outcomeDetailLabel = root.Q<Label>("outcome-detail-label");

            _companyCashValue = root.Q<Label>("metric-company-cash-value");
            _companyCashSub = root.Q<Label>("metric-company-cash-sub");
            _personalCashValue = root.Q<Label>("metric-personal-cash-value");
            _personalCashSub = root.Q<Label>("metric-personal-cash-sub");
            _gamesValue = root.Q<Label>("metric-games-value");
            _gamesSub = root.Q<Label>("metric-games-sub");
            _rentValue = root.Q<Label>("metric-rent-value");
            _rentSub = root.Q<Label>("metric-rent-sub");
            _reputationValue = root.Q<Label>("metric-reputation-value");
            _affinityValue = root.Q<Label>("metric-affinity-value");
            _affinitySub = root.Q<Label>("metric-affinity-sub");

            _epilogueAvatar = root.Q<VisualElement>("epilogue-avatar");
            _epilogueTitleLabel = root.Q<Label>("epilogue-title-label");
            _epilogueMoodBadge = root.Q<Label>("epilogue-mood-badge");
            _epilogueBodyLabel = root.Q<Label>("epilogue-body-label");

            _mainMenuButton = root.Q<Button>("chapter-end-menu-button");
            _restartButton = root.Q<Button>("restart-chapter-button");

            if (_backdrop == null || _modal == null || _statusLabel == null || _restartButton == null)
            {
                Debug.LogError("[ChapterEndPresenter] Required UXML elements are missing in ChapterEndView.uxml.", this);
                return;
            }

            Sprite jessicaAvatar = ResolveJessicaAvatar();
            if (_epilogueAvatar != null && jessicaAvatar != null)
            {
                _epilogueAvatar.style.backgroundImage = new StyleBackground(jessicaAvatar);
            }

            if (_mainMenuButton != null)
            {
                _mainMenuButton.clicked += HandleMainMenuClicked;
            }

            _restartButton.clicked += HandleRestartClicked;
            _eventBus.Subscribe<ChapterEvaluatedEvent>(HandleChapterEvaluated);
            _eventBus.Subscribe<SessionRestartedEvent>(HandleSessionRestarted);
            _eventBus.Subscribe<PhaseChangedEvent>(HandlePhaseChanged);

            _isBound = true;

            if (_latestResult == null)
            {
                _latestResult = _evaluationService.LastEvaluation;
            }

            if (_latestResult != null)
            {
                RenderResult(_latestResult);
            }

            UpdateVisibility(_stateMachine.CurrentPhase);
        }

        private void Unbind()
        {
            _pendingBind = false;
            if (!_isBound)
            {
                return;
            }

            if (_mainMenuButton != null)
            {
                _mainMenuButton.clicked -= HandleMainMenuClicked;
            }

            if (_restartButton != null)
            {
                _restartButton.clicked -= HandleRestartClicked;
            }

            if (_eventBus != null)
            {
                _eventBus.Unsubscribe<ChapterEvaluatedEvent>(HandleChapterEvaluated);
                _eventBus.Unsubscribe<SessionRestartedEvent>(HandleSessionRestarted);
                _eventBus.Unsubscribe<PhaseChangedEvent>(HandlePhaseChanged);
            }

            _documentRoot = null;
            _backdrop = null;
            _modal = null;
            _restartButton = null;
            _isBound = false;
        }

        private void HandleChapterEvaluated(ChapterEvaluatedEvent evaluated)
        {
            _latestResult = evaluated.Result;
            if (_isBound && _latestResult != null)
            {
                RenderResult(_latestResult);
                Debug.Log(
                    $"[ChapterEndPresenter] Wyświetlono podsumowanie Rozdziału 1 | {_latestResult.HeaderTitle} | " +
                    $"Powód: {_latestResult.OutcomeHeadline} | Ranga Wydawcy: {_latestResult.RankLetter} ({_latestResult.CompositeScore} pkt).",
                    this);
            }
        }

        private void HandleSessionRestarted(SessionRestartedEvent restarted)
        {
            _latestResult = null;
        }

        private void HandlePhaseChanged(PhaseChangedEvent phaseChanged)
        {
            if ((phaseChanged.Current == GamePhase.Victory || phaseChanged.Current == GamePhase.GameOver) &&
                _latestResult == null &&
                _evaluationService != null)
            {
                _latestResult = _evaluationService.LastEvaluation ?? _evaluationService.EvaluateChapterEnd();
                if (_latestResult != null)
                {
                    RenderResult(_latestResult);
                }
            }

            UpdateVisibility(phaseChanged.Current);
        }

        private void HandleMainMenuClicked()
        {
            _stateMachine?.TransitionTo(GamePhase.MainMenu);
        }

        private void HandleRestartClicked()
        {
            if (_evaluationService == null)
            {
                return;
            }

            Debug.Log("[ChapterEndPresenter] Kliknięto „Zagraj ponownie (Restart Rozdziału 1)” -> pełny reset sesji do Dnia 1.", this);
            _evaluationService.RestartChapter();
        }

        private void UpdateVisibility(GamePhase phase)
        {
            bool visible = phase == GamePhase.Victory || phase == GamePhase.GameOver;
            DisplayStyle targetDisplay = visible ? DisplayStyle.Flex : DisplayStyle.None;

            if (_documentRoot != null)
            {
                _documentRoot.style.display = targetDisplay;
            }

            if (_backdrop != null)
            {
                _backdrop.EnableInClassList(HiddenClassName, !visible);
                _backdrop.style.display = targetDisplay;
                _backdrop.pickingMode = visible ? PickingMode.Position : PickingMode.Ignore;
            }

            if (_modal != null)
            {
                _modal.SetEnabled(visible);
            }
        }

        private void RenderResult(ChapterEvaluationResult result)
        {
            bool isVictory = result.IsVictory;

            _modal?.EnableInClassList("modal-border-victory", isVictory);
            _modal?.EnableInClassList("modal-border-defeat", !isVictory);

            _header?.EnableInClassList("header-victory", isVictory);
            _header?.EnableInClassList("header-defeat", !isVictory);

            if (_statusLabel != null)
            {
                _statusLabel.text = result.HeaderTitle;
                _statusLabel.EnableInClassList("status-text-victory", isVictory);
                _statusLabel.EnableInClassList("status-text-defeat", !isVictory);
            }

            if (_progressLabel != null)
            {
                _progressLabel.text = result.ChapterProgressLabel;
            }

            if (_scoreBreakdownLabel != null)
            {
                _scoreBreakdownLabel.text = $"Wynik Wydawcy ({result.CompositeScore} pkt): {result.ScoreBreakdownSummary}";
            }

            ApplyRankStyling(result);

            if (_outcomeBanner != null)
            {
                _outcomeBanner.EnableInClassList("outcome-banner-victory", isVictory);
                _outcomeBanner.EnableInClassList("outcome-banner-defeat", !isVictory);
            }

            if (_outcomeHeadlineLabel != null)
            {
                _outcomeHeadlineLabel.text = result.OutcomeHeadline;
            }

            if (_outcomeDetailLabel != null)
            {
                _outcomeDetailLabel.text = result.OutcomeReasonDetail;
            }

            if (_companyCashValue != null)
            {
                _companyCashValue.text = FormatCurrency(result.FinalCompanyCash);
                SetMetricTone(
                    _companyCashValue,
                    result.FinalCompanyCash < 0
                        ? MetricTone.Negative
                        : (result.IsCompanyCashGoalMet ? MetricTone.Positive : MetricTone.Warning));
            }

            if (_companyCashSub != null)
            {
                string goalBadge = result.IsCompanyCashGoalMet ? "cel osiągnięty" : "poniżej celu";
                _companyCashSub.text = $"Cel Rozdziału 1: {FormatCurrency(result.TargetCompanyCash)} ({goalBadge})";
            }

            if (_personalCashValue != null)
            {
                _personalCashValue.text = FormatCurrency(result.FinalPersonalCash);
                SetMetricTone(
                    _personalCashValue,
                    result.FinalPersonalCash < 0 ? MetricTone.Negative : MetricTone.Personal);
            }

            if (_personalCashSub != null)
            {
                _personalCashSub.text = result.FinalPersonalCash < 0
                    ? "Debet na koncie prywatnym"
                    : "Prywatne oszczędności wydawcy";
            }

            if (_gamesValue != null)
            {
                _gamesValue.text = $"{result.ProfitableGamesCount} / {result.RequiredProfitableGames} wymagane";
                SetMetricTone(
                    _gamesValue,
                    result.IsProfitableGamesGoalMet ? MetricTone.Positive : MetricTone.Warning);
            }

            if (_gamesSub != null)
            {
                _gamesSub.text = $"Zakupione licencje łącznie: {result.TotalOwnedGamesCount}";
            }

            if (_rentValue != null)
            {
                _rentValue.text = result.RentStatusSummary;
                SetMetricTone(_rentValue, result.IsRentSettled ? MetricTone.Positive : MetricTone.Negative);
            }

            if (_rentSub != null)
            {
                _rentSub.text = result.IsRentSettled
                    ? "Wszystkie opłaty mieszkaniowe uregulowane"
                    : "Nieuregulowane zobowiązania mieszkaniowe";
            }

            if (_reputationValue != null)
            {
                _reputationValue.text = $"{result.FinalReputation}%";
                SetMetricTone(
                    _reputationValue,
                    result.FinalReputation >= 60
                        ? MetricTone.Positive
                        : (result.FinalReputation < 40 ? MetricTone.Negative : MetricTone.Neutral));
            }

            if (_affinityValue != null)
            {
                _affinityValue.text = $"{result.FinalJessicaAffinity}%";
                SetMetricTone(
                    _affinityValue,
                    result.IsBestEndingBlocked
                        ? MetricTone.Negative
                        : (result.FinalJessicaAffinity >= 60
                            ? MetricTone.Positive
                            : (result.FinalJessicaAffinity < 40 ? MetricTone.Negative : MetricTone.Warning)));
            }

            if (_affinitySub != null)
            {
                _affinitySub.text =
                    $"{result.JessicaMoodLabel} • Dekoracje biurka: {result.OwnedDecorationsCount}/{result.TotalDecorationsCount}";
            }

            if (_epilogueTitleLabel != null)
            {
                _epilogueTitleLabel.text = result.JessicaEpilogueTitle;
            }

            if (_epilogueMoodBadge != null)
            {
                _epilogueMoodBadge.text = $"{result.JessicaMoodLabel} ({result.FinalJessicaAffinity}%)";
            }

            if (_epilogueBodyLabel != null)
            {
                _epilogueBodyLabel.text = result.JessicaEpilogueText;
            }
        }

        private void ApplyRankStyling(ChapterEvaluationResult result)
        {
            if (_rankBox != null)
            {
                _rankBox.RemoveFromClassList("rank-box-a");
                _rankBox.RemoveFromClassList("rank-box-b");
                _rankBox.RemoveFromClassList("rank-box-c");
                _rankBox.RemoveFromClassList("rank-box-d");

                string boxClass = result.Rank switch
                {
                    PublisherRank.A => "rank-box-a",
                    PublisherRank.B => "rank-box-b",
                    PublisherRank.C => "rank-box-c",
                    _ => "rank-box-d"
                };
                _rankBox.AddToClassList(boxClass);
            }

            if (_rankLetterLabel != null)
            {
                _rankLetterLabel.text = result.RankLetter;
                _rankLetterLabel.RemoveFromClassList("rank-letter-a");
                _rankLetterLabel.RemoveFromClassList("rank-letter-b");
                _rankLetterLabel.RemoveFromClassList("rank-letter-c");
                _rankLetterLabel.RemoveFromClassList("rank-letter-d");

                string letterClass = result.Rank switch
                {
                    PublisherRank.A => "rank-letter-a",
                    PublisherRank.B => "rank-letter-b",
                    PublisherRank.C => "rank-letter-c",
                    _ => "rank-letter-d"
                };
                _rankLetterLabel.AddToClassList(letterClass);
            }

            if (_rankTitleLabel != null)
            {
                _rankTitleLabel.text = $"{result.RankTitle} ({result.CompositeScore} pkt)";
            }
        }

        private Sprite ResolveJessicaAvatar()
        {
            if (_database == null || _database.Dialogues == null)
            {
                return null;
            }

            IReadOnlyList<DialogueNodeSO> dialogues = _database.Dialogues;
            for (int i = 0; i < dialogues.Count; i++)
            {
                if (dialogues[i] != null && dialogues[i].SenderAvatar != null)
                {
                    return dialogues[i].SenderAvatar;
                }
            }

            return null;
        }

        private enum MetricTone
        {
            Positive,
            Negative,
            Warning,
            Personal,
            Neutral
        }

        private static void SetMetricTone(VisualElement element, MetricTone tone)
        {
            if (element == null)
            {
                return;
            }

            element.RemoveFromClassList("tone-positive");
            element.RemoveFromClassList("tone-negative");
            element.RemoveFromClassList("tone-warning");
            element.RemoveFromClassList("tone-personal");
            element.RemoveFromClassList("tone-neutral");

            string targetClass = tone switch
            {
                MetricTone.Positive => "tone-positive",
                MetricTone.Negative => "tone-negative",
                MetricTone.Warning => "tone-warning",
                MetricTone.Personal => "tone-personal",
                _ => "tone-neutral"
            };
            element.AddToClassList(targetClass);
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
