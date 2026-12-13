using System;
using System.Collections.Generic;
using System.Globalization;
using GameMarketSim.Core;
using GameMarketSim.Data;

namespace GameMarketSim.Simulation
{
    /// <summary>
    /// Pure C# economic simulation engine executing turn-based market calculations on "Zakończ zmianę",
    /// plus competitor offer poaching when advancing milestones.
    /// Strictly free of UnityEngine dependencies.
    /// </summary>
    public sealed class MarketSimulator
    {
        private const float DemandConversionFactor = 0.238f;
        private const float ServerCostPerActivePlayer = 1.15f;
        private const int MinMultiplayerRequiredBudget = 120;
        private const float MinHypeFactor = 0.55f;
        private const float HypeDecayPerShift = 0.86f;
        private const float DayThreeSlumpFallbackMultiplier = 0.75f;
        private const int CompetitorPoachDaysThreshold = 2;
        private const int DefaultOperatingOverhead = 1200;

        private static readonly string[] RivalCorporationNames =
        {
            "Goliath Interactive",
            "Titan Games Corp",
            "Apex Global Publishing"
        };

        private readonly GameSessionState _sessionState;
        private readonly GameDatabaseSO _database;
        private readonly EventBus _eventBus;

        public DailySimulationReport LastReport { get; private set; }

        public void ResetSession()
        {
            LastReport = null;
        }

        public MarketSimulator(GameSessionState sessionState, GameDatabaseSO database, EventBus eventBus)
        {
            _sessionState = sessionState ?? throw new ArgumentNullException(nameof(sessionState));
            _database = database ?? throw new ArgumentNullException(nameof(database));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        }

        /// <summary>
        /// Simulates sales, marketing boosts, patches, microtransactions, server load, player ratings,
        /// company cash, and publisher salary for the current milestone day.
        /// </summary>
        public DailySimulationReport SimulateCurrentDay()
        {
            GameBalanceConfigSO config = _database.BalanceConfig;
            int milestoneIndex = _sessionState.CurrentMilestoneIndex;
            int totalDays = Math.Max(1, _database.Milestones.Count);
            MilestoneSO milestone = _database.GetMilestone(milestoneIndex);

            int dayNumber = milestone != null ? milestone.DayNumber : milestoneIndex + 1;
            string dateLabel = milestone != null ? milestone.DateLabel : $"Dzień {dayNumber}";
            string milestoneTitle = milestone != null ? milestone.Title : "Zmiana wydawnicza";
            bool isSaleEvent = milestone != null && milestone.IsSaleEvent;

            float marketMultiplier = ResolveMarketDemandMultiplier(milestone, config);
            string marketConditionLabel = BuildMarketConditionLabel(isSaleEvent, marketMultiplier);

            bool hasOverworkBoost = _sessionState.NextDayOverworkSalesBoost;
            _sessionState.NextDayOverworkSalesBoost = false;

            int previousCompanyCash = _sessionState.CompanyCash;
            int previousPersonalCash = _sessionState.PersonalCash;
            int previousReputation = _sessionState.Reputation;

            IReadOnlyList<OwnedGameRuntime> ownedGames = _sessionState.OwnedGames;
            var entries = new List<GameDailyReportEntry>(ownedGames.Count);

            int totalUnitsSold = 0;
            int totalGrossRevenue = 0;
            int totalServerExpenses = 0;
            int gamesNetRevenue = 0;
            int totalReputationDelta = 0;
            bool anyServerCrashed = false;

            for (int i = 0; i < ownedGames.Count; i++)
            {
                OwnedGameRuntime game = ownedGames[i];
                if (game?.Offer == null)
                {
                    continue;
                }

                GameDailyReportEntry entry = SimulateSingleGame(
                    _sessionState,
                    game,
                    config,
                    isSaleEvent,
                    marketMultiplier,
                    hasOverworkBoost,
                    previousReputation,
                    out int gameReputationDelta);

                if (entry.ServerStatus == ServerHealthStatus.Crashed)
                {
                    anyServerCrashed = true;
                    _sessionState.TotalServerCrashesCount++;
                }
                else if (entry.ServerStatus == ServerHealthStatus.Overloaded)
                {
                    _sessionState.TotalServerOverloadsCount++;
                }

                entries.Add(entry);
                totalUnitsSold += entry.UnitsSold;
                totalGrossRevenue += entry.GrossRevenue;
                totalServerExpenses += entry.ServerExpense;
                gamesNetRevenue += entry.ShiftNetProfit;
                totalReputationDelta += gameReputationDelta;
            }

            int playerSalary = config != null ? Math.Max(0, config.PlayerSalary) : 800;
            int operatingOverhead = config != null && config.OperatingOverheadPerMilestone > 0
                ? config.OperatingOverheadPerMilestone
                : DefaultOperatingOverhead;
            int companyNetChange = gamesNetRevenue - operatingOverhead - playerSalary;

            _sessionState.CompanyCash = previousCompanyCash + companyNetChange;
            _sessionState.PersonalCash = previousPersonalCash + playerSalary;
            _sessionState.Reputation = Math.Clamp(
                previousReputation + Math.Clamp(totalReputationDelta, -14, 10),
                0,
                100);

            _sessionState.LastShiftWasToughDay =
                anyServerCrashed ||
                marketMultiplier < 0.90f ||
                companyNetChange < 0;

            int profitableGamesCount = _sessionState.CountProfitableGames();
            int requiredProfitableGames = config != null ? config.RequiredProfitableGames : 2;
            int targetCompanyCash = config != null ? config.TargetCompanyCash : 25000;

            var report = new DailySimulationReport(
                milestoneIndex: milestoneIndex,
                dayNumber: dayNumber,
                totalDays: totalDays,
                dateLabel: dateLabel,
                milestoneTitle: milestoneTitle,
                isSaleEvent: isSaleEvent,
                effectiveMarketMultiplier: marketMultiplier,
                marketConditionLabel: marketConditionLabel,
                gameEntries: entries,
                totalUnitsSold: totalUnitsSold,
                totalGrossRevenue: totalGrossRevenue,
                totalServerExpenses: totalServerExpenses,
                gamesNetRevenue: gamesNetRevenue,
                playerSalary: playerSalary,
                operatingOverhead: operatingOverhead,
                companyNetChange: companyNetChange,
                previousCompanyCash: previousCompanyCash,
                newCompanyCash: _sessionState.CompanyCash,
                previousPersonalCash: previousPersonalCash,
                newPersonalCash: _sessionState.PersonalCash,
                previousReputation: previousReputation,
                newReputation: _sessionState.Reputation,
                profitableGamesCount: profitableGamesCount,
                requiredProfitableGames: requiredProfitableGames,
                targetCompanyCash: targetCompanyCash);

            LastReport = report;

            _eventBus.Publish(new DailyReportGeneratedEvent(report));
            _eventBus.Publish(new SessionStateChangedEvent());

            return report;
        }

