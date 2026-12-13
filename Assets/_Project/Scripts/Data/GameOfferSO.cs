using UnityEngine;

namespace GameMarketSim.Data
{
    /// <summary>
    /// Immutable template for an indie game publishing license offer arriving in the player's inbox.
    /// </summary>
    [CreateAssetMenu(fileName = "GameOffer", menuName = "Game Market Simulator/Game Offer")]
    public sealed class GameOfferSO : ScriptableObject
    {
        [SerializeField] private string id;
        [SerializeField] private string title;
        [SerializeField] private string developerName;
        [SerializeField] private string genre;
        [SerializeField] private int licenseCost;
        [SerializeField] private int suggestedPrice = 20;
        [SerializeField] private int baseDemand;
        [SerializeField, Range(0, 100)] private int qualityScore;
        [SerializeField] private bool isMultiplayer;
        [SerializeField] private int unlockMilestoneIndex;
        [SerializeField, TextArea(2, 4)] private string pitchDescription;
        [SerializeField] private Sprite coverArt;

        public string Id => id;
        public string Title => title;
        public string DeveloperName => developerName;
        public string Genre => genre;
        public int LicenseCost => licenseCost;
        public int SuggestedPrice => suggestedPrice;
        public int BaseDemand => baseDemand;
        public int QualityScore => qualityScore;
        public bool IsMultiplayer => isMultiplayer;
        public int UnlockMilestoneIndex => unlockMilestoneIndex;
        public string PitchDescription => pitchDescription;
        public Sprite CoverArt => coverArt;
    }
}
