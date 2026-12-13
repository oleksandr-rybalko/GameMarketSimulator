using GameMarketSim.Core;
using GameMarketSim.Data;

namespace GameMarketSim.Simulation
{
    /// <summary>
    /// Outcome codes for <see cref="PublisherActionsService.TryBuyGameLicense(string)"/>.
    /// </summary>
    public enum LicensePurchaseResult
    {
        Success = 0,
        InvalidOffer = 1,
        OfferLocked = 2,
        AlreadyOwned = 3,
        InsufficientFunds = 4,
        PoachedByCompetitor = 5
    }

    /// <summary>
    /// Tactical actions available on each owned game card in the Office portfolio.
    /// </summary>
    public enum GameTacticalActionType
    {
        MarketingCampaign = 0,
        PatchOptimization = 1,
        ToggleAggressiveMicrotransactions = 2
    }

    public enum GameActionResult
    {
        Success = 0,
        GameNotFound = 1,
        AlreadyApplied = 2,
        InsufficientFunds = 3
    }

    /// <summary>
    /// Published when the player purchases an indie game publishing license in the Office phase.
    /// </summary>
    public readonly struct GameLicensePurchasedEvent : IGameEvent
    {
        public readonly string OfferId;
        public readonly string GameTitle;
        public readonly int LicenseCost;
        public readonly int RemainingCompanyCash;

        public GameLicensePurchasedEvent(string offerId, string gameTitle, int licenseCost, int remainingCompanyCash)
        {
            OfferId = offerId;
            GameTitle = gameTitle;
            LicenseCost = licenseCost;
            RemainingCompanyCash = remainingCompanyCash;
        }
    }

    /// <summary>
    /// Published when an owned game's store price or server budget changes.
    /// </summary>
    public readonly struct GameSettingsUpdatedEvent : IGameEvent
    {
        public readonly string OfferId;
        public readonly int CurrentPrice;
        public readonly int ServerBudget;

        public GameSettingsUpdatedEvent(string offerId, int currentPrice, int serverBudget)
        {
            OfferId = offerId;
            CurrentPrice = currentPrice;
            ServerBudget = serverBudget;
        }
    }

    /// <summary>
    /// Published when a tactical game action (Marketing, Patch, or Aggressive Microtransactions toggle) executes.
    /// </summary>
    public readonly struct GameActionExecutedEvent : IGameEvent
    {
        public readonly string OfferId;
        public readonly string GameTitle;
        public readonly GameTacticalActionType ActionType;
        public readonly int CashDelta;
        public readonly bool IsToggleEnabled;
        public readonly int RemainingCompanyCash;

        public GameActionExecutedEvent(
            string offerId,
            string gameTitle,
            GameTacticalActionType actionType,
            int cashDelta,
            bool isToggleEnabled,
            int remainingCompanyCash)
        {
            OfferId = offerId ?? string.Empty;
            GameTitle = gameTitle ?? string.Empty;
            ActionType = actionType;
            CashDelta = cashDelta;
            IsToggleEnabled = isToggleEnabled;
            RemainingCompanyCash = remainingCompanyCash;
        }
    }

    /// <summary>
    /// Published when a rival mega-corporation poaches an indie license left unpurchased for 2 consecutive days.
    /// </summary>
    public readonly struct CompetitorPoachedOfferEvent : IGameEvent
    {
        public readonly string OfferId;
        public readonly string GameTitle;
        public readonly string DeveloperName;
        public readonly int LicenseCost;
        public readonly int DayNumber;
        public readonly string RivalCorporationName;

        public CompetitorPoachedOfferEvent(
            string offerId,
            string gameTitle,
            string developerName,
            int licenseCost,
            int dayNumber,
            string rivalCorporationName)
        {
            OfferId = offerId ?? string.Empty;
            GameTitle = gameTitle ?? string.Empty;
            DeveloperName = developerName ?? string.Empty;
            LicenseCost = licenseCost;
            DayNumber = dayNumber;
            RivalCorporationName = rivalCorporationName ?? "Goliath Interactive";
        }
    }

    /// <summary>
    /// Published when a new email arrives in the Office Inbox (Poczta).
    /// </summary>
    public readonly struct InboxMessageAddedEvent : IGameEvent
    {
        public readonly string MessageId;
        public readonly EmailCategory Category;
        public readonly string Subject;
        public readonly int UnreadCount;
        public readonly bool PlayNotificationSound;

        public InboxMessageAddedEvent(
            string messageId,
            EmailCategory category,
            string subject,
            int unreadCount,
            bool playNotificationSound)
        {
            MessageId = messageId ?? string.Empty;
            Category = category;
            Subject = subject ?? string.Empty;
            UnreadCount = unreadCount;
            PlayNotificationSound = playNotificationSound;
        }
    }

    /// <summary>
    /// Published when general session state (milestone, balances, or full reset) changes and UI views should refresh.
    /// </summary>
    public readonly struct SessionStateChangedEvent : IGameEvent
    {
    }

    /// <summary>
    /// Published immediately after <see cref="MarketSimulator"/> finishes calculating the current shift's P&amp;L report.
    /// </summary>
    public readonly struct DailyReportGeneratedEvent : IGameEvent
    {
        public readonly DailySimulationReport Report;

        public DailyReportGeneratedEvent(DailySimulationReport report)
        {
            Report = report;
        }
    }

    /// <summary>
    /// Published when the session advances from one milestone day to the next.
    /// </summary>
    public readonly struct MilestoneAdvancedEvent : IGameEvent
    {
        public readonly int PreviousMilestoneIndex;
        public readonly int NewMilestoneIndex;
        public readonly int DayNumber;

        public MilestoneAdvancedEvent(int previousMilestoneIndex, int newMilestoneIndex, int dayNumber)
        {
            PreviousMilestoneIndex = previousMilestoneIndex;
            NewMilestoneIndex = newMilestoneIndex;
            DayNumber = dayNumber;
        }
    }
}
