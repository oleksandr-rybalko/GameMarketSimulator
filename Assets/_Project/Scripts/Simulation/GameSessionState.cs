using System;
using System.Collections.Generic;
using GameMarketSim.Data;

namespace GameMarketSim.Simulation
{
    /// <summary>
    /// Stores the player's chosen reply and resulting Jessica follow-up for a completed evening chat.
    /// Pure C# serializable record.
    /// </summary>
    [Serializable]
    public sealed class AnsweredDialogueRecord
    {
        public string DialogueId;
        public int MilestoneIndex;
        public int ChoiceIndex;
        public string PlayerReplyText;
        public string JessicaFollowUpText;
        public int RelationshipDelta;
        public int EthicsDelta;

        public AnsweredDialogueRecord()
        {
        }

        public AnsweredDialogueRecord(
            string dialogueId,
            int milestoneIndex,
            int choiceIndex,
            string playerReplyText,
            string jessicaFollowUpText,
            int relationshipDelta,
            int ethicsDelta)
        {
            DialogueId = dialogueId;
            MilestoneIndex = milestoneIndex;
            ChoiceIndex = choiceIndex;
            PlayerReplyText = playerReplyText;
            JessicaFollowUpText = jessicaFollowUpText;
            RelationshipDelta = relationshipDelta;
            EthicsDelta = ethicsDelta;
        }
    }

    /// <summary>
    /// Runtime email message stored in the player's PublisherOS Inbox (Poczta).
    /// Pure C# class (no UnityEngine dependency).
    /// </summary>
    [Serializable]
    public sealed class InboxMessage
    {
        public string MessageId { get; }
        public EmailCategory Category { get; }
        public string SenderName { get; }
        public string Subject { get; }
        public string Body { get; }
        public int DayNumber { get; }
        public string DateLabel { get; }
        public string RelatedOfferId { get; }
        public bool IsRead { get; set; }

        public InboxMessage(
            string messageId,
            EmailCategory category,
            string senderName,
            string subject,
            string body,
            int dayNumber,
            string dateLabel,
            string relatedOfferId = null,
            bool isRead = false)
        {
            MessageId = messageId ?? string.Empty;
            Category = category;
            SenderName = string.IsNullOrWhiteSpace(senderName) ? "Marek Kowalski — Analityk" : senderName;
            Subject = subject ?? string.Empty;
            Body = body ?? string.Empty;
            DayNumber = Math.Max(1, dayNumber);
            DateLabel = dateLabel ?? string.Empty;
            RelatedOfferId = relatedOfferId ?? string.Empty;
            IsRead = isRead;
        }
    }

    /// <summary>
    /// Mutable runtime state of an active campaign session (finances, calendar, portfolio, inbox, personal life).
    /// Pure C# class (no UnityEngine namespace dependency).
    /// </summary>
    [Serializable]
    public sealed class GameSessionState
    {
        public const int JessicaDistancingThreshold = 30;
        public const string DefaultJessicaContactName = "Jessica";

        private readonly List<OwnedGameRuntime> _ownedGames = new List<OwnedGameRuntime>();
        private readonly List<string> _ownedDecorIds = new List<string>();
        private readonly List<string> _poachedOfferIds = new List<string>();
        private readonly Dictionary<string, int> _offerUnpurchasedDays = new Dictionary<string, int>();
        private readonly List<InboxMessage> _inboxMessages = new List<InboxMessage>();
        private readonly List<string> _answeredDialogueIds = new List<string>();
        private readonly List<AnsweredDialogueRecord> _answeredDialogueRecords = new List<AnsweredDialogueRecord>();
        private readonly Dictionary<int, EveningDialogueSnapshot> _lockedEveningDialogues = new Dictionary<int, EveningDialogueSnapshot>();
        private readonly Dictionary<int, int> _paidRentByMilestone = new Dictionary<int, int>();
        private readonly Dictionary<int, EveningActivityType> _eveningActivitiesByMilestone = new Dictionary<int, EveningActivityType>();
        private readonly HashSet<int> _mtxCondemnedMilestones = new HashSet<int>();

        private int _reputation;
        private int _jessicaAffinity;
        private int _ethicsScore;
        private bool _suppressDistancingCheck;

        public int CompanyCash { get; set; }
        public int PersonalCash { get; set; }

        public int Reputation
        {
            get => _reputation;
            set => _reputation = Math.Clamp(value, 0, 100);
        }

        public int CurrentMilestoneIndex { get; set; }

        public int JessicaAffinity
        {
            get => _jessicaAffinity;
            set
            {
                _jessicaAffinity = Math.Clamp(value, 0, 100);
                if (!_suppressDistancingCheck && _jessicaAffinity < JessicaDistancingThreshold)
                {
                    HasJessicaDistanced = true;
                }
            }
        }

