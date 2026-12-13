using System;
using System.Collections.Generic;
using System.Globalization;
using GameMarketSim.Core;
using GameMarketSim.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameMarketSim.UI
{
    /// <summary>
    /// Compact Hybrid C end-of-day firm summary presenter (<c>DailyReportView.uxml</c>).
    /// Displays strictly firm metrics (day result, compact 1-line-per-game table, server costs, updated firm budget)
    /// with zero personal finance or bureaucratic filler text.
    /// </summary>
    public sealed class DailyReportPresenter : MonoBehaviour
    {
        private const string HiddenClassName = "hidden";

        [SerializeField] private UIDocument uiDocument;
        [SerializeField] private VisualTreeAsset gameRowTemplate;

        private EventBus _eventBus;
        private GameStateMachine _stateMachine;
        private MarketSimulator _marketSimulator;
        private DailySimulationReport _latestReport;

        private VisualElement _documentRoot;
        private VisualElement _backdrop;
        private VisualElement _modalRoot;

        private Label _titleLabel;
        private Label _companyNetValueLabel;
        private VisualElement _emptyStateBox;
        private ScrollView _gamesScroll;
        private Label _serversValueLabel;
        private Label _overheadLabel;
        private Label _salaryLabel;
        private Label _prevCashValueLabel;
        private Label _companyCashValueLabel;
        private Button _goToApartmentButton;

        private bool _isBound;
        private bool _pendingBind;

        public void Initialize(
            EventBus eventBus,
            GameStateMachine stateMachine,
            MarketSimulator marketSimulator)
        {
            Unbind();

            _eventBus = eventBus;
            _stateMachine = stateMachine;
            _marketSimulator = marketSimulator;
            _latestReport = marketSimulator?.LastReport;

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

            _backdrop = root.Q<VisualElement>("report-backdrop");
            _modalRoot = root.Q<VisualElement>("report-modal");

            _titleLabel = root.Q<Label>("report-title-label");
            _companyNetValueLabel = root.Q<Label>("summary-company-net-value");
            _emptyStateBox = root.Q<VisualElement>("report-empty-state");
            _gamesScroll = root.Q<ScrollView>("report-games-scroll");
            _serversValueLabel = root.Q<Label>("summary-servers-value");
            _overheadLabel = root.Q<Label>("summary-overhead-label");
            _salaryLabel = root.Q<Label>("summary-salary-label");
            _prevCashValueLabel = root.Q<Label>("summary-prev-cash-value");
            _companyCashValueLabel = root.Q<Label>("summary-company-cash-value");
            _goToApartmentButton = root.Q<Button>("go-to-apartment-button");

            if (_backdrop == null || _modalRoot == null || _titleLabel == null || _gamesScroll == null || _goToApartmentButton == null)
            {
                Debug.LogError("[DailyReportPresenter] Required UXML elements are missing in DailyReportView.uxml.", this);
                return;
            }

            _gamesScroll.mode = ScrollViewMode.Vertical;
            _gamesScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _gamesScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;

            _goToApartmentButton.text = "Wróć do domu (Wieczór)";
            _goToApartmentButton.clicked += HandleGoToApartmentClicked;
            _eventBus.Subscribe<DailyReportGeneratedEvent>(HandleReportGenerated);
            _eventBus.Subscribe<PhaseChangedEvent>(HandlePhaseChanged);

            _isBound = true;

            if (_latestReport == null && _marketSimulator != null)
            {
                _latestReport = _marketSimulator.LastReport;
            }

            if (_latestReport != null)
            {
                RenderReport(_latestReport);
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

            if (_goToApartmentButton != null)
            {
                _goToApartmentButton.clicked -= HandleGoToApartmentClicked;
            }

            if (_eventBus != null)
            {
                _eventBus.Unsubscribe<DailyReportGeneratedEvent>(HandleReportGenerated);
                _eventBus.Unsubscribe<PhaseChangedEvent>(HandlePhaseChanged);
            }

            _documentRoot = null;
            _backdrop = null;
            _modalRoot = null;
            _goToApartmentButton = null;
            _isBound = false;
        }

        private void HandleReportGenerated(DailyReportGeneratedEvent reportEvent)
        {
            _latestReport = reportEvent.Report;
            if (_isBound && _latestReport != null)
            {
                RenderReport(_latestReport);
            }
        }

        private void HandlePhaseChanged(PhaseChangedEvent phaseChanged)
        {
            UpdateVisibility(phaseChanged.Current);
        }

        private void HandleGoToApartmentClicked()
        {
            if (_stateMachine == null)
            {
                return;
            }

            Debug.Log("[DailyReportPresenter] Zamknięto podsumowanie dnia -> przejście do wieczoru.", this);
            _stateMachine.TransitionTo(GamePhase.Evening);
        }

        private void UpdateVisibility(GamePhase phase)
        {
            bool visible = phase == GamePhase.DayReport;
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
        }

        private void RenderReport(DailySimulationReport report)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            _titleLabel.text = $"DZIEŃ {report.DayNumber} / {report.TotalDays} • PODSUMOWANIE";

            if (_companyNetValueLabel != null)
            {
                _companyNetValueLabel.text = $"WYNIK DNIA: {FormatSignedCurrency(report.CompanyNetChange, forcePlusForZero: true)}";
                ApplyValueTone(_companyNetValueLabel, report.CompanyNetChange < 0 ? -1 : 1);
            }

            RebuildGameRows(report.GameEntries);

            if (_serversValueLabel != null)
            {
                string serverCostStr = $"${Math.Abs(report.TotalServerExpenses).ToString("N0", inv)}";
                _serversValueLabel.text = $"*Przychód gier uwzględnia już koszty serwerów: -{serverCostStr}";
            }

            if (_overheadLabel != null)
            {
                string overheadStr = $"${Math.Abs(report.OperatingOverhead).ToString("N0", inv)}";
                _overheadLabel.text = $"Zespół i biuro: -{overheadStr}";
            }

            if (_salaryLabel != null)
            {
                string salaryStr = $"${Math.Abs(report.PlayerSalary).ToString("N0", inv)}";
                _salaryLabel.text = $"Pensja wydawcy: -{salaryStr}";
            }

            if (_prevCashValueLabel != null)
            {
                _prevCashValueLabel.text = $"Poprzedni budżet: {FormatCurrency(report.PreviousCompanyCash)}";
            }

            if (_companyCashValueLabel != null)
            {
                _companyCashValueLabel.text = $"Budżet firmy: {FormatCurrency(report.NewCompanyCash)}";
            }
        }

        private void RebuildGameRows(IReadOnlyList<GameDailyReportEntry> entries)
        {
            _gamesScroll.Clear();

            int count = entries != null ? entries.Count : 0;
            bool hasGames = count > 0;

            SetElementVisible(_emptyStateBox, !hasGames);
            SetElementVisible(_gamesScroll, hasGames);

            if (!hasGames)
            {
                return;
            }

            if (gameRowTemplate == null)
            {
                Debug.LogError("[DailyReportPresenter] DailyReportGameRowTemplate reference is missing.", this);
                return;
            }

            CultureInfo inv = CultureInfo.InvariantCulture;

            for (int i = 0; i < count; i++)
            {
                GameDailyReportEntry entry = entries[i];
                TemplateContainer row = gameRowTemplate.Instantiate();
                row.style.flexShrink = 0f;

                SetLabelText(row, "row-game-title", entry.GameTitle);
                SetLabelText(row, "row-units-label", $"{entry.UnitsSold.ToString("N0", inv)} szt.");

                Label profitLabel = row.Q<Label>("row-net-profit-label");
                if (profitLabel != null)
                {
                    profitLabel.text = FormatSignedCurrency(entry.ShiftNetProfit, forcePlusForZero: true);
                    ApplyValueTone(profitLabel, entry.ShiftNetProfit < 0 ? -1 : 1);
                }

                Label ratingLabel = row.Q<Label>("row-rating-label");
                if (ratingLabel != null)
                {
                    ratingLabel.text = $"Ocena: {entry.NewRating}% ({FormatSignedInt(entry.RatingDelta, "%")})";
                }

                _gamesScroll.Add(row);
            }
        }

        private static void ApplyValueTone(VisualElement element, int signSource)
        {
            if (element == null)
            {
                return;
            }

            element.RemoveFromClassList("value-positive");
            element.RemoveFromClassList("value-negative");
            element.AddToClassList(signSource < 0 ? "value-negative" : "value-positive");
        }

        private static void SetLabelText(VisualElement parent, string name, string value)
        {
            Label label = parent.Q<Label>(name);
            if (label != null)
            {
                label.text = value;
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

        private static string FormatSignedCurrency(int amount, bool forcePlusForZero)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            if (amount > 0)
            {
                return $"+${amount.ToString("N0", inv)}";
            }

            if (amount < 0)
            {
                return $"-${Math.Abs(amount).ToString("N0", inv)}";
            }

            return forcePlusForZero ? "+$0" : "$0";
        }

        private static string FormatSignedInt(int delta, string suffix)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            if (delta > 0)
            {
                return $"+{delta.ToString(inv)}{suffix}";
            }

            return $"{delta.ToString(inv)}{suffix}";
        }
    }
}
