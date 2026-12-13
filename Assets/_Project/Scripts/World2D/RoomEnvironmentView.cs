using GameMarketSim.Core;
using GameMarketSim.Data;
using GameMarketSim.Simulation;
using UnityEngine;

namespace GameMarketSim.World2D
{
    /// <summary>
    /// Thin view that toggles the 2D Office / Apartment backgrounds based on the current
    /// <see cref="GamePhase"/> and activates purchased/gifted desk decoration sprites (up to 5 items) in the Office scene.
    /// </summary>
    public sealed class RoomEnvironmentView : MonoBehaviour
    {
        public const int DeskDecorationSlotCount = 5;

        [SerializeField] private GameObject officeRoot;
        [SerializeField] private GameObject apartmentRoot;
        [SerializeField] private SpriteRenderer[] deskDecorationSlots = new SpriteRenderer[DeskDecorationSlotCount];

        private EventBus _eventBus;
        private GameSessionState _sessionState;
        private GameDatabaseSO _database;
        private bool _isSubscribed;

        public bool IsOfficeVisible => officeRoot != null && officeRoot.activeSelf;

        public void Initialize(
            EventBus eventBus,
            GameSessionState sessionState = null,
            GameDatabaseSO database = null)
        {
            Unsubscribe();
            _eventBus = eventBus;
            _sessionState = sessionState;
            _database = database;
            Subscribe();
            SyncDecorationsFromSession();
        }

        private void OnEnable()
        {
            Subscribe();
            SyncDecorationsFromSession();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        public void ShowOffice()
        {
            SetRoomVisibility(showOffice: true);
            SyncDecorationsFromSession();
        }

        public void ShowApartment()
        {
            SetRoomVisibility(showOffice: false);
        }

        public void SetDecorationSprite(int slotIndex, Sprite sprite)
        {
            if (deskDecorationSlots == null || slotIndex < 0 || slotIndex >= deskDecorationSlots.Length)
            {
                Debug.LogWarning(
                    $"[RoomEnvironmentView] Desk decoration slot #{slotIndex} is not wired yet. Run '7. Setup Gameplay & Atmosphere Polish' in Tools.",
                    this);
                return;
            }

            SpriteRenderer slot = deskDecorationSlots[slotIndex];
            if (slot != null)
            {
                slot.sprite = sprite;
                bool hasSprite = sprite != null;
                slot.enabled = hasSprite;
                if (slot.gameObject.activeSelf != hasSprite)
                {
                    slot.gameObject.SetActive(hasSprite);
                }
            }
        }

        public void ClearDecorations()
        {
            if (deskDecorationSlots == null)
            {
                return;
            }

            for (int i = 0; i < deskDecorationSlots.Length; i++)
            {
                SpriteRenderer slot = deskDecorationSlots[i];
                if (slot != null)
                {
                    slot.sprite = null;
                    slot.enabled = false;
                    if (slot.gameObject.activeSelf)
                    {
                        slot.gameObject.SetActive(false);
                    }
                }
            }
        }

        public void SyncDecorationsFromSession()
        {
            if (_sessionState == null || _database == null || deskDecorationSlots == null)
            {
                return;
            }

            ClearDecorations();

            var ownedIds = _sessionState.OwnedDecorIds;
            for (int i = 0; i < ownedIds.Count; i++)
            {
                DecorationItemSO item = _database.GetDecorationById(ownedIds[i]);
                if (item != null && item.Sprite != null)
                {
                    SetDecorationSprite(item.SlotIndex, item.Sprite);
                }
            }
        }

        private void HandleDecorationPurchased(DecorationPurchasedEvent purchased)
        {
            if (_database != null)
            {
                DecorationItemSO item = _database.GetDecorationById(purchased.DecorationId);
                if (item != null && item.Sprite != null)
                {
                    SetDecorationSprite(item.SlotIndex, item.Sprite);
                    Debug.Log(
                        $"[RoomEnvironmentView] Aktywowano dekorację biurka „{purchased.DisplayName}” na miejscu #{item.SlotIndex + 1} (widoczna rano w biurze).",
                        this);
                    return;
                }
            }

            SyncDecorationsFromSession();
        }

        private void HandleSessionStateChanged(SessionStateChangedEvent stateChanged)
        {
            SyncDecorationsFromSession();
        }

        private void HandlePhaseChanged(PhaseChangedEvent phaseChanged)
        {
            switch (phaseChanged.Current)
            {
                case GamePhase.MainMenu:
                case GamePhase.Office:
                case GamePhase.DayReport:
                    ShowOffice();
                    break;
                case GamePhase.Evening:
                    ShowApartment();
                    break;
            }
        }

        private void SetRoomVisibility(bool showOffice)
        {
            if (officeRoot != null)
            {
                officeRoot.SetActive(showOffice);
            }

            if (apartmentRoot != null)
            {
                apartmentRoot.SetActive(!showOffice);
            }
        }

        private void Subscribe()
        {
            if (_isSubscribed || _eventBus == null || !isActiveAndEnabled)
            {
                return;
            }

            _eventBus.Subscribe<PhaseChangedEvent>(HandlePhaseChanged);
            _eventBus.Subscribe<DecorationPurchasedEvent>(HandleDecorationPurchased);
            _eventBus.Subscribe<SessionStateChangedEvent>(HandleSessionStateChanged);
            _isSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_isSubscribed || _eventBus == null)
            {
                _isSubscribed = false;
                return;
            }

            _eventBus.Unsubscribe<PhaseChangedEvent>(HandlePhaseChanged);
            _eventBus.Unsubscribe<DecorationPurchasedEvent>(HandleDecorationPurchased);
            _eventBus.Unsubscribe<SessionStateChangedEvent>(HandleSessionStateChanged);
            _isSubscribed = false;
        }
    }
}