        /// <summary>
        /// Advances the campaign calendar to the next milestone day, evaluates competitor poaching for
        /// offers left unpurchased for 2 consecutive days, updates rent due, and broadcasts events.
        /// </summary>
        public int AdvanceToNextMilestone()
        {
            int totalMilestones = Math.Max(1, _database.Milestones.Count);
            int previousIndex = _sessionState.CurrentMilestoneIndex;
            int nextIndex = (previousIndex + 1) % totalMilestones;

            _sessionState.UsedAggressiveMtxToday = _sessionState.HasAnyAggressiveMtxActive();

            // Advance milestone first so inbox messages created for poached offers carry the new morning's date.
            _sessionState.CurrentMilestoneIndex = nextIndex;

            MilestoneSO nextMilestone = _database.GetMilestone(nextIndex);
            if (nextMilestone != null && nextMilestone.RentDueAmount > 0)
            {
                _sessionState.CurrentRentOwed += nextMilestone.RentDueAmount;
            }

            int dayNumber = nextMilestone != null ? nextMilestone.DayNumber : nextIndex + 1;

            if (nextIndex > previousIndex)
            {
                EvaluateCompetitorPoachingForPreviousDay(previousIndex, dayNumber);
            }

            _eventBus.Publish(new MilestoneAdvancedEvent(previousIndex, nextIndex, dayNumber));
            _eventBus.Publish(new SessionStateChangedEvent());

            return nextIndex;
        }

        private void EvaluateCompetitorPoachingForPreviousDay(int completedMilestoneIndex, int newDayNumber)
        {
            IReadOnlyList<GameOfferSO> allOffers = _database.GameOffers;
            if (allOffers == null)
            {
                return;
            }

            for (int i = 0; i < allOffers.Count; i++)
            {
                GameOfferSO offer = allOffers[i];
                if (offer == null || string.IsNullOrEmpty(offer.Id))
                {
                    continue;
                }

                // Only count offers that were unlocked and sitting unpurchased on the market during the completed day.
                if (offer.UnlockMilestoneIndex > completedMilestoneIndex ||
                    _sessionState.HasOwnedGame(offer.Id) ||
                    _sessionState.IsOfferPoached(offer.Id))
                {
                    continue;
                }

                int daysIgnored = _sessionState.IncrementOfferUnpurchasedDays(offer.Id);
                if (daysIgnored >= CompetitorPoachDaysThreshold)
                {
                    _sessionState.MarkOfferPoached(offer.Id);
                    string rivalName = RivalCorporationNames[(i + completedMilestoneIndex) % RivalCorporationNames.Length];

                    _eventBus.Publish(new CompetitorPoachedOfferEvent(
                        offer.Id,
                        offer.Title,
                        offer.DeveloperName,
                        offer.LicenseCost,
                        newDayNumber,
                        rivalName));
                }
            }
        }

