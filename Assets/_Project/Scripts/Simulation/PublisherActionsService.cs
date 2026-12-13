using System;
using GameMarketSim.Core;
using GameMarketSim.Data;

namespace GameMarketSim.Simulation
{
    /// <summary>
    /// Pure C# domain service executing daytime publisher commands: purchasing indie game licenses,
    /// adjusting per-game pricing and multiplayer server budgets, and triggering tactical game actions
    /// (Marketing Campaign, Patch &amp; Optimization, and Aggressive Microtransactions toggle).
    /// Strictly free of UnityEngine dependencies.
    /// </summary>
    public sealed class PublisherActionsService
    {
        public const int MinGamePrice = 5;
        public const int MaxGamePrice = 60;
        public const int MinServerBudget = 0;
        public const int MaxServerBudget = 2000;

        public const int MarketingCampaignCost = 1000;
        public const int PatchOptimizationCost = 800;
        public const int AggressiveMtxSignOnRevenue = 950;
        public const int PatchImmediateRatingBoost = 8;
        public const int AggressiveMtxImmediateRatingDrop = 12;

        private readonly GameSessionState _sessionState;
        private readonly GameDatabaseSO _database;
        private readonly EventBus _eventBus;

        public PublisherActionsService(GameSessionState sessionState, GameDatabaseSO database, EventBus eventBus)
        {
            _sessionState = sessionState ?? throw new ArgumentNullException(nameof(sessionState));
            _database = database ?? throw new ArgumentNullException(nameof(database));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        }

        public bool CanAffordOffer(GameOfferSO offer)
        {
            return offer != null && _sessionState.CompanyCash >= offer.LicenseCost;
        }

        public bool CanPurchaseOffer(GameOfferSO offer)
        {
            return offer != null &&
                   offer.UnlockMilestoneIndex <= _sessionState.CurrentMilestoneIndex &&
                   !_sessionState.HasOwnedGame(offer.Id) &&
                   !_sessionState.IsOfferPoached(offer.Id) &&
                   _sessionState.CompanyCash >= offer.LicenseCost;
        }

        public LicensePurchaseResult TryBuyGameLicense(string offerId)
        {
            GameOfferSO offer = _database.GetOfferById(offerId);
            return TryBuyGameLicense(offer);
        }

        public LicensePurchaseResult TryBuyGameLicense(GameOfferSO offer)
        {
            if (offer == null || string.IsNullOrEmpty(offer.Id))
            {
                return LicensePurchaseResult.InvalidOffer;
            }

            if (offer.UnlockMilestoneIndex > _sessionState.CurrentMilestoneIndex)
            {
                return LicensePurchaseResult.OfferLocked;
            }

            if (_sessionState.IsOfferPoached(offer.Id))
            {
                return LicensePurchaseResult.PoachedByCompetitor;
            }

            if (_sessionState.HasOwnedGame(offer.Id))
            {
                return LicensePurchaseResult.AlreadyOwned;
            }

            if (_sessionState.CompanyCash < offer.LicenseCost)
            {
                return LicensePurchaseResult.InsufficientFunds;
            }

            int fallbackPrice = _database.BalanceConfig != null ? _database.BalanceConfig.DefaultGamePrice : 20;
            int rawInitialPrice = offer.SuggestedPrice > 0 ? offer.SuggestedPrice : fallbackPrice;
            int initialPrice = Math.Clamp(rawInitialPrice, MinGamePrice, MaxGamePrice);

            _sessionState.CompanyCash -= offer.LicenseCost;

            var ownedGame = new OwnedGameRuntime(offer, initialPrice, initialServerBudget: 0);
            _sessionState.AddOwnedGame(ownedGame);

            _eventBus.Publish(new GameLicensePurchasedEvent(
                offer.Id,
                offer.Title,
                offer.LicenseCost,
                _sessionState.CompanyCash));

            return LicensePurchaseResult.Success;
        }

        public bool SetGamePrice(string offerId, int newPrice)
        {
            OwnedGameRuntime ownedGame = _sessionState.FindOwnedGame(offerId);
            if (ownedGame == null)
            {
                return false;
            }

            int clampedPrice = Math.Clamp(newPrice, MinGamePrice, MaxGamePrice);
            if (ownedGame.CurrentPrice == clampedPrice)
            {
                return false;
            }

            ownedGame.CurrentPrice = clampedPrice;
            _eventBus.Publish(new GameSettingsUpdatedEvent(
                ownedGame.OfferId,
                ownedGame.CurrentPrice,
                ownedGame.ServerBudget));
            return true;
        }

        public bool SetServerBudget(string offerId, int newBudget)
        {
            OwnedGameRuntime ownedGame = _sessionState.FindOwnedGame(offerId);
            if (ownedGame == null || ownedGame.Offer == null || !ownedGame.Offer.IsMultiplayer)
            {
                return false;
            }

            int clampedBudget = Math.Clamp(newBudget, MinServerBudget, MaxServerBudget);
            if (ownedGame.ServerBudget == clampedBudget)
            {
                return false;
            }

            ownedGame.ServerBudget = clampedBudget;
            _eventBus.Publish(new GameSettingsUpdatedEvent(
                ownedGame.OfferId,
                ownedGame.CurrentPrice,
                ownedGame.ServerBudget));
            return true;
        }

