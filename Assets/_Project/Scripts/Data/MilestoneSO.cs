using UnityEngine;

namespace GameMarketSim.Data
{
    /// <summary>
    /// Immutable template for a key milestone day in the "abnormal time" calendar.
    /// </summary>
    [CreateAssetMenu(fileName = "Milestone", menuName = "Game Market Simulator/Milestone")]
    public sealed class MilestoneSO : ScriptableObject
    {
        [SerializeField] private int index;
        [SerializeField] private string dateLabel;
        [SerializeField] private string title;
        [SerializeField] private int daysSkipped;
        [SerializeField] private int rentDueAmount;
        [SerializeField] private bool isSaleEvent;
        [SerializeField] private float demandMultiplier = 1f;
        [SerializeField, TextArea(2, 4)] private string description;

        public int Index => index;
        public int DayNumber => index + 1;
        public string DateLabel => dateLabel;
        public string Title => title;
        public int DaysSkipped => daysSkipped;
        public int RentDueAmount => rentDueAmount;
        public bool IsSaleEvent => isSaleEvent;
        public float DemandMultiplier => demandMultiplier > 0.01f ? demandMultiplier : 1f;
        public string Description => description;
    }
}