        private static GameDailyReportEntry SimulateSingleGame(
            GameSessionState sessionState,
            OwnedGameRuntime game,
            GameBalanceConfigSO config,
            bool isSaleEvent,
            float marketMultiplier,
            bool hasOverworkBoost,
            int companyReputation,
            out int reputationDelta)
        {
            GameOfferSO offer = game.Offer;
            int previousRating = game.CurrentRating;
            int defaultPrice = config != null ? Math.Max(5, config.DefaultGamePrice) : 20;
            int suggestedPrice = offer.SuggestedPrice > 0 ? offer.SuggestedPrice : defaultPrice;
            int priceUsed = Math.Max(1, game.CurrentPrice);

            bool hadMarketingThisShift = game.MarketingActiveThisShift;
            game.MarketingActiveThisShift = false;

            float marketingMultiplier = hadMarketingThisShift
                ? (isSaleEvent ? 1.36f : 1.30f)
                : 1.0f;
            float overworkMultiplier = hasOverworkBoost ? 1.18f : 1.0f;

            float priceRatio = (float)priceUsed / suggestedPrice;
            float priceElasticity = CalculatePriceElasticity(priceRatio);
            float ratingFactor = 0.55f + (previousRating / 100f) * 0.65f;
            float reputationFactor = 0.80f + (companyReputation / 100f) * 0.40f;
            float hypeFactor = Math.Clamp(game.HypeDecay, MinHypeFactor, 1.35f);

            float rawOrganicUnits =
                offer.BaseDemand *
                DemandConversionFactor *
                hypeFactor *
                marketMultiplier *
                marketingMultiplier *
                overworkMultiplier *
                priceElasticity *
                ratingFactor *
                reputationFactor;

            int potentialUnits = Math.Max(0, (int)Math.Round(rawOrganicUnits, MidpointRounding.AwayFromZero));
            if (offer.BaseDemand > 0 && priceRatio < 2.6f && potentialUnits == 0)
            {
                potentialUnits = 1;
            }

            float retention = isSaleEvent ? 0.60f : 0.45f;

            int unitsSold;
            int activePlayers;
            int allocatedBudget = offer.IsMultiplayer ? Math.Max(0, game.ServerBudget) : 0;
            int requiredServerBudget = 0;
            int serverExpense = 0;
            int ratingDelta;
            ServerHealthStatus serverStatus;
            string statusMessage;
            reputationDelta = 0;

            if (offer.IsMultiplayer)
            {
                int rawConcurrentLoad = Math.Max(
                    24,
                    (int)Math.Round(potentialUnits * 2.1f + game.ActivePlayers * retention, MidpointRounding.AwayFromZero));

                // Patch & optimization cuts server load by 30%.
                float serverLoadFactor = game.IsPatched ? 0.70f : 1.0f;
                int effectiveServerLoad = Math.Max(
                    18,
                    (int)Math.Round(rawConcurrentLoad * serverLoadFactor, MidpointRounding.AwayFromZero));

                int rawRequired = (int)Math.Ceiling((effectiveServerLoad * ServerCostPerActivePlayer) / 10.0) * 10;
                requiredServerBudget = Math.Clamp(
                    rawRequired,
                    MinMultiplayerRequiredBudget,
                    PublisherActionsService.MaxServerBudget);

                serverExpense = allocatedBudget;
                float coverage = requiredServerBudget > 0
                    ? (float)allocatedBudget / requiredServerBudget
                    : 1f;

                if (coverage < 0.60f)
                {
                    serverStatus = ServerHealthStatus.Crashed;
                    float crashFactor = 0.32f + 0.28f * Math.Clamp(coverage / 0.60f, 0f, 1f);
                    unitsSold = (int)Math.Round(potentialUnits * crashFactor, MidpointRounding.AwayFromZero);
                    activePlayers = Math.Max(6, (int)Math.Round(rawConcurrentLoad * 0.40f, MidpointRounding.AwayFromZero));
                    ratingDelta = -18 + (priceRatio >= 1.50f ? -3 : 0);
                    reputationDelta = -4;
                    statusMessage =
                        $"AWARIA SERWERÓW! Budżet {FormatUsd(allocatedBudget)} (wymagane ok. {FormatUsd(requiredServerBudget)}) — spadek oceny i sprzedaży";
                }
                else if (coverage < 1.0f)
                {
                    serverStatus = ServerHealthStatus.Overloaded;
                    float overloadFactor = 0.68f + 0.27f * Math.Clamp((coverage - 0.60f) / 0.40f, 0f, 1f);
                    unitsSold = (int)Math.Round(potentialUnits * overloadFactor, MidpointRounding.AwayFromZero);
                    activePlayers = Math.Max(12, (int)Math.Round(rawConcurrentLoad * 0.78f, MidpointRounding.AwayFromZero));
                    ratingDelta = (game.IsPatched ? -5 : -8) + (priceRatio >= 1.50f ? -3 : 0);
                    reputationDelta = -2;
                    statusMessage =
                        $"Przeciążenie serwerów (wymagane ok. {FormatUsd(requiredServerBudget)}) — opóźnienia obniżyły ocenę";
                }
                else
                {
                    serverStatus = ServerHealthStatus.Stable;
                    float stabilityBoost = coverage >= 1.25f ? 1.08f : 1.04f;
                    unitsSold = (int)Math.Round(potentialUnits * stabilityBoost, MidpointRounding.AwayFromZero);
                    activePlayers = (int)Math.Round(rawConcurrentLoad * stabilityBoost, MidpointRounding.AwayFromZero);

                    int baseRatingGain = (coverage >= 1.25f ? 5 : 4) + (game.IsPatched ? 1 : 0);
                    int priceRatingAdj = priceRatio >= 1.60f ? -7 : (priceRatio >= 1.30f ? -3 : (priceRatio <= 0.85f ? 1 : 0));
                    ratingDelta = baseRatingGain + priceRatingAdj;
                    reputationDelta = priceRatio >= 1.60f ? -1 : 2;

                    if (priceRatio >= 1.50f)
                    {
                        statusMessage = "Stabilne serwery, lecz zawyżona cena mocno ograniczyła sprzedaż";
                    }
                    else if (isSaleEvent)
                    {
                        statusMessage = "Stabilne serwery + premia wyprzedaży — wzrost oceny graczy";
                    }
                    else if (marketMultiplier < 0.90f)
                    {
                        statusMessage = "Stabilne serwery utrzymały graczy mimo spadku popytu";
                    }
                    else
                    {
                        statusMessage = "Stabilne serwery online — wzrost oceny graczy";
                    }
                }
            }
            else
            {
                serverStatus = ServerHealthStatus.NotApplicable;
                unitsSold = potentialUnits;
                activePlayers = Math.Max(
                    0,
                    (int)Math.Round(unitsSold * 1.35f + game.ActivePlayers * retention * 0.80f, MidpointRounding.AwayFromZero));

                int patchBonus = game.IsPatched ? 1 : 0;

                if (priceRatio >= 1.60f)
                {
                    ratingDelta = -5 + patchBonus;
                    reputationDelta = -1;
                    statusMessage = "Zawyżona cena gry mocno obcięła sprzedaż i ocenę graczy";
                }
                else if (priceRatio >= 1.30f)
                {
                    ratingDelta = -2 + patchBonus;
                    statusMessage = "Wysoka cena ograniczyła liczbę sprzedanych kopii";
                }
                else if (isSaleEvent)
                {
                    ratingDelta = (priceRatio <= 1.0f ? 3 : 2) + patchBonus;
                    reputationDelta = 1;
                    statusMessage = "Premia sezonowej wyprzedaży — wysoki ruch kupujących!";
                }
                else if (marketMultiplier < 0.90f)
                {
                    ratingDelta = (priceRatio <= 0.90f ? 2 : 0) + patchBonus;
                    statusMessage = priceRatio <= 0.90f
                        ? "Obniżka ceny złagodziła rynkowy spadek zainteresowania"
                        : "Spadek zainteresowania na rynku obniżył sprzedaż";
                }
                else if (priceRatio <= 0.85f)
                {
                    ratingDelta = 3 + patchBonus;
                    reputationDelta = 1;
                    statusMessage = "Atrakcyjna cena przyciągnęła wielu nowych graczy";
                }
                else
                {
                    ratingDelta = 1 + patchBonus;
                    reputationDelta = offer.QualityScore >= 75 ? 1 : 0;
                    statusMessage = "Stabilna sprzedaż katalogowa i pozytywny odbiór";
                }
            }

            if (hadMarketingThisShift)
            {
                reputationDelta += 1;
                statusMessage += " • Kampania marketingowa zwiększyła popyt";
            }

            int grossRevenue = unitsSold * priceUsed;

            if (game.AggressiveMicrotransactionsEnabled)
            {
                int mtxBonus = Math.Max(450, (int)Math.Round(grossRevenue * 0.42f, MidpointRounding.AwayFromZero));
                grossRevenue += mtxBonus;
                ratingDelta -= 14;
                reputationDelta -= 4;
                sessionState.EthicsScore -= 8;
                sessionState.AggressiveMtxPenaltyPoints += 4;
                sessionState.UsedAggressiveMtxToday = true;
                sessionState.JessicaUpsetByMtx = true;
                statusMessage += $" • Mikropłatności: +{FormatUsd(mtxBonus)}, lecz fala negatywnych recenzji!";
            }

            int shiftNetProfit = grossRevenue - serverExpense;

            game.ActivePlayers = activePlayers;
            game.TotalUnitsSold += unitsSold;
            game.TotalRevenue += grossRevenue;
            game.TotalServerCost += serverExpense;
            game.CurrentRating = Math.Clamp(previousRating + ratingDelta, 0, 100);
            game.HypeDecay = Math.Max(MinHypeFactor, game.HypeDecay * HypeDecayPerShift);

            return new GameDailyReportEntry(
                offerId: game.OfferId,
                gameTitle: offer.Title,
                isMultiplayer: offer.IsMultiplayer,
                priceUsed: priceUsed,
                suggestedPrice: suggestedPrice,
                unitsSold: unitsSold,
                activePlayers: game.ActivePlayers,
                grossRevenue: grossRevenue,
                serverBudgetAllocated: allocatedBudget,
                requiredServerBudget: requiredServerBudget,
                serverExpense: serverExpense,
                shiftNetProfit: shiftNetProfit,
                cumulativeNetProfit: game.NetProfit,
                isCumulativeProfitable: game.IsProfitable,
                previousRating: previousRating,
                newRating: game.CurrentRating,
                serverStatus: serverStatus,
                statusMessage: statusMessage);
        }

