using UnityEngine;

namespace GameMarketSim.Data
{
    /// <summary>
    /// Immutable balance configuration for a campaign session (Chapter 1 MVP slice).
    /// Populated by Tools/Game Market Simulator/2. Generate MVP Data Assets.
    /// </summary>
    [CreateAssetMenu(fileName = "GameBalanceConfig", menuName = "Game Market Simulator/Balance Config")]
    public sealed class GameBalanceConfigSO : ScriptableObject
    {
        [Header("Starting Finances")]
        [SerializeField] private int startingCompanyCash = 10000;
        [SerializeField] private int startingPersonalCash = 1200;
        [SerializeField] private int personalSalaryPerMilestone = 800;
        [SerializeField] private int operatingOverheadPerMilestone = 1200;

        [Header("Chapter 1 Victory Conditions")]
        [SerializeField] private int targetCompanyCash = 25000;
        [SerializeField] private int requiredProfitableGames = 2;

        [Header("Starting Parameters")]
        [SerializeField, Range(0, 100)] private int startingReputation = 50;
        [SerializeField, Range(0, 100)] private int startingJessicaAffinity = 60;
        [SerializeField] private int defaultGamePrice = 20;
        [SerializeField] private float saleEventDemandMultiplier = 1.25f;

        public int StartingCompanyCash => startingCompanyCash;
        public int StartingPersonalCash => startingPersonalCash;
        public int PersonalSalaryPerMilestone => personalSalaryPerMilestone;
        public int PlayerSalary => personalSalaryPerMilestone;
        public int OperatingOverheadPerMilestone => operatingOverheadPerMilestone;
        public int TargetCompanyCash => targetCompanyCash;
        public int RequiredProfitableGames => requiredProfitableGames;
        public int StartingReputation => startingReputation;
        public int StartingJessicaAffinity => startingJessicaAffinity;
        public int DefaultGamePrice => defaultGamePrice;
        public float SaleEventDemandMultiplier => saleEventDemandMultiplier;
    }
}
