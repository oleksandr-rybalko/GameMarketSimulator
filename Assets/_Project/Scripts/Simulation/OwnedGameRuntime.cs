using System;
using GameMarketSim.Data;

namespace GameMarketSim.Simulation
{
    /// <summary>
    /// Mutable runtime state of a single game license owned and operated by the player's publishing house.
    /// Pure C# class (no UnityEngine namespace dependency).
    /// </summary>
    [Serializable]
    public sealed class OwnedGameRuntime
    {
        private int _currentRating;
        private float _hypeDecay;

        public string OfferId { get; private set; }
        public GameOfferSO Offer { get; private set; }
        public int LicenseCostPaid { get; private set; }
        public int CurrentPrice { get; set; }
        public int ServerBudget { get; set; }
        public int ActivePlayers { get; set; }
        public int TotalUnitsSold { get; set; }
        public int TotalRevenue { get; set; }
        public int TotalServerCost { get; set; }

        // Tactical development & monetization state (Step 7)
        public bool MarketingActiveThisShift { get; set; }
        public int MarketingCampaignsCount { get; set; }
        public bool IsPatched { get; set; }
        public bool AggressiveMicrotransactionsEnabled { get; set; }
        public bool EverUsedAggressiveMtx { get; set; }
        public bool HasGrantedMtxLaunchBonus { get; set; }

        public int CurrentRating
        {
            get => _currentRating;
            set => _currentRating = Math.Clamp(value, 0, 100);
        }

        public float HypeDecay
        {
            get => _hypeDecay;
            set => _hypeDecay = Math.Max(0f, value);
        }

        public int NetProfit => TotalRevenue - LicenseCostPaid - TotalServerCost;
        public bool IsProfitable => NetProfit > 0;

        public OwnedGameRuntime(GameOfferSO offer, int initialPrice, int initialServerBudget = 0)
        {
            if (offer == null)
            {
                throw new ArgumentNullException(nameof(offer));
            }

            Offer = offer;
            OfferId = offer.Id;
            LicenseCostPaid = offer.LicenseCost;
            CurrentPrice = Math.Max(1, initialPrice);
            ServerBudget = Math.Max(0, initialServerBudget);
            ActivePlayers = 0;
            TotalUnitsSold = 0;
            TotalRevenue = 0;
            TotalServerCost = 0;
            CurrentRating = offer.QualityScore;
            HypeDecay = 1f;

            MarketingActiveThisShift = false;
            MarketingCampaignsCount = 0;
            IsPatched = false;
            AggressiveMicrotransactionsEnabled = false;
            EverUsedAggressiveMtx = false;
            HasGrantedMtxLaunchBonus = false;
        }
    }
}