        public int EthicsScore
        {
            get => _ethicsScore;
            set => _ethicsScore = Math.Clamp(value, 0, 100);
        }

        public int UnpaidRentCount { get; set; }
        public int CurrentRentOwed { get; set; }
        public int TotalRentPaid { get; set; }
        public bool LastSleepHadUnpaidRent { get; set; }
        public bool IsCurrentRentPaid => CurrentRentOwed <= 0;

        // Publisher Score & Ethics tracking (Step 7)
        public int TotalServerCrashesCount { get; set; }
        public int TotalServerOverloadsCount { get; set; }
        public int TotalOverdueRentIncidents { get; set; }
        public int AggressiveMtxPenaltyPoints { get; set; }
        public bool UsedAggressiveMtxToday { get; set; }
        public bool JessicaUpsetByMtx { get; set; }
        public bool OverworkedLastNight { get; set; }
        public bool NextDayOverworkSalesBoost { get; set; }
        public bool HasJessicaDistanced { get; set; }
        public bool LastShiftWasToughDay { get; set; }
        public int CoffeeDateCount { get; set; }

        // Step 8: Day 1 Onboarding & Living Jessica Contact Name
        private string _jessicaContactName = DefaultJessicaContactName;
        public bool HasShownOfficeMorningTutorial { get; set; }
        public bool HasShownEveningPhoneTutorial { get; set; }

        public string JessicaContactName
        {
            get => string.IsNullOrWhiteSpace(_jessicaContactName) ? DefaultJessicaContactName : _jessicaContactName;
            set
            {
                string trimmed = value != null ? value.Trim() : string.Empty;
                if (trimmed.Length > 24)
                {
                    trimmed = trimmed.Substring(0, 24).Trim();
                }

                _jessicaContactName = string.IsNullOrWhiteSpace(trimmed) ? DefaultJessicaContactName : trimmed;
            }
        }

        public IReadOnlyList<OwnedGameRuntime> OwnedGames => _ownedGames;
        public IReadOnlyList<string> OwnedDecorIds => _ownedDecorIds;
        public IReadOnlyList<string> PoachedOfferIds => _poachedOfferIds;
        public IReadOnlyList<InboxMessage> InboxMessages => _inboxMessages;
        public IReadOnlyList<string> AnsweredDialogueIds => _answeredDialogueIds;
        public IReadOnlyList<AnsweredDialogueRecord> AnsweredDialogueRecords => _answeredDialogueRecords;

        public static GameSessionState CreateNew(GameDatabaseSO database)
        {
            var state = new GameSessionState();
            state.Reset(database);
            return state;
        }

        public void Reset(GameDatabaseSO database)
        {
            if (database == null)
            {
                throw new ArgumentNullException(nameof(database));
            }

            GameBalanceConfigSO config = database.BalanceConfig;
            if (config == null)
            {
                throw new InvalidOperationException("GameDatabaseSO is missing a GameBalanceConfigSO reference.");
            }

            _ownedGames.Clear();
            _ownedDecorIds.Clear();
            _poachedOfferIds.Clear();
            _offerUnpurchasedDays.Clear();
            _inboxMessages.Clear();
            _answeredDialogueIds.Clear();
            _answeredDialogueRecords.Clear();
            _lockedEveningDialogues.Clear();
            _paidRentByMilestone.Clear();
            _eveningActivitiesByMilestone.Clear();
            _mtxCondemnedMilestones.Clear();

            _suppressDistancingCheck = true;
            HasJessicaDistanced = false;
            CompanyCash = config.StartingCompanyCash;
            PersonalCash = config.StartingPersonalCash;
            Reputation = config.StartingReputation;
            JessicaAffinity = config.StartingJessicaAffinity;
            _suppressDistancingCheck = false;

            if (_jessicaAffinity < JessicaDistancingThreshold)
            {
                HasJessicaDistanced = true;
            }

            EthicsScore = 50;
            CurrentMilestoneIndex = 0;
            UnpaidRentCount = 0;
            TotalRentPaid = 0;
            LastSleepHadUnpaidRent = false;

            TotalServerCrashesCount = 0;
            TotalServerOverloadsCount = 0;
            TotalOverdueRentIncidents = 0;
            AggressiveMtxPenaltyPoints = 0;
            UsedAggressiveMtxToday = false;
            JessicaUpsetByMtx = false;
            OverworkedLastNight = false;
            NextDayOverworkSalesBoost = false;
            LastShiftWasToughDay = false;
            CoffeeDateCount = 0;

            _jessicaContactName = DefaultJessicaContactName;
            HasShownOfficeMorningTutorial = false;
            HasShownEveningPhoneTutorial = false;

            MilestoneSO firstMilestone = database.GetMilestone(0);
            CurrentRentOwed = firstMilestone != null ? Math.Max(0, firstMilestone.RentDueAmount) : 0;
        }

