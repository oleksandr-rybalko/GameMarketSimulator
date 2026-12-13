using System;
using System.Collections.Generic;

namespace GameMarketSim.Simulation
{
    /// <summary>
    /// Server infrastructure health state for a game during a simulated shift.
    /// Pure C# enum (no UnityEngine dependency).
    /// </summary>
    public enum ServerHealthStatus
    {
        NotApplicable = 0,
        Stable = 1,
        Overloaded = 2,
        Crashed = 3
    }

    /// <summary>
    /// Per-game breakdown produced by <see cref="MarketSimulator"/> for the financial P&amp;L report.
    /// Pure C# DTO (no UnityEngine dependency).
    /// </summary>
    public sealed class GameDailyReportEntry
    {
        public string OfferId { get; }
        public string GameTitle { get; }
        public bool IsMultiplayer { get; }
        public int PriceUsed { get; }
        public int SuggestedPrice { get; }
        public int UnitsSold { get; }
        public int ActivePlayers { get; }
        public int GrossRevenue { get; }
        public int ServerBudgetAllocated { get; }
        public int RequiredServerBudget { get; }
        public int ServerExpense { get; }
        public int ShiftNetProfit { get; }
        public int CumulativeNetProfit { get; }
        public bool IsCumulativeProfitable { get; }
        public int PreviousRating { get; }
        public int NewRating { get; }
        public int RatingDelta => NewRating - PreviousRating;
        public ServerHealthStatus ServerStatus { get; }
        public string StatusMessage { get; }

        public GameDailyReportEntry(
            string offerId,
            string gameTitle,
            bool isMultiplayer,
            int priceUsed,
            int suggestedPrice,
            int unitsSold,
            int activePlayers,
            int grossRevenue,
            int serverBudgetAllocated,
            int requiredServerBudget,
            int serverExpense,
            int shiftNetProfit,
            int cumulativeNetProfit,
            bool isCumulativeProfitable,
            int previousRating,
            int newRating,
            ServerHealthStatus serverStatus,
            string statusMessage)
        {
            OfferId = offerId ?? string.Empty;
            GameTitle = gameTitle ?? string.Empty;
            IsMultiplayer = isMultiplayer;
            PriceUsed = priceUsed;
            SuggestedPrice = suggestedPrice;
            UnitsSold = unitsSold;
            ActivePlayers = activePlayers;
            GrossRevenue = grossRevenue;
            ServerBudgetAllocated = serverBudgetAllocated;
            RequiredServerBudget = requiredServerBudget;
            ServerExpense = serverExpense;
            ShiftNetProfit = shiftNetProfit;
            CumulativeNetProfit = cumulativeNetProfit;
            IsCumulativeProfitable = isCumulativeProfitable;
            PreviousRating = previousRating;
            NewRating = newRating;
            ServerStatus = serverStatus;
            StatusMessage = statusMessage ?? string.Empty;
        }
    }

    /// <summary>
    /// Full turn-based P&amp;L report generated when the player ends an office shift.
    /// Pure C# DTO (no UnityEngine dependency).
    /// </summary>
    public sealed class DailySimulationReport
    {
        public int MilestoneIndex { get; }
        public int DayNumber { get; }
        public int TotalDays { get; }
        public string DateLabel { get; }
        public string MilestoneTitle { get; }
        public bool IsSaleEvent { get; }
        public float EffectiveMarketMultiplier { get; }
        public string MarketConditionLabel { get; }
        public IReadOnlyList<GameDailyReportEntry> GameEntries { get; }

        public int TotalUnitsSold { get; }
        public int TotalGrossRevenue { get; }
        public int TotalServerExpenses { get; }
        public int GamesNetRevenue { get; }
        public int PlayerSalary { get; }
        public int OperatingOverhead { get; }
        public int CompanyNetChange { get; }

        public int PreviousCompanyCash { get; }
        public int NewCompanyCash { get; }
        public int PreviousPersonalCash { get; }
        public int NewPersonalCash { get; }
        public int PreviousReputation { get; }
        public int NewReputation { get; }
        public int ReputationDelta => NewReputation - PreviousReputation;

        public int ProfitableGamesCount { get; }
        public int RequiredProfitableGames { get; }
        public int TargetCompanyCash { get; }

        public DailySimulationReport(
            int milestoneIndex,
            int dayNumber,
            int totalDays,
            string dateLabel,
            string milestoneTitle,
            bool isSaleEvent,
            float effectiveMarketMultiplier,
            string marketConditionLabel,
            IReadOnlyList<GameDailyReportEntry> gameEntries,
            int totalUnitsSold,
            int totalGrossRevenue,
            int totalServerExpenses,
            int gamesNetRevenue,
            int playerSalary,
            int operatingOverhead,
            int companyNetChange,
            int previousCompanyCash,
            int newCompanyCash,
            int previousPersonalCash,
            int newPersonalCash,
            int previousReputation,
            int newReputation,
            int profitableGamesCount,
            int requiredProfitableGames,
            int targetCompanyCash)
        {
            MilestoneIndex = milestoneIndex;
            DayNumber = dayNumber;
            TotalDays = Math.Max(1, totalDays);
            DateLabel = dateLabel ?? string.Empty;
            MilestoneTitle = milestoneTitle ?? string.Empty;
            IsSaleEvent = isSaleEvent;
            EffectiveMarketMultiplier = effectiveMarketMultiplier;
            MarketConditionLabel = marketConditionLabel ?? string.Empty;
            GameEntries = gameEntries ?? Array.Empty<GameDailyReportEntry>();
            TotalUnitsSold = totalUnitsSold;
            TotalGrossRevenue = totalGrossRevenue;
            TotalServerExpenses = totalServerExpenses;
            GamesNetRevenue = gamesNetRevenue;
            PlayerSalary = playerSalary;
            OperatingOverhead = operatingOverhead;
            CompanyNetChange = companyNetChange;
            PreviousCompanyCash = previousCompanyCash;
            NewCompanyCash = newCompanyCash;
            PreviousPersonalCash = previousPersonalCash;
            NewPersonalCash = newPersonalCash;
            PreviousReputation = previousReputation;
            NewReputation = newReputation;
            ProfitableGamesCount = profitableGamesCount;
            RequiredProfitableGames = requiredProfitableGames;
            TargetCompanyCash = targetCompanyCash;
        }
    }
}