        private static float CalculatePriceElasticity(float priceRatio)
        {
            if (priceRatio <= 1.0f)
            {
                return Math.Clamp(1.0f + (1.0f - priceRatio) * 0.90f, 1.0f, 1.70f);
            }

            if (priceRatio <= 1.20f)
            {
                return (float)Math.Pow(1.0 / priceRatio, 1.15);
            }

            double baseAtThreshold = Math.Pow(1.0 / 1.20, 1.15);
            double excessRatio = priceRatio / 1.20;
            double steepPenalty = baseAtThreshold * Math.Pow(1.0 / excessRatio, 2.85);
            return Math.Max(0.02f, (float)steepPenalty);
        }

        private static float ResolveMarketDemandMultiplier(MilestoneSO milestone, GameBalanceConfigSO config)
        {
            if (milestone == null)
            {
                return 1f;
            }

            float multiplier = milestone.DemandMultiplier;

            if (Math.Abs(multiplier - 1f) < 0.001f &&
                (milestone.Index == 2 ||
                 (!string.IsNullOrEmpty(milestone.Title) &&
                  milestone.Title.IndexOf("Spadek", StringComparison.OrdinalIgnoreCase) >= 0)))
            {
                multiplier = DayThreeSlumpFallbackMultiplier;
            }

            if (milestone.IsSaleEvent)
            {
                float saleBoost = config != null ? Math.Max(1f, config.SaleEventDemandMultiplier) : 1.25f;
                multiplier *= saleBoost;
            }

            return Math.Max(0.1f, multiplier);
        }

        private static string BuildMarketConditionLabel(bool isSaleEvent, float effectiveMultiplier)
        {
            int pct = (int)Math.Round((effectiveMultiplier - 1f) * 100f, MidpointRounding.AwayFromZero);
            if (isSaleEvent)
            {
                return $"SEZONOWA WYPRZEDAŻ (+{Math.Max(0, pct)}% popytu)";
            }

            if (pct < -3)
            {
                return $"SPADEK ZAINTERESOWANIA ({pct}% popytu)";
            }

            if (pct > 3)
            {
                return $"WZROST RYNKU (+{pct}% popytu)";
            }

            return "STANDARDOWY POPYT (100%)";
        }

        private static string FormatUsd(int amount)
        {
            return $"${amount.ToString("N0", CultureInfo.InvariantCulture)}";
        }
    }
}
