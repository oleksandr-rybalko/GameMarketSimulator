using System;
using System.Globalization;
using GameMarketSim.Core;
using GameMarketSim.Data;

namespace GameMarketSim.Simulation
{
    /// <summary>
    /// Pure C# domain service responsible for:
    /// 1) Immediate critical loss detection when company cash drops below $0 (<c>Bankructwo wydawnictwa</c>),
    /// 2) Final Chapter 1 evaluation at the end of Day 5 evening (Eviction, Victory, or Unmet Quarterly Goals),
    /// 3) Transparent <c>Wynik Wydawcy</c> (0..100 pkt) and understandable <c>A / B / C / D</c> Publisher Rank,
    /// 4) Lore-accurate Jessica relationship epilogue (blocking best ending when affinity drops below 30%),
    /// 5) Full clean session restart back to Day 1 morning Office without reloading the Unity scene.
    /// Strictly free of UnityEngine dependencies.
    /// </summary>
    public sealed class ChapterEvaluationService : IDisposable
    {
        public const string VictoryHeaderText = "ZWYCIĘSTWO — ROZDZIAŁ 1 UKOŃCZONY!";
        public const string BittersweetVictoryHeaderText = "ZWYCIĘSTWO BIZNESOWE — SAMOTNY FINAŁ";
        public const string DefeatHeaderText = "KONIEC GRY — PORAŻKA";

        public const string VictoryHeadlineText = "Rozdział 1 ukończony — Pełny sukces wydawnictwa!";
        public const string BittersweetVictoryHeadlineText = "Cele firmy osiągnięte, lecz relacja z Jessicą rozpadła się";
        public const string BankruptcyHeadlineText = "Bankructwo wydawnictwa";
        public const string EvictionHeadlineText = "Eksmisja — nieopłacony czynsz";
        public const string UnmetGoalsHeadlineText = "Niespełnione cele pierwszego kwartału";

        private readonly GameSessionState _sessionState;
        private readonly GameDatabaseSO _database;
        private readonly EventBus _eventBus;
        private readonly GameStateMachine _stateMachine;
        private readonly MarketSimulator _marketSimulator;
        private bool _isSubscribed;

        public ChapterEvaluationResult LastEvaluation { get; private set; }

        public ChapterEvaluationService(
            GameSessionState sessionState,
            GameDatabaseSO database,
            EventBus eventBus,
            GameStateMachine stateMachine,
            MarketSimulator marketSimulator = null)
        {
            _sessionState = sessionState ?? throw new ArgumentNullException(nameof(sessionState));
            _database = database ?? throw new ArgumentNullException(nameof(database));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _stateMachine = stateMachine ?? throw new ArgumentNullException(nameof(stateMachine));
            _marketSimulator = marketSimulator;

            Subscribe();
        }

        public void Subscribe()
        {
            if (_isSubscribed)
            {
                return;
            }

            _eventBus.Subscribe<DailyReportGeneratedEvent>(HandleDailyReportGenerated);
            _eventBus.Subscribe<CompanyExpenseAppliedEvent>(HandleCompanyExpenseApplied);
            _isSubscribed = true;
        }

        public void Dispose()
        {
            if (!_isSubscribed)
            {
                return;
            }

            _eventBus.Unsubscribe<DailyReportGeneratedEvent>(HandleDailyReportGenerated);
            _eventBus.Unsubscribe<CompanyExpenseAppliedEvent>(HandleCompanyExpenseApplied);
            _isSubscribed = false;
        }