        // ------------------------------------------------------------------ Portfolio & Offers

        public void AddOwnedGame(OwnedGameRuntime ownedGame)
        {
            if (ownedGame == null)
            {
                throw new ArgumentNullException(nameof(ownedGame));
            }

            if (HasOwnedGame(ownedGame.OfferId))
            {
                throw new InvalidOperationException($"Game with offer id '{ownedGame.OfferId}' is already owned.");
            }

            _ownedGames.Add(ownedGame);
            _offerUnpurchasedDays.Remove(ownedGame.OfferId);
        }

        public bool HasOwnedGame(string offerId)
        {
            return FindOwnedGame(offerId) != null;
        }

        public OwnedGameRuntime FindOwnedGame(string offerId)
        {
            if (string.IsNullOrEmpty(offerId))
            {
                return null;
            }

            for (int i = 0; i < _ownedGames.Count; i++)
            {
                if (string.Equals(_ownedGames[i].OfferId, offerId, StringComparison.Ordinal))
                {
                    return _ownedGames[i];
                }
            }

            return null;
        }

        public bool HasAnyAggressiveMtxActive()
        {
            for (int i = 0; i < _ownedGames.Count; i++)
            {
                if (_ownedGames[i].AggressiveMicrotransactionsEnabled)
                {
                    return true;
                }
            }

            return false;
        }

        public double CalculateAverageGameRating()
        {
            if (_ownedGames.Count == 0)
            {
                return 0.0;
            }

            int sum = 0;
            for (int i = 0; i < _ownedGames.Count; i++)
            {
                sum += _ownedGames[i].CurrentRating;
            }

            return (double)sum / _ownedGames.Count;
        }

