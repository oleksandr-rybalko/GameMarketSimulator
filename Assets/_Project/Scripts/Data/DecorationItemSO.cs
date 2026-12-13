using UnityEngine;

namespace GameMarketSim.Data
{
    /// <summary>
    /// Immutable template for an office desk decoration (either purchasable in Sklep or unlocked as a Jessica souvenir).
    /// </summary>
    [CreateAssetMenu(fileName = "DecorationItem", menuName = "Game Market Simulator/Decoration Item")]
    public sealed class DecorationItemSO : ScriptableObject
    {
        public const string DefaultLockedSouvenirHint =
            "Ukryta pamiątka związana z pasjami Jessiki. Odblokujesz ją dzięki dobrej relacji i wspólnie spędzanym wieczorom.";

        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField, TextArea(1, 3)] private string description;
        [SerializeField] private int price;
        [SerializeField] private int slotIndex;
        [SerializeField] private Sprite sprite;
        [SerializeField] private bool isJessicaSouvenir;
        [SerializeField, TextArea(2, 4)] private string lockedHintText = DefaultLockedSouvenirHint;

        public string Id => id;
        public string DisplayName => displayName;
        public string Description => description;
        public int Price => price;
        public int SlotIndex => slotIndex;
        public Sprite Sprite => sprite;
        public bool IsJessicaSouvenir => isJessicaSouvenir;
        public string LockedHintText => string.IsNullOrWhiteSpace(lockedHintText) ? DefaultLockedSouvenirHint : lockedHintText;
    }
}
