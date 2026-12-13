using System;
using GameMarketSim.Core;

namespace GameMarketSim.Simulation
{
    /// <summary>
    /// Concrete outcome category when Chapter 1 ends in Victory or Game Over.
    /// Pure C# enum (no UnityEngine dependency).
    /// </summary>
    public enum ChapterOutcomeType
    {
        Victory = 0,
        Bankruptcy = 1,
        Eviction = 2,
        UnmetGoals = 3
    }

    /// <summary>
    /// Final publisher performance grade awarded at the end of Chapter 1 (A = highest, D = weakest).
    /// Pure C# enum (no UnityEngine dependency).
    /// </summary>
    public enum PublisherRank
    {
        A = 0,
        B = 1,
        C = 2,
        D = 3
    }

    /// <summary>
    /// Immutable summary DTO produced by <see cref="ChapterEvaluationService"/> for <c>ChapterEndPresenter</c>.
    /// Contains all pre-formatted Polish texts, outcome reasons, A/B/C/D rank details, Wynik Wydawcy breakdown,
    /// metrics, and Jessica epilogue. Pure C# class (no UnityEngine dependency).
    /// </summary>
    public sealed class ChapterEvaluationResult
    {
        public ChapterOutcomeType OutcomeType { get; }
        public bool IsVictory => OutcomeType == ChapterOutcomeType.Victory;
        public bool IsBestEndingBlocked { get; }

        public PublisherRank Rank { get; }
        public string RankLetter { get; }
        public string RankTitle { get; }
        public int CompositeScore { get; }
        public string ScoreBreakdownSummary { get; }

        public string HeaderTitle { get; }
        public string ChapterProgressLabel { get; }
        public string OutcomeHeadline { get; }
        public string OutcomeReasonDetail { get; }

        public int CompletedDayNumber { get; }
        public int TotalDays { get; }

        public int FinalCompanyCash { get; }
        public int TargetCompanyCash { get; }
        public bool IsCompanyCashGoalMet { get; }

        public int FinalPersonalCash { get; }
        public int FinalReputation { get; }

        public int FinalJessicaAffinity { get; }
        public string JessicaMoodLabel { get; }

        public int ProfitableGamesCount { get; }
        public int TotalOwnedGamesCount { get; }
        public int RequiredProfitableGames { get; }
        public bool IsProfitableGamesGoalMet { get; }

        public int UnpaidRentAmount { get; }
        public int UnpaidRentPeriods { get; }
        public bool IsRentSettled { get; }
        public string RentStatusSummary { get; }

        public int OwnedDecorationsCount { get; }
        public int TotalDecorationsCount { get; }

        public string JessicaEpilogueTitle { get; }
        public string JessicaEpilogueText { get; }

        public ChapterEvaluationResult(
            ChapterOutcomeType outcomeType,
            bool isBestEndingBlocked,
            PublisherRank rank,
            string rankLetter,
            string rankTitle,
            int compositeScore,
            string scoreBreakdownSummary,
            string headerTitle,
            string chapterProgressLabel,
            string outcomeHeadline,
            string outcomeReasonDetail,
            int completedDayNumber,
            int totalDays,
            int finalCompanyCash,
            int targetCompanyCash,
            bool isCompanyCashGoalMet,
            int finalPersonalCash,
            int finalReputation,
            int finalJessicaAffinity,
            string jessicaMoodLabel,
            int profitableGamesCount,
            int totalOwnedGamesCount,
            int requiredProfitableGames,
            bool isProfitableGamesGoalMet,
            int unpaidRentAmount,
            int unpaidRentPeriods,
            bool isRentSettled,
            string rentStatusSummary,
            int ownedDecorationsCount,
            int totalDecorationsCount,
            string jessicaEpilogueTitle,
            string jessicaEpilogueText)
        {
            OutcomeType = outcomeType;
            IsBestEndingBlocked = isBestEndingBlocked;
            Rank = rank;
            RankLetter = rankLetter ?? "D";
            RankTitle = rankTitle ?? string.Empty;
            CompositeScore = compositeScore;
            ScoreBreakdownSummary = scoreBreakdownSummary ?? string.Empty;
            HeaderTitle = headerTitle ?? string.Empty;
            ChapterProgressLabel = chapterProgressLabel ?? string.Empty;
            OutcomeHeadline = outcomeHeadline ?? string.Empty;
            OutcomeReasonDetail = outcomeReasonDetail ?? string.Empty;
            CompletedDayNumber = Math.Max(1, completedDayNumber);
            TotalDays = Math.Max(1, totalDays);
            FinalCompanyCash = finalCompanyCash;
            TargetCompanyCash = targetCompanyCash;
            IsCompanyCashGoalMet = isCompanyCashGoalMet;
            FinalPersonalCash = finalPersonalCash;
            FinalReputation = finalReputation;
            FinalJessicaAffinity = finalJessicaAffinity;
            JessicaMoodLabel = jessicaMoodLabel ?? string.Empty;
            ProfitableGamesCount = profitableGamesCount;
            TotalOwnedGamesCount = totalOwnedGamesCount;
            RequiredProfitableGames = requiredProfitableGames;
            IsProfitableGamesGoalMet = isProfitableGamesGoalMet;
            UnpaidRentAmount = unpaidRentAmount;
            UnpaidRentPeriods = unpaidRentPeriods;
            IsRentSettled = isRentSettled;
            RentStatusSummary = rentStatusSummary ?? string.Empty;
            OwnedDecorationsCount = ownedDecorationsCount;
            TotalDecorationsCount = totalDecorationsCount;
            JessicaEpilogueTitle = jessicaEpilogueTitle ?? string.Empty;
            JessicaEpilogueText = jessicaEpilogueText ?? string.Empty;
        }
    }

    /// <summary>
    /// Published whenever Chapter 1 concludes in Victory or Game Over (mid-chapter bankruptcy or Day 5 evaluation).
    /// </summary>
    public readonly struct ChapterEvaluatedEvent : IGameEvent
    {
        public readonly ChapterEvaluationResult Result;

        public ChapterEvaluatedEvent(ChapterEvaluationResult result)
        {
            Result = result;
        }
    }

    /// <summary>
    /// Published when an extraordinary company expense is applied outside shift simulation.
    /// Allows <see cref="ChapterEvaluationService"/> to trigger immediate bankruptcy if company cash drops below zero.
    /// </summary>
    public readonly struct CompanyExpenseAppliedEvent : IGameEvent
    {
        public readonly string Reason;
        public readonly int Amount;
        public readonly int RemainingCompanyCash;

        public CompanyExpenseAppliedEvent(string reason, int amount, int remainingCompanyCash)
        {
            Reason = reason ?? string.Empty;
            Amount = amount;
            RemainingCompanyCash = remainingCompanyCash;
        }
    }

    /// <summary>
    /// Published when the player restarts Chapter 1 from the end screen (or debug menu),
    /// resetting <see cref="GameSessionState"/>, desk decorations, and returning to Day 1 Office.
    /// </summary>
    public readonly struct SessionRestartedEvent : IGameEvent
    {
    }
}