        public bool IsOfferPoached(string offerId)
        {
            if (string.IsNullOrEmpty(offerId))
            {
                return false;
            }

            for (int i = 0; i < _poachedOfferIds.Count; i++)
            {
                if (string.Equals(_poachedOfferIds[i], offerId, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        public void MarkOfferPoached(string offerId)
        {
            if (string.IsNullOrEmpty(offerId) || IsOfferPoached(offerId))
            {
                return;
            }

            _poachedOfferIds.Add(offerId);
            _offerUnpurchasedDays.Remove(offerId);
        }

        public int IncrementOfferUnpurchasedDays(string offerId)
        {
            if (string.IsNullOrEmpty(offerId))
            {
                return 0;
            }

            int updated = GetOfferUnpurchasedDays(offerId) + 1;
            _offerUnpurchasedDays[offerId] = updated;
            return updated;
        }

        public int GetOfferUnpurchasedDays(string offerId)
        {
            if (string.IsNullOrEmpty(offerId))
            {
                return 0;
            }

            return _offerUnpurchasedDays.TryGetValue(offerId, out int days) ? days : 0;
        }

        // ------------------------------------------------------------------ Inbox (Poczta)

        public void AddInboxMessage(InboxMessage message, bool insertAtTop = true)
        {
            if (message == null || string.IsNullOrEmpty(message.MessageId))
            {
                return;
            }

            for (int i = 0; i < _inboxMessages.Count; i++)
            {
                if (string.Equals(_inboxMessages[i].MessageId, message.MessageId, StringComparison.Ordinal))
                {
                    return;
                }
            }

            if (insertAtTop)
            {
                _inboxMessages.Insert(0, message);
            }
            else
            {
                _inboxMessages.Add(message);
            }
        }

        public InboxMessage FindInboxMessage(string messageId)
        {
            if (string.IsNullOrEmpty(messageId))
            {
                return null;
            }

            for (int i = 0; i < _inboxMessages.Count; i++)
            {
                if (string.Equals(_inboxMessages[i].MessageId, messageId, StringComparison.Ordinal))
                {
                    return _inboxMessages[i];
                }
            }

            return null;
        }

        public int CountUnreadInboxMessages()
        {
            int count = 0;
            for (int i = 0; i < _inboxMessages.Count; i++)
            {
                if (!_inboxMessages[i].IsRead)
                {
                    count++;
                }
            }

            return count;
        }

        // ------------------------------------------------------------------ Decorations & Evening

        public bool AddOwnedDecoration(string decorId)
        {
            if (string.IsNullOrEmpty(decorId) || HasDecoration(decorId))
            {
                return false;
            }

            _ownedDecorIds.Add(decorId);
            return true;
        }

        public bool HasDecoration(string decorId)
        {
            if (string.IsNullOrEmpty(decorId))
            {
                return false;
            }

            for (int i = 0; i < _ownedDecorIds.Count; i++)
            {
                if (string.Equals(_ownedDecorIds[i], decorId, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        public bool HasCompletedEveningActivity(int milestoneIndex)
        {
            return _eveningActivitiesByMilestone.ContainsKey(milestoneIndex);
        }

        public bool TryGetEveningActivity(int milestoneIndex, out EveningActivityType activityType)
        {
            return _eveningActivitiesByMilestone.TryGetValue(milestoneIndex, out activityType);
        }

        public void RecordEveningActivity(int milestoneIndex, EveningActivityType activityType)
        {
            _eveningActivitiesByMilestone[milestoneIndex] = activityType;
        }

        public bool MarkMtxCondemnedForMilestone(int milestoneIndex)
        {
            return _mtxCondemnedMilestones.Add(milestoneIndex);
        }

        public bool MarkDialogueAnswered(string dialogueId)
        {
            if (string.IsNullOrEmpty(dialogueId) || HasAnsweredDialogue(dialogueId))
            {
                return false;
            }

            _answeredDialogueIds.Add(dialogueId);
            return true;
        }

        public void RecordDialogueAnswer(AnsweredDialogueRecord record)
        {
            if (record == null || string.IsNullOrEmpty(record.DialogueId))
            {
                return;
            }

            MarkDialogueAnswered(record.DialogueId);

            for (int i = 0; i < _answeredDialogueRecords.Count; i++)
            {
                if (string.Equals(_answeredDialogueRecords[i].DialogueId, record.DialogueId, StringComparison.Ordinal))
                {
                    _answeredDialogueRecords[i] = record;
                    return;
                }
            }

            _answeredDialogueRecords.Add(record);
        }

        public AnsweredDialogueRecord FindDialogueAnswer(string dialogueId)
        {
            if (string.IsNullOrEmpty(dialogueId))
            {
                return null;
            }

            for (int i = 0; i < _answeredDialogueRecords.Count; i++)
            {
                if (string.Equals(_answeredDialogueRecords[i].DialogueId, dialogueId, StringComparison.Ordinal))
                {
                    return _answeredDialogueRecords[i];
                }
            }

            return null;
        }

        public bool HasAnsweredDialogue(string dialogueId)
        {
            if (string.IsNullOrEmpty(dialogueId))
            {
                return false;
            }

            for (int i = 0; i < _answeredDialogueIds.Count; i++)
            {
                if (string.Equals(_answeredDialogueIds[i], dialogueId, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        public void RecordRentPayment(int milestoneIndex, int amountPaid)
        {
            if (amountPaid <= 0)
            {
                return;
            }

            if (_paidRentByMilestone.TryGetValue(milestoneIndex, out int existing))
            {
                _paidRentByMilestone[milestoneIndex] = existing + amountPaid;
            }
            else
            {
                _paidRentByMilestone[milestoneIndex] = amountPaid;
            }

            TotalRentPaid += amountPaid;
        }

        public int GetPaidRentForMilestone(int milestoneIndex)
        {
            return _paidRentByMilestone.TryGetValue(milestoneIndex, out int paid) ? paid : 0;
        }

        public bool TryGetLockedEveningDialogue(int milestoneIndex, out EveningDialogueSnapshot snapshot)
        {
            return _lockedEveningDialogues.TryGetValue(milestoneIndex, out snapshot);
        }

        public void LockEveningDialogue(int milestoneIndex, EveningDialogueSnapshot snapshot)
        {
            if (snapshot != null && !_lockedEveningDialogues.ContainsKey(milestoneIndex))
            {
                _lockedEveningDialogues[milestoneIndex] = snapshot;
            }
        }

        public void ClearCycleEveningRecordsForWrapAround()
        {
            _answeredDialogueIds.Clear();
            _answeredDialogueRecords.Clear();
            _lockedEveningDialogues.Clear();
            _paidRentByMilestone.Clear();
            _eveningActivitiesByMilestone.Clear();
            _mtxCondemnedMilestones.Clear();
        }

        public int CountProfitableGames()
        {
            int count = 0;
            for (int i = 0; i < _ownedGames.Count; i++)
            {
                if (_ownedGames[i].IsProfitable)
                {
                    count++;
                }
            }

            return count;
        }

        public List<GameOfferSO> GetAvailableOffers(GameDatabaseSO database)
        {
            var result = new List<GameOfferSO>();
            if (database == null)
            {
                return result;
            }

            IReadOnlyList<GameOfferSO> allOffers = database.GameOffers;
            for (int i = 0; i < allOffers.Count; i++)
            {
                GameOfferSO offer = allOffers[i];
                if (offer != null &&
                    offer.UnlockMilestoneIndex <= CurrentMilestoneIndex &&
                    !HasOwnedGame(offer.Id) &&
                    !IsOfferPoached(offer.Id))
                {
                    result.Add(offer);
                }
            }

            return result;
        }
    }
}