        public bool CheckAndTriggerBankruptcy(string customContext = null)
        {
            if (_sessionState.CompanyCash >= 0)
            {
                return false;
            }

            if (_stateMachine.CurrentPhase == GamePhase.GameOver ||
                _stateMachine.CurrentPhase == GamePhase.Victory)
            {
                return true;
            }

            string reasonDetail = string.IsNullOrWhiteSpace(customContext)
                ? $"Budżet firmy spadł poniżej zera ({FormatCurrency(_sessionState.CompanyCash)}) po rozliczeniu zmiany wydawniczej i kosztów utrzymania. Wydawnictwo utraciło płynność finansową i musiało ogłosić natychmiastową upadłość."
                : $"Budżet firmy spadł poniżej zera ({FormatCurrency(_sessionState.CompanyCash)}) — {customContext}. Wydawnictwo utraciło płynność finansową i ogłosiło upadłość.";

            ChapterEvaluationResult result = BuildEvaluationResult(
                outcomeType: ChapterOutcomeType.Bankruptcy,
                outcomeHeadline: BankruptcyHeadlineText,
                outcomeReasonDetail: reasonDetail,
                completedOnFinalEvening: false);

            FinalizeEvaluation(result, GamePhase.GameOver);
            return true;
        }

        public ChapterEvaluationResult EvaluateChapterEnd()
        {
            GameBalanceConfigSO config = _database.BalanceConfig;
            int targetCompanyCash = config != null ? config.TargetCompanyCash : 25000;
            int requiredProfitableGames = config != null ? config.RequiredProfitableGames : 2;
            int profitableGames = _sessionState.CountProfitableGames();

            // 1. Critical company insolvency check
            if (_sessionState.CompanyCash < 0)
            {
                string bankruptcyDetail =
                    $"Na koniec Dnia 5 budżet firmy wynosi {FormatCurrency(_sessionState.CompanyCash)} (poniżej $0). " +
                    "Wydawnictwo zakończyło kwartał niewypłacalnością i upadłością.";

                ChapterEvaluationResult bankruptcyResult = BuildEvaluationResult(
                    outcomeType: ChapterOutcomeType.Bankruptcy,
                    outcomeHeadline: BankruptcyHeadlineText,
                    outcomeReasonDetail: bankruptcyDetail,
                    completedOnFinalEvening: true);

                FinalizeEvaluation(bankruptcyResult, GamePhase.GameOver);
                return bankruptcyResult;
            }

            // 2. Personal eviction check
            bool hasUnpaidRent = _sessionState.CurrentRentOwed > 0 || _sessionState.UnpaidRentCount > 0;
            bool hasNegativePersonalAccount = _sessionState.PersonalCash < 0;

            if (hasUnpaidRent || hasNegativePersonalAccount)
            {
                string evictionDetail = BuildEvictionReasonDetail(
                    _sessionState.CurrentRentOwed,
                    _sessionState.UnpaidRentCount,
                    _sessionState.PersonalCash);

                ChapterEvaluationResult evictionResult = BuildEvaluationResult(
                    outcomeType: ChapterOutcomeType.Eviction,
                    outcomeHeadline: EvictionHeadlineText,
                    outcomeReasonDetail: evictionDetail,
                    completedOnFinalEvening: true);

                FinalizeEvaluation(evictionResult, GamePhase.GameOver);
                return evictionResult;
            }

            // 3. Chapter 1 Victory check
            bool hasTargetCapital = _sessionState.CompanyCash >= targetCompanyCash;
            bool hasRequiredGames = profitableGames >= requiredProfitableGames;

            if (hasTargetCapital && hasRequiredGames)
            {
                int surplus = _sessionState.CompanyCash - targetCompanyCash;
                string surplusNote = surplus > 0
                    ? $" (+{FormatCurrency(surplus)} ponad wymagany próg)"
                    : string.Empty;

                bool jessicaBlocked = _sessionState.HasJessicaDistanced ||
                                      _sessionState.JessicaAffinity < GameSessionState.JessicaDistancingThreshold;

                string headline = jessicaBlocked ? BittersweetVictoryHeadlineText : VictoryHeadlineText;
                string victoryDetail = jessicaBlocked
                    ? $"Cele finansowe kwartału zostały spełnione ({FormatCurrency(_sessionState.CompanyCash)} / {FormatCurrency(targetCompanyCash)}{surplusNote} oraz {profitableGames} {FormatPolishGamesNoun(profitableGames)}), " +
                      "jednak spadek relacji poniżej 30% sprawił, że Jessica odeszła — najlepsze zakończenie zostało zablokowane."
                    : $"Wszystkie cele pierwszego kwartału zostały zrealizowane! Zgromadzono budżet firmy {FormatCurrency(_sessionState.CompanyCash)} " +
                      $"z wymaganych {FormatCurrency(targetCompanyCash)}{surplusNote}, wypuszczono {profitableGames} " +
                      $"{FormatPolishGamesNoun(profitableGames)} (wymagane min. {requiredProfitableGames}) oraz terminowo uregulowano czynsz za mieszkanie.";

                ChapterEvaluationResult victoryResult = BuildEvaluationResult(
                    outcomeType: ChapterOutcomeType.Victory,
                    outcomeHeadline: headline,
                    outcomeReasonDetail: victoryDetail,
                    completedOnFinalEvening: true);

                FinalizeEvaluation(victoryResult, GamePhase.Victory);
                return victoryResult;
            }

            // 4. Unmet Chapter 1 goals at the end of Day 5
            string unmetDetail = BuildUnmetGoalsReasonDetail(
                _sessionState.CompanyCash,
                targetCompanyCash,
                hasTargetCapital,
                profitableGames,
                requiredProfitableGames,
                hasRequiredGames);

            ChapterEvaluationResult unmetResult = BuildEvaluationResult(
                outcomeType: ChapterOutcomeType.UnmetGoals,
                outcomeHeadline: UnmetGoalsHeadlineText,
                outcomeReasonDetail: unmetDetail,
                completedOnFinalEvening: true);

            FinalizeEvaluation(unmetResult, GamePhase.GameOver);
            return unmetResult;
        }