        // ------------------------------------------------------------------ Tactical Game Actions (Step 7)

        /// <summary>
        /// Runs a $1,000 marketing campaign for an owned game, strongly boosting its market demand
        /// (with an extra synergy multiplier during seasonal sales). Once per shift per game.
        /// </summary>
        public GameActionResult TryRunMarketingCampaign(string offerId)
        {
            OwnedGameRuntime ownedGame = _sessionState.FindOwnedGame(offerId);
            if (ownedGame?.Offer == null)
            {
                return GameActionResult.GameNotFound;
            }

            if (ownedGame.MarketingActiveThisShift)
            {
                return GameActionResult.AlreadyApplied;
            }

            if (_sessionState.CompanyCash < MarketingCampaignCost)
            {
                return GameActionResult.InsufficientFunds;
            }

            _sessionState.CompanyCash -= MarketingCampaignCost;
            ownedGame.MarketingActiveThisShift = true;
            ownedGame.MarketingCampaignsCount++;
            ownedGame.HypeDecay = Math.Min(1.35f, ownedGame.HypeDecay + 0.24f);

            _eventBus.Publish(new GameActionExecutedEvent(
                ownedGame.OfferId,
                ownedGame.Offer.Title,
                GameTacticalActionType.MarketingCampaign,
                -MarketingCampaignCost,
                isToggleEnabled: true,
                _sessionState.CompanyCash));
            _eventBus.Publish(new SessionStateChangedEvent());

            return GameActionResult.Success;
        }

        /// <summary>
        /// Funds an $800 patch &amp; optimization update: immediately boosts player rating (+8%)
        /// and permanently cuts multiplayer server load by 30%.
        /// </summary>
        public GameActionResult TryApplyPatchOptimization(string offerId)
        {
            OwnedGameRuntime ownedGame = _sessionState.FindOwnedGame(offerId);
            if (ownedGame?.Offer == null)
            {
                return GameActionResult.GameNotFound;
            }

            if (ownedGame.IsPatched)
            {
                return GameActionResult.AlreadyApplied;
            }

            if (_sessionState.CompanyCash < PatchOptimizationCost)
            {
                return GameActionResult.InsufficientFunds;
            }

            _sessionState.CompanyCash -= PatchOptimizationCost;
            ownedGame.IsPatched = true;
            ownedGame.CurrentRating = Math.Clamp(ownedGame.CurrentRating + PatchImmediateRatingBoost, 0, 100);
            _sessionState.Reputation = Math.Clamp(_sessionState.Reputation + 2, 0, 100);

            _eventBus.Publish(new GameActionExecutedEvent(
                ownedGame.OfferId,
                ownedGame.Offer.Title,
                GameTacticalActionType.PatchOptimization,
                -PatchOptimizationCost,
                isToggleEnabled: true,
                _sessionState.CompanyCash));
            _eventBus.Publish(new SessionStateChangedEvent());

            return GameActionResult.Success;
        }

        /// <summary>
        /// Toggles predatory microtransactions ON/OFF on an owned game.
        /// First activation grants an immediate monetization cash boost (+$950) and +42% shift revenue while active,
        /// at the cost of heavy player review bombing, Wynik Wydawcy penalty points, and Jessica's disapproval.
        /// </summary>
        public GameActionResult ToggleAggressiveMicrotransactions(string offerId)
        {
            OwnedGameRuntime ownedGame = _sessionState.FindOwnedGame(offerId);
            if (ownedGame?.Offer == null)
            {
                return GameActionResult.GameNotFound;
            }

            bool nextState = !ownedGame.AggressiveMicrotransactionsEnabled;
            ownedGame.AggressiveMicrotransactionsEnabled = nextState;

            int cashDelta = 0;
            if (nextState)
            {
                ownedGame.EverUsedAggressiveMtx = true;
                _sessionState.UsedAggressiveMtxToday = true;
                _sessionState.JessicaUpsetByMtx = true;

                if (!ownedGame.HasGrantedMtxLaunchBonus)
                {
                    ownedGame.HasGrantedMtxLaunchBonus = true;
                    cashDelta = AggressiveMtxSignOnRevenue;
                    _sessionState.CompanyCash += cashDelta;
                    ownedGame.TotalRevenue += cashDelta;
                    ownedGame.CurrentRating = Math.Clamp(ownedGame.CurrentRating - AggressiveMtxImmediateRatingDrop, 0, 100);
                    _sessionState.Reputation = Math.Clamp(_sessionState.Reputation - 5, 0, 100);
                    _sessionState.EthicsScore = Math.Clamp(_sessionState.EthicsScore - 15, 0, 100);
                    _sessionState.AggressiveMtxPenaltyPoints += 8;
                }
            }

            _eventBus.Publish(new GameActionExecutedEvent(
                ownedGame.OfferId,
                ownedGame.Offer.Title,
                GameTacticalActionType.ToggleAggressiveMicrotransactions,
                cashDelta,
                isToggleEnabled: nextState,
                _sessionState.CompanyCash));
            _eventBus.Publish(new SessionStateChangedEvent());

            return GameActionResult.Success;
        }
    }
}
