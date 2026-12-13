using UnityEngine;

namespace GameMarketSim.Data
{
    /// <summary>
    /// High-level category for messages delivered to the daytime Office Inbox (Poczta).
    /// </summary>
    public enum EmailCategory
    {
        WelcomeStrategy = 0,
        GameAnalysis = 1,
        CompetitorAlert = 2,
        MarketNotice = 3,
        CommunityReport = 4
    }

    /// <summary>
    /// Immutable ScriptableObject template for an analyst or market notification email in PublisherOS Poczta.
    /// </summary>
    [CreateAssetMenu(fileName = "EmailTemplate", menuName = "Game Market Simulator/Email Template")]
    public sealed class EmailTemplateSO : ScriptableObject
    {
        [SerializeField] private string id;
        [SerializeField] private EmailCategory category = EmailCategory.GameAnalysis;
        [SerializeField] private int milestoneIndex = -1;
        [SerializeField] private string senderName = "Marek Kowalski — Analityk Rynku";
        [SerializeField] private string subject;
        [SerializeField, TextArea(4, 10)] private string bodyText;
        [SerializeField] private string relatedOfferId;

        public string Id => id;
        public EmailCategory Category => category;
        public int MilestoneIndex => milestoneIndex;
        public string SenderName => senderName;
        public string Subject => subject;
        public string BodyText => bodyText;
        public string RelatedOfferId => relatedOfferId;
    }
}