        /// <summary>
        /// Computes transparent <c>Wynik Wydawcy</c> (0..100 pkt) and understandable <c>A / B / C / D</c> grade
        /// from profit &amp; goals, average game ratings, server stability, timely rent, and ethical/MTX penalties.
        /// </summary>
        public static (PublisherRank Rank, string Letter, string Title, int Score, string Breakdown) CalculatePublisherRank(
            ChapterOutcomeType outcomeType,
            int companyCash,
            int targetCompanyCash,
            int reputation,
            int profitableGamesCount,
            int requiredProfitableGames,
            double averageGameRating,
            int ownedGamesCount,
            int serverCrashesCount,
            int serverOverloadsCount,
            bool isRentSettled,
            int totalOverdueRentIncidents,
            int aggressiveMtxPenaltyPoints,
            bool isBestEndingBlocked)
        {
            int safeTargetCash = Math.Max(1, targetCompanyCash);
            int safeRequiredGames = Math.Max(1, requiredProfitableGames);

            // 1. Profit & Portfolio Goals (0..45 pts): Capital (0..28) + Profitable Games (0..17)
            double capitalPoints = 0.0;
            if (companyCash > 0)
            {
                double baseRatio = Math.Clamp((double)companyCash / safeTargetCash, 0.0, 1.0);
                double bonusRatio = companyCash > safeTargetCash
                    ? Math.Clamp((double)(companyCash - safeTargetCash) / (safeTargetCash * 0.60), 0.0, 1.0)
                    : 0.0;
                capitalPoints = baseRatio * 22.0 + bonusRatio * 6.0;
            }

            double baseGamesRatio = Math.Clamp((double)profitableGamesCount / safeRequiredGames, 0.0, 1.0);
            int extraGames = Math.Max(0, profitableGamesCount - safeRequiredGames);
            double gamesPoints = baseGamesRatio * 13.0 + Math.Min(4.0, extraGames * 2.0);
            int profitPillar = (int)Math.Round(capitalPoints + gamesPoints, MidpointRounding.AwayFromZero);

            // 2. Average Game Rating & Publisher Reputation (0..25 pts)
            double avgRatingPts = ownedGamesCount > 0 ? Math.Clamp(averageGameRating, 0.0, 100.0) * 0.15 : 0.0;
            double repPts = Math.Clamp(reputation, 0, 100) * 0.10;
            int ratingPillar = (int)Math.Round(avgRatingPts + repPts, MidpointRounding.AwayFromZero);

            // 3. Server Stability (0..15 pts)
            int baseServerPts = ownedGamesCount > 0 ? 15 : 8;
            int serverPillar = Math.Clamp(baseServerPts - serverCrashesCount * 5 - serverOverloadsCount * 2, 0, 15);

            // 4. Timely Rent Settlement (0..15 pts)
            int rentPillar = isRentSettled
                ? Math.Clamp(15 - totalOverdueRentIncidents * 6, 0, 15)
                : 0;

            // 5. Penalties (Mikropłatności & zaległości)
            int totalPenalties = Math.Max(0, aggressiveMtxPenaltyPoints) + (!isRentSettled ? 5 : 0);

            int compositeScore = Math.Clamp(
                profitPillar + ratingPillar + serverPillar + rentPillar - totalPenalties,
                0,
                100);

            PublisherRank rank;
            if (outcomeType == ChapterOutcomeType.Bankruptcy)
            {
                rank = PublisherRank.D;
            }
            else if (outcomeType != ChapterOutcomeType.Victory)
            {
                // On defeat (eviction or unmet goals), cap maximum rank at C.
                rank = compositeScore >= 52 ? PublisherRank.C : PublisherRank.D;
            }
            else
            {
                if (compositeScore >= 78 && !isBestEndingBlocked)
                {
                    rank = PublisherRank.A;
                }
                else if (compositeScore >= 62)
                {
                    rank = PublisherRank.B;
                }
                else if (compositeScore >= 45)
                {
                    rank = PublisherRank.C;
                }
                else
                {
                    rank = PublisherRank.D;
                }
            }

            string letter = rank switch
            {
                PublisherRank.A => "A",
                PublisherRank.B => "B",
                PublisherRank.C => "C",
                _ => "D"
            };

            string title = rank switch
            {
                PublisherRank.A => "Wizjoner Rynku Indie",
                PublisherRank.B => "Uznany Wydawca",
                PublisherRank.C => "Solidny Debiutant",
                _ => "Wydawca na Zakręcie"
            };

            string breakdown =
                $"Zysk: +{profitPillar} | Oceny: +{ratingPillar} | Serwery: +{serverPillar} | Czynsz: +{rentPillar} | Kary: -{totalPenalties}";

            return (rank, letter, title, compositeScore, breakdown);
        }

        public void RestartChapter()
        {
            LastEvaluation = null;
            _sessionState.Reset(_database);
            _marketSimulator?.ResetSession();

            _eventBus.Publish(new SessionRestartedEvent());
            _eventBus.Publish(new SessionStateChangedEvent());
            _stateMachine.ForcePhase(GamePhase.Office);
        }

        // ------------------------------------------------------------------ Debug / Testing Helpers

        public void ApplyDebugCompanyCashDelta(int delta, string reason)
        {
            _sessionState.CompanyCash += delta;
            _eventBus.Publish(new SessionStateChangedEvent());

            if (delta < 0)
            {
                _eventBus.Publish(new CompanyExpenseAppliedEvent(
                    string.IsNullOrWhiteSpace(reason) ? "dodatkowe wydatki operacyjne firmy" : reason,
                    Math.Abs(delta),
                    _sessionState.CompanyCash));
            }
        }

        public void FastForwardToFinalMilestoneEvening()
        {
            int totalMilestones = Math.Max(1, _database.Milestones.Count);
            int finalIndex = totalMilestones - 1;
            int previousIndex = _sessionState.CurrentMilestoneIndex;

            if (previousIndex < finalIndex)
            {
                for (int i = previousIndex + 1; i <= finalIndex; i++)
                {
                    MilestoneSO skipped = _database.GetMilestone(i);
                    if (skipped != null && skipped.RentDueAmount > 0)
                    {
                        int alreadyPaid = _sessionState.GetPaidRentForMilestone(i);
                        int unpaidPortion = Math.Max(0, skipped.RentDueAmount - alreadyPaid);
                        if (unpaidPortion > 0)
                        {
                            _sessionState.CurrentRentOwed += unpaidPortion;
                            if (i < finalIndex)
                            {
                                _sessionState.UnpaidRentCount++;
                                _sessionState.TotalOverdueRentIncidents++;
                            }
                        }
                    }
                }

                _sessionState.CurrentMilestoneIndex = finalIndex;
                MilestoneSO finalMilestone = _database.GetMilestone(finalIndex);
                int dayNumber = finalMilestone != null ? finalMilestone.DayNumber : finalIndex + 1;
                _eventBus.Publish(new MilestoneAdvancedEvent(previousIndex, finalIndex, dayNumber));
            }

            _eventBus.Publish(new SessionStateChangedEvent());
            _stateMachine.ForcePhase(GamePhase.Evening);
        }

        // ------------------------------------------------------------------ Event Handlers & Builders

        private void HandleDailyReportGenerated(DailyReportGeneratedEvent reportEvent)
        {
            CheckAndTriggerBankruptcy();
        }

        private void HandleCompanyExpenseApplied(CompanyExpenseAppliedEvent expenseEvent)
        {
            CheckAndTriggerBankruptcy(expenseEvent.Reason);
        }

        private void FinalizeEvaluation(ChapterEvaluationResult result, GamePhase targetPhase)
        {
            LastEvaluation = result;
            _eventBus.Publish(new ChapterEvaluatedEvent(result));
            _stateMachine.TransitionTo(targetPhase);
        }

        private ChapterEvaluationResult BuildEvaluationResult(
            ChapterOutcomeType outcomeType,
            string outcomeHeadline,
            string outcomeReasonDetail,
            bool completedOnFinalEvening)
        {
            GameBalanceConfigSO config = _database.BalanceConfig;
            int targetCompanyCash = config != null ? config.TargetCompanyCash : 25000;
            int requiredProfitableGames = config != null ? config.RequiredProfitableGames : 2;

            int totalDays = Math.Max(1, _database.Milestones.Count);
            MilestoneSO currentMilestone = _database.GetMilestone(_sessionState.CurrentMilestoneIndex);
            int completedDay = currentMilestone != null
                ? currentMilestone.DayNumber
                : Math.Clamp(_sessionState.CurrentMilestoneIndex + 1, 1, totalDays);

            int profitableGames = _sessionState.CountProfitableGames();
            int totalOwnedGames = _sessionState.OwnedGames.Count;
            double avgRating = _sessionState.CalculateAverageGameRating();
            int companyCash = _sessionState.CompanyCash;
            int personalCash = _sessionState.PersonalCash;
            int reputation = _sessionState.Reputation;
            int affinity = _sessionState.JessicaAffinity;
            bool isBestEndingBlocked = _sessionState.HasJessicaDistanced || affinity < GameSessionState.JessicaDistancingThreshold;
            string moodLabel = EveningService.GetRelationshipMoodLabel(affinity, _sessionState.HasJessicaDistanced);

            bool isCashGoalMet = companyCash >= targetCompanyCash;
            bool isGamesGoalMet = profitableGames >= requiredProfitableGames;

            int unpaidRentAmount = Math.Max(0, _sessionState.CurrentRentOwed);
            int unpaidRentPeriods = Math.Max(0, _sessionState.UnpaidRentCount);
            bool isRentSettled = unpaidRentAmount <= 0 && unpaidRentPeriods <= 0 && personalCash >= 0;
            string rentSummary = BuildRentStatusSummary(unpaidRentAmount, unpaidRentPeriods, personalCash);

            var rankData = CalculatePublisherRank(
                outcomeType: outcomeType,
                companyCash: companyCash,
                targetCompanyCash: targetCompanyCash,
                reputation: reputation,
                profitableGamesCount: profitableGames,
                requiredProfitableGames: requiredProfitableGames,
                averageGameRating: avgRating,
                ownedGamesCount: totalOwnedGames,
                serverCrashesCount: _sessionState.TotalServerCrashesCount,
                serverOverloadsCount: _sessionState.TotalServerOverloadsCount,
                isRentSettled: isRentSettled,
                totalOverdueRentIncidents: _sessionState.TotalOverdueRentIncidents,
                aggressiveMtxPenaltyPoints: _sessionState.AggressiveMtxPenaltyPoints,
                isBestEndingBlocked: isBestEndingBlocked);

            (string epilogueTitle, string epilogueText) = BuildJessicaEpilogue(
                outcomeType,
                affinity,
                isBestEndingBlocked);

            string headerTitle = outcomeType == ChapterOutcomeType.Victory
                ? (isBestEndingBlocked ? BittersweetVictoryHeaderText : VictoryHeaderText)
                : DefeatHeaderText;

            string chapterProgressLabel = completedOnFinalEvening
                ? $"Rozdział 1 • Podsumowanie kwartału (Dzień {completedDay} / {totalDays})"
                : $"Rozdział 1 • Sesja przerwana w Dniu {completedDay} / {totalDays}";

            int totalDecorations = _database.Decorations != null ? _database.Decorations.Count : 5;

            return new ChapterEvaluationResult(
                outcomeType: outcomeType,
                isBestEndingBlocked: isBestEndingBlocked,
                rank: rankData.Rank,
                rankLetter: rankData.Letter,
                rankTitle: rankData.Title,
                compositeScore: rankData.Score,
                scoreBreakdownSummary: rankData.Breakdown,
                headerTitle: headerTitle,
                chapterProgressLabel: chapterProgressLabel,
                outcomeHeadline: outcomeHeadline,
                outcomeReasonDetail: outcomeReasonDetail,
                completedDayNumber: completedDay,
                totalDays: totalDays,
                finalCompanyCash: companyCash,
                targetCompanyCash: targetCompanyCash,
                isCompanyCashGoalMet: isCashGoalMet,
                finalPersonalCash: personalCash,
                finalReputation: reputation,
                finalJessicaAffinity: affinity,
                jessicaMoodLabel: moodLabel,
                profitableGamesCount: profitableGames,
                totalOwnedGamesCount: totalOwnedGames,
                requiredProfitableGames: requiredProfitableGames,
                isProfitableGamesGoalMet: isGamesGoalMet,
                unpaidRentAmount: unpaidRentAmount,
                unpaidRentPeriods: unpaidRentPeriods,
                isRentSettled: isRentSettled,
                rentStatusSummary: rentSummary,
                ownedDecorationsCount: _sessionState.OwnedDecorIds.Count,
                totalDecorationsCount: totalDecorations,
                jessicaEpilogueTitle: epilogueTitle,
                jessicaEpilogueText: epilogueText);
        }

        private static string BuildEvictionReasonDetail(int unpaidRentAmount, int unpaidRentPeriods, int personalCash)
        {
            if (unpaidRentAmount > 0 || unpaidRentPeriods > 0)
            {
                int displayPeriods = Math.Max(1, unpaidRentPeriods);
                string periodsText = displayPeriods == 1
                    ? "1 nieopłacony okres czynszu"
                    : $"{displayPeriods} nieopłacone okresy czynszu";

                string amountPart = unpaidRentAmount > 0
                    ? $" na kwotę {FormatCurrency(unpaidRentAmount)}"
                    : string.Empty;

                return $"Zakończono Dzień 5 z zaległością za wynajmowane mieszkanie (ZALEGŁOŚĆ: {periodsText}{amountPart}). " +
                       "Właściciel lokalu wypowiedział umowę najmu w trybie natychmiastowym — bez dachu nad głową nie możesz dalej prowadzić wydawnictwa.";
            }

            return $"Konto osobiste spadło poniżej zera ({FormatCurrency(personalCash)}) na koniec Rozdziału 1. " +
                   "Utrata prywatnej płynności finansowej doprowadziła do eksmisji z mieszkania.";
        }

        private static string BuildUnmetGoalsReasonDetail(
            int companyCash,
            int targetCompanyCash,
            bool hasTargetCapital,
            int profitableGames,
            int requiredProfitableGames,
            bool hasRequiredGames)
        {
            int missingCash = Math.Max(0, targetCompanyCash - companyCash);
            int missingGames = Math.Max(0, requiredProfitableGames - profitableGames);

            if (!hasTargetCapital && !hasRequiredGames)
            {
                return $"Na koniec Dnia 5 zabrakło zarówno kapitału firmy (zgromadzono {FormatCurrency(companyCash)} z wymaganych {FormatCurrency(targetCompanyCash)} — brakuje {FormatCurrency(missingCash)}), " +
                       $"jak i odpowiedniej liczby rentownych premier w portfolio ({profitableGames} z {requiredProfitableGames} wymaganych — brakuje {missingGames}).";
            }

            if (!hasTargetCapital)
            {
                return $"Portfolio spełniło wymóg rentownych premier ({profitableGames} / {requiredProfitableGames}), lecz zabrakło kapitału firmy: " +
                       $"zgromadzono {FormatCurrency(companyCash)} wobec celu {FormatCurrency(targetCompanyCash)} (zabrakło {FormatCurrency(missingCash)}).";
            }

            return $"Budżet firmy osiągnął wymagany próg ({FormatCurrency(companyCash)} / {FormatCurrency(targetCompanyCash)}), lecz zabrakło rentownych gier w portfolio: " +
                   $"dodatni bilans netto wypracowano tylko dla {profitableGames} z {requiredProfitableGames} wymaganych tytułów.";
        }

        private static string BuildRentStatusSummary(int unpaidRentAmount, int unpaidRentPeriods, int personalCash)
        {
            if (unpaidRentAmount > 0 || unpaidRentPeriods > 0)
            {
                int periods = Math.Max(1, unpaidRentPeriods);
                return unpaidRentAmount > 0
                    ? $"ZALEGŁOŚĆ: {FormatCurrency(unpaidRentAmount)} ({periods} okr.)"
                    : $"ZALEGŁOŚĆ ({periods} okr.)";
            }

            if (personalCash < 0)
            {
                return $"Debet osobisty ({FormatCurrency(personalCash)})";
            }

            return "Opłacony (brak zaległości)";
        }

        private static (string Title, string Body) BuildJessicaEpilogue(
            ChapterOutcomeType outcomeType,
            int affinity,
            bool isBestEndingBlocked)
        {
            if (isBestEndingBlocked || affinity < GameSessionState.JessicaDistancingThreshold)
            {
                if (outcomeType == ChapterOutcomeType.Victory)
                {
                    return (
                        "Epilog z Jessicą — Samotny triumf (Najlepsze zakończenie zablokowane)",
                        "Twoje wydawnictwo zamknęło kwartał świetnym wynikiem, ale ciągłe zarywanie nocy lub agresywne mikropłatności zniszczyły Waszą więź. " +
                        "Jessica przestała odpisywać po zmianach w kawiarni, spakowała rękopis swojej powieści i pojechała motocyklem nad morze — świętujesz sukces w pustym mieszkaniu."
                    );
                }

                return (
                    "Epilog z Jessicą — Zerwany kontakt",
                    "Kryzys w pracy zbiegł się z rozpadem Waszej relacji (poniżej 30%). Jessica skupiła się na swojej książce, pracy baristki i małej Piance w swoim mieszkaniu, " +
                    "prosząc w ostatniej krótkiej wiadomości, byś przez dłuższy czas nie dzwonił."
                );
            }

            switch (outcomeType)
            {
                case ChapterOutcomeType.Eviction:
                    if (affinity >= 60)
                    {
                        return (
                            "Epilog z Jessicą — Nocny ratunek na motocyklu",
                            "Gdy właściciel Twojego mieszkania zażądał zwrotu kluczy za nieopłacony czynsz, Jessica podjechała pod Twój blok swoim motocyklem z drugim kaskiem. " +
                            "Zaprosiła Cię na kilka dni do swojej kawalerki, gdzie mała Pianka od razu wskoczyła na Twoją torbę, a Jessica przypomniała, że dom jest ważniejszy niż wykresy."
                        );
                    }

                    return (
                        "Epilog z Jessicą — Gorzka rozmowa przez telefon",
                        "Wiadomość o Twojej eksmisji za nieopłacone rachunki mocno podłamała Jessicę po jej długiej zmianie za barem w kawiarni. " +
                        "Zgodziła się przechować dwa kartony Twoich rzeczy u siebie, ale wyraźnie poprosiła o dystans, dopóki nie uporządkujesz życia."
                    );

                case ChapterOutcomeType.Bankruptcy:
                    if (affinity >= 60)
                    {
                        return (
                            "Epilog z Jessicą — Espresso i nowy rozdział w kawiarni",
                            "Wieczorem po zamknięciu upadłego biura Jessica zaprosiła Cię po godzinach do swojej kawiarni, zaparzyła podwójne espresso i pokazała zdjęcie śpiącej w jej mieszkaniu Pianki. " +
                            "„W mojej książce bohater też najpierw traci wszystko, zanim wygrywa” — uśmiechnęła się ciepło, trzymając Cię za rękę."
                        );
                    }

                    return (
                        "Epilog z Jessicą — Chłodny wieczór w osobnych mieszkaniach",
                        "Upadek zadłużonego wydawnictwa zostawił Cię z pustym kontem i zmęczeniem. Jessica napisała ze swojego mieszkania krótką wiadomość ze słowami otuchy, " +
                        "ale po tygodniach napięć żadne z Was nie miało dziś siły na spotkanie."
                    );

                case ChapterOutcomeType.Victory:
                    if (affinity >= 75)
                    {
                        return (
                            "Epilog z Jessicą — Nocna przejażdżka motocyklem i mruczenie Pianki (Najlepszy Finał!)",
                            "Zrealizowałeś cele finansowe wydawnictwa, nie tracąc serca ani czasu dla bliskich! Po zmianie w kawiarni Jessica zabrała Cię na nocną przejażdżkę swoim motocyklem nad Wisłę, " +
                            "a potem w jej mieszkaniu świętowaliście przy domowej szarlotce, czytając nowy rozdział jej książki z mruczącą na kolanach Pianką."
                        );
                    }

                    if (affinity >= 55)
                    {
                        return (
                            "Epilog z Jessicą — Wspólna kawa i ciepłe gratulacje",
                            "Jessica po zamknięciu kawiarni wysłała Ci nagranie głosowe z gratulacjami i zaprosiła Cię na weekend do siebie, obiecując przedstawić Ci wszystkie nowe sztuczki małej Pianki. " +
                            "Udało Ci się utrzymać zdrowy balans między rozwojem firmy a relacją na odległość dwóch dzielnic."
                        );
                    }

                    return (
                        "Epilog z Jessicą — Gratulacje przez ekran smartfona",
                        "Konto wydawnictwa świeci na zielono, lecz Jessica pogratulowała Ci jedynie krótką wiadomością ze swojego mieszkania. " +
                        "Przyznała, że cieszy się z Twojego sukcesu, ale ma nadzieję, że w kolejnym kwartale znajdziecie czas na prawdziwe spotkanie, a nie tylko szybkie SMS-y."
                    );

                default:
                    if (affinity >= 60)
                    {
                        return (
                            "Epilog z Jessicą — Otucha od baristki-pisarki",
                            "Choć zabrakło trochę do celów inwestorów, Jessica od razu zadzwoniła po swojej zmianie w kawiarni i wysłała Ci zabawne zdjęcie Pianki polującej na strony jej maszynopisu. " +
                            "„Teraz znasz już rynek od podszewki — następnym razem podpiszesz same hity!”"
                        );
                    }

                    return (
                        "Epilog z Jessicą — Zmęczenie po trudnym kwartale",
                        "Niespełnione cele kwartalne zablokowały ekspansję firmy, a stres odbił się też na Waszych wieczornych rozmowach. " +
                        "Jessica życzyła Ci dobrej nocy z drugiego końca miasta, prosząc, byś jutro wreszcie porządnie się wyspał."
                    );
            }
        }

        private static string FormatPolishGamesNoun(int count)
        {
            if (count == 1)
            {
                return "rentowną grę";
            }

            int mod10 = count % 10;
            int mod100 = count % 100;
            if (mod10 >= 2 && mod10 <= 4 && (mod100 < 12 || mod100 > 14))
            {
                return "rentowne gry";
            }

            return "rentownych gier";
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
