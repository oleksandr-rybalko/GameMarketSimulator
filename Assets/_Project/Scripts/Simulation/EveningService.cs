using System;
using System.Collections.Generic;
using System.Globalization;
using GameMarketSim.Core;
using GameMarketSim.Data;

namespace GameMarketSim.Simulation
{
    /// <summary>
    /// Pure C# representation of a single dialogue option in the evening Jessica chat.
    /// </summary>
    public readonly struct EveningDialogueOption
    {
        public readonly int Index;
        public readonly string ReplyText;
        public readonly string FollowUpText;
        public readonly int RelationshipDelta;
        public readonly int EthicsDelta;

        public EveningDialogueOption(
            int index,
            string replyText,
            string followUpText,
            int relationshipDelta,
            int ethicsDelta)
        {
            Index = index;
            ReplyText = replyText ?? string.Empty;
            FollowUpText = followUpText ?? string.Empty;
            RelationshipDelta = relationshipDelta;
            EthicsDelta = ethicsDelta;
        }
    }

    /// <summary>
    /// Pure C# snapshot of the current milestone's Jessica chat, including rich voice-note metadata,
    /// kitten Pianka photo card triggers, cold/offended mood states, and &lt;30% distancing state.
    /// </summary>
    public sealed class EveningDialogueSnapshot
    {
        public string DialogueId { get; }
        public int MilestoneIndex { get; }
        public string SenderName { get; }
        public string MessageText { get; }
        public bool HasVoiceMessage { get; }
        public string VoiceDurationLabel { get; }
        public string VoiceTranscript { get; }
        public bool ShowKittenPhotoAttachment { get; }
        public string AttachmentCaption { get; }
        public bool IsColdMood { get; }
        public bool IsJessicaDistanced { get; }
        public bool IsContextualFallback { get; }
        public IReadOnlyList<EveningDialogueOption> Options { get; }
        public AnsweredDialogueRecord AnsweredRecord { get; }
        public bool IsAnswered => AnsweredRecord != null;

        public EveningDialogueSnapshot(
            string dialogueId,
            int milestoneIndex,
            string senderName,
            string messageText,
            bool hasVoiceMessage,
            string voiceDurationLabel,
            string voiceTranscript,
            bool showKittenPhotoAttachment,
            string attachmentCaption,
            bool isColdMood,
            bool isJessicaDistanced,
            bool isContextualFallback,
            IReadOnlyList<EveningDialogueOption> options,
            AnsweredDialogueRecord answeredRecord)
        {
            DialogueId = dialogueId;
            MilestoneIndex = milestoneIndex;
            SenderName = string.IsNullOrEmpty(senderName) ? "Jessica" : senderName;
            MessageText = messageText ?? string.Empty;
            HasVoiceMessage = hasVoiceMessage;
            VoiceDurationLabel = string.IsNullOrWhiteSpace(voiceDurationLabel) ? "0:05" : voiceDurationLabel;
            VoiceTranscript = voiceTranscript ?? string.Empty;
            ShowKittenPhotoAttachment = showKittenPhotoAttachment;
            AttachmentCaption = attachmentCaption ?? string.Empty;
            IsColdMood = isColdMood;
            IsJessicaDistanced = isJessicaDistanced;
            IsContextualFallback = isContextualFallback;
            Options = options ?? Array.Empty<EveningDialogueOption>();
            AnsweredRecord = answeredRecord;
        }
    }

    /// <summary>
    /// Pure C# snapshot of the player's personal rent/bills status for the evening apartment view.
    /// </summary>
    public readonly struct EveningRentSnapshot
    {
        public readonly int PersonalCash;
        public readonly int SalaryPerMilestone;
        public readonly int CurrentMilestoneRent;
        public readonly int ArrearsFromPreviousMilestones;
        public readonly int TotalOwedNow;
        public readonly int PaidThisMilestone;
        public readonly int UnpaidRentCount;
        public readonly int NextScheduledRentDayNumber;
        public readonly string NextScheduledRentDateLabel;
        public readonly int NextScheduledRentAmount;

        public bool HasAmountDue => TotalOwedNow > 0;
        public bool CanAffordPayment => TotalOwedNow > 0 && PersonalCash >= TotalOwedNow;
        public bool WasPaidThisMilestone => TotalOwedNow <= 0 && PaidThisMilestone > 0;

        public EveningRentSnapshot(
            int personalCash,
            int salaryPerMilestone,
            int currentMilestoneRent,
            int arrearsFromPreviousMilestones,
            int totalOwedNow,
            int paidThisMilestone,
            int unpaidRentCount,
            int nextScheduledRentDayNumber,
            string nextScheduledRentDateLabel,
            int nextScheduledRentAmount)
        {
            PersonalCash = personalCash;
            SalaryPerMilestone = salaryPerMilestone;
            CurrentMilestoneRent = currentMilestoneRent;
            ArrearsFromPreviousMilestones = arrearsFromPreviousMilestones;
            TotalOwedNow = totalOwedNow;
            PaidThisMilestone = paidThisMilestone;
            UnpaidRentCount = unpaidRentCount;
            NextScheduledRentDayNumber = nextScheduledRentDayNumber;
            NextScheduledRentDateLabel = nextScheduledRentDateLabel ?? string.Empty;
            NextScheduledRentAmount = nextScheduledRentAmount;
        }
    }

    /// <summary>
    /// Pure C# domain service for the Evening Apartment phase:
    /// 1) Lore-accurate Jessica smartphone chat (living separately, 23yo barista, writer, rider, kitten Pianka),
    /// 2) Cold/offended responses after overwork or aggressive microtransactions + &lt;30% distancing,
    /// 3) Evening activity choice before sleep (Overwork, Rest &amp; Chat, or Coffee/Gift -$150 with souvenir drop),
    /// 4) Personal rent &amp; bills settlement and 5-item desk decoration shop.
    /// Strictly free of UnityEngine dependencies.
    /// </summary>
    public sealed class EveningService
    {
        public const int CoffeeGiftPersonalCost = 150;
        public const string SouvenirJessicaMugId = "decor_jessica_mug";
        public const string SouvenirMotorcycleModelId = "decor_motorcycle";

        private const string FallbackDialoguePrefix = "dialogue_contextual_milestone_";
        private const string DistancedDialoguePrefix = "dialogue_distanced_milestone_";

        private readonly GameSessionState _sessionState;
        private readonly GameDatabaseSO _database;
        private readonly EventBus _eventBus;
        private readonly GameStateMachine _stateMachine;
        private readonly MarketSimulator _marketSimulator;
        private readonly ChapterEvaluationService _chapterEvaluationService;

        public EveningService(
            GameSessionState sessionState,
            GameDatabaseSO database,
            EventBus eventBus,
            GameStateMachine stateMachine,
            MarketSimulator marketSimulator = null,
            ChapterEvaluationService chapterEvaluationService = null)
        {
            _sessionState = sessionState ?? throw new ArgumentNullException(nameof(sessionState));
            _database = database ?? throw new ArgumentNullException(nameof(database));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _stateMachine = stateMachine;
            _marketSimulator = marketSimulator;
            _chapterEvaluationService = chapterEvaluationService;
        }

        // ------------------------------------------------------------------ 1. Jessica Chat

        public string GetJessicaContactName()
        {
            return _sessionState.JessicaContactName;
        }

        public void SetJessicaContactName(string newName)
        {
            _sessionState.JessicaContactName = newName;
            _eventBus.Publish(new SessionStateChangedEvent());
        }

        /// <summary>
        /// Applies evening consequences if aggressive microtransactions were active today (once per milestone).
        /// </summary>
        public void ApplyEveningMtxReactionIfNeeded()
        {
            int milestoneIndex = _sessionState.CurrentMilestoneIndex;
            if ((_sessionState.UsedAggressiveMtxToday || _sessionState.HasAnyAggressiveMtxActive()) &&
                _sessionState.MarkMtxCondemnedForMilestone(milestoneIndex))
            {
                _sessionState.JessicaUpsetByMtx = true;
                _sessionState.JessicaAffinity -= 8;
            }
        }

        public EveningDialogueSnapshot GetCurrentDialogue()
        {
            ApplyEveningMtxReactionIfNeeded();

            int milestoneIndex = _sessionState.CurrentMilestoneIndex;

            // Once opened for a milestone, strictly preserve the exact top incoming message & attachment
            // so answering Jessica NEVER overwrites her initial message text or photo (fixes Day 4 bug).
            if (_sessionState.TryGetLockedEveningDialogue(milestoneIndex, out EveningDialogueSnapshot locked) &&
                locked != null)
            {
                AnsweredDialogueRecord latestAnswer = _sessionState.FindDialogueAnswer(locked.DialogueId);
                return new EveningDialogueSnapshot(
                    dialogueId: locked.DialogueId,
                    milestoneIndex: locked.MilestoneIndex,
                    senderName: _sessionState.JessicaContactName,
                    messageText: locked.MessageText,
                    hasVoiceMessage: locked.HasVoiceMessage,
                    voiceDurationLabel: locked.VoiceDurationLabel,
                    voiceTranscript: locked.VoiceTranscript,
                    showKittenPhotoAttachment: locked.ShowKittenPhotoAttachment,
                    attachmentCaption: locked.AttachmentCaption,
                    isColdMood: locked.IsColdMood,
                    isJessicaDistanced: locked.IsJessicaDistanced,
                    isContextualFallback: locked.IsContextualFallback,
                    options: locked.Options,
                    answeredRecord: latestAnswer);
            }

            EveningDialogueSnapshot opened = BuildOpeningDialogueForMilestone(milestoneIndex);
            _sessionState.LockEveningDialogue(milestoneIndex, opened);
            return opened;
        }

        private EveningDialogueSnapshot BuildOpeningDialogueForMilestone(int milestoneIndex)
        {
            bool isDistanced = _sessionState.HasJessicaDistanced ||
                               _sessionState.JessicaAffinity < GameSessionState.JessicaDistancingThreshold;

            if (isDistanced)
            {
                string distancedId = DistancedDialoguePrefix + milestoneIndex.ToString(CultureInfo.InvariantCulture);
                return new EveningDialogueSnapshot(
                    dialogueId: distancedId,
                    milestoneIndex: milestoneIndex,
                    senderName: _sessionState.JessicaContactName,
                    messageText:
                        "Przykro mi, ale mam dość bycia na szarym końcu za Twoimi tabelkami, nocnymi raportami i chciwymi decyzjami. " +
                        "Wzięłam kask, zostawiłam Piankę pod opieką współlokatorki i pojechałam przewietrzyć głowę. Potrzebuję dystansu — nie pisz dziś do mnie.",
                    hasVoiceMessage: false,
                    voiceDurationLabel: string.Empty,
                    voiceTranscript: string.Empty,
                    showKittenPhotoAttachment: false,
                    attachmentCaption: string.Empty,
                    isColdMood: true,
                    isJessicaDistanced: true,
                    isContextualFallback: false,
                    options: Array.Empty<EveningDialogueOption>(),
                    answeredRecord: null);
            }

            DialogueNodeSO node = _database.GetDialogueForMilestone(milestoneIndex);
            bool isColdMood = _sessionState.JessicaUpsetByMtx ||
                              _sessionState.OverworkedLastNight ||
                              _sessionState.JessicaAffinity < 42;

            if (isColdMood)
            {
                return BuildColdOffendedDialogue(milestoneIndex, node);
            }

            if (node != null && !string.IsNullOrEmpty(node.Id))
            {
                IReadOnlyList<DialogueChoice> rawChoices = node.Choices;
                int count = rawChoices != null ? rawChoices.Count : 0;
                var options = new List<EveningDialogueOption>(count);

                for (int i = 0; i < count; i++)
                {
                    DialogueChoice c = rawChoices[i];
                    if (string.IsNullOrWhiteSpace(c.ReplyText))
                    {
                        continue;
                    }

                    options.Add(new EveningDialogueOption(
                        options.Count,
                        c.ReplyText,
                        c.FollowUpText,
                        c.RelationshipDelta,
                        c.EthicsDelta));
                }

                // Voice note (kitten Pianka purring) is strictly exclusive to Day 1 (milestoneIndex == 0).
                bool allowVoice = milestoneIndex == 0 && node.HasVoiceMessage;
                bool hasTemplatePhoto = node.AttachmentPhoto != null || !string.IsNullOrWhiteSpace(node.AttachmentCaption);
                bool showKittenPhoto = hasTemplatePhoto || _sessionState.LastShiftWasToughDay;
                string caption = !string.IsNullOrWhiteSpace(node.AttachmentCaption)
                    ? node.AttachmentCaption
                    : "Mała Pianka drzemie u mnie w mieszkaniu obok rękopisu mojej książki i przesyła mruczące wsparcie na trudniejszy dzień w biurze!";

                AnsweredDialogueRecord record = _sessionState.FindDialogueAnswer(node.Id);
                return new EveningDialogueSnapshot(
                    dialogueId: node.Id,
                    milestoneIndex: milestoneIndex,
                    senderName: _sessionState.JessicaContactName,
                    messageText: node.MessageText,
                    hasVoiceMessage: allowVoice,
                    voiceDurationLabel: allowVoice ? node.VoiceDurationLabel : string.Empty,
                    voiceTranscript: allowVoice ? node.VoiceTranscript : string.Empty,
                    showKittenPhotoAttachment: showKittenPhoto,
                    attachmentCaption: caption,
                    isColdMood: false,
                    isJessicaDistanced: false,
                    isContextualFallback: false,
                    options: options,
                    answeredRecord: record);
            }

            return BuildContextualFallbackDialogue(milestoneIndex);
        }

        public bool HasUnreadDialogueForCurrentMilestone()
        {
            EveningDialogueSnapshot dialogue = GetCurrentDialogue();
            return dialogue != null && !dialogue.IsJessicaDistanced && !dialogue.IsAnswered && dialogue.Options.Count > 0;
        }

        public DialogueAnswerResult TrySelectDialogueChoice(int choiceIndex)
        {
            EveningDialogueSnapshot dialogue = GetCurrentDialogue();
            if (dialogue == null || string.IsNullOrEmpty(dialogue.DialogueId))
            {
                return DialogueAnswerResult.NoDialogueAvailable;
            }

            if (dialogue.IsJessicaDistanced)
            {
                return DialogueAnswerResult.JessicaDistanced;
            }

            if (dialogue.IsAnswered || _sessionState.HasAnsweredDialogue(dialogue.DialogueId))
            {
                return DialogueAnswerResult.AlreadyAnswered;
            }

            if (choiceIndex < 0 || choiceIndex >= dialogue.Options.Count)
            {
                return DialogueAnswerResult.InvalidChoice;
            }

            EveningDialogueOption chosen = dialogue.Options[choiceIndex];

            _sessionState.JessicaAffinity += chosen.RelationshipDelta;
            _sessionState.EthicsScore += chosen.EthicsDelta;

            // Sincere positive reply softens Jessica's cold mood if she hasn't permanently distanced.
            if (chosen.RelationshipDelta > 0 && !_sessionState.HasJessicaDistanced)
            {
                _sessionState.OverworkedLastNight = false;
                if (!_sessionState.HasAnyAggressiveMtxActive())
                {
                    _sessionState.JessicaUpsetByMtx = false;
                }
            }

            var record = new AnsweredDialogueRecord(
                dialogueId: dialogue.DialogueId,
                milestoneIndex: dialogue.MilestoneIndex,
                choiceIndex: choiceIndex,
                playerReplyText: chosen.ReplyText,
                jessicaFollowUpText: chosen.FollowUpText,
                relationshipDelta: chosen.RelationshipDelta,
                ethicsDelta: chosen.EthicsDelta);

            _sessionState.RecordDialogueAnswer(record);

            _eventBus.Publish(new JessicaDialogueAnsweredEvent(
                dialogue.DialogueId,
                dialogue.MilestoneIndex,
                choiceIndex,
                chosen.RelationshipDelta,
                _sessionState.JessicaAffinity,
                _sessionState.EthicsScore));

            _eventBus.Publish(new SessionStateChangedEvent());
            return DialogueAnswerResult.Success;
        }

        public static string GetRelationshipMoodLabel(int affinity, bool isDistanced = false)
        {
            if (isDistanced || affinity < GameSessionState.JessicaDistancingThreshold)
            {
                return "Zerwany kontakt (<30%)";
            }

            if (affinity >= 80)
            {
                return "Pełne wsparcie";
            }

            if (affinity >= 60)
            {
                return "Ciepła relacja";
            }

            if (affinity >= 42)
            {
                return "Lekki dystans";
            }

            return "Chłodny dystans";
        }

        // ------------------------------------------------------------------ 2. Evening Activity Choice Before Sleep

        public bool HasChosenEveningActivityTonight()
        {
            return _sessionState.HasCompletedEveningActivity(_sessionState.CurrentMilestoneIndex);
        }

        public bool TryGetChosenEveningActivityTonight(out EveningActivityType activityType)
        {
            return _sessionState.TryGetEveningActivity(_sessionState.CurrentMilestoneIndex, out activityType);
        }

        public const int MinCoffeeMoodAffinity = 45;

        public bool IsJessicaInMoodForCoffeeTonight()
        {
            if (_sessionState.HasJessicaDistanced ||
                _sessionState.JessicaAffinity < MinCoffeeMoodAffinity)
            {
                return false;
            }

            EveningDialogueSnapshot snapshot = GetCurrentDialogue();
            if (snapshot?.AnsweredRecord != null && snapshot.AnsweredRecord.RelationshipDelta < 0)
            {
                return false;
            }

            return true;
        }

        public bool CanPerformEveningActivity(EveningActivityType activityType)
        {
            if (HasChosenEveningActivityTonight())
            {
                return false;
            }

            if (activityType == EveningActivityType.CoffeeOrGiftForJessica)
            {
                return IsJessicaInMoodForCoffeeTonight() &&
                       _sessionState.PersonalCash >= CoffeeGiftPersonalCost;
            }

            return true;
        }

        public EveningActivityResult TryPerformEveningActivity(EveningActivityType activityType)
        {
            int milestoneIndex = _sessionState.CurrentMilestoneIndex;
            if (_sessionState.HasCompletedEveningActivity(milestoneIndex))
            {
                return EveningActivityResult.AlreadyChosenTonight;
            }

            bool distanced = _sessionState.HasJessicaDistanced ||
                             _sessionState.JessicaAffinity < GameSessionState.JessicaDistancingThreshold;

            int cashDelta = 0;
            int relDelta = 0;
            int repDelta = 0;
            string souvenirId = string.Empty;
            string souvenirName = string.Empty;
            string summary;

            switch (activityType)
            {
                case EveningActivityType.OverworkReports:
                    repDelta = 3;
                    relDelta = distanced ? 0 : -10;
                    _sessionState.Reputation += repDelta;
                    _sessionState.NextDayOverworkSalesBoost = true;
                    _sessionState.OverworkedLastNight = true;
                    if (!distanced)
                    {
                        _sessionState.JessicaAffinity += relDelta;
                    }

                    summary = "Zarwałeś noc nad raportami (+18% sprzedaży jutro).";
                    break;

                case EveningActivityType.RestAndChatWithJessica:
                    _sessionState.OverworkedLastNight = false;
                    if (!distanced)
                    {
                        relDelta = 2;
                        _sessionState.JessicaAffinity += relDelta;

                        if (_sessionState.JessicaAffinity >= 82 && !_sessionState.HasDecoration(SouvenirJessicaMugId))
                        {
                            DecorationItemSO warmSouvenir = TryGrantSpecificSouvenir(SouvenirJessicaMugId);
                            if (warmSouvenir != null)
                            {
                                souvenirId = warmSouvenir.Id;
                                souvenirName = warmSouvenir.DisplayName;
                                summary = $"Spokojny wieczór — Jessica podarowała Ci pamiątkę: „{souvenirName}”!";
                                break;
                            }
                        }
                    }

                    summary = "Odpocząłeś w domu przed kolejną zmianą.";
                    break;

                case EveningActivityType.CoffeeOrGiftForJessica:
                    if (!IsJessicaInMoodForCoffeeTonight())
                    {
                        return EveningActivityResult.JessicaDistanced;
                    }

                    if (_sessionState.PersonalCash < CoffeeGiftPersonalCost)
                    {
                        return EveningActivityResult.InsufficientFunds;
                    }

                    cashDelta = -CoffeeGiftPersonalCost;
                    relDelta = 6;
                    _sessionState.PersonalCash += cashDelta;
                    _sessionState.JessicaAffinity += relDelta;
                    _sessionState.OverworkedLastNight = false;
                    _sessionState.JessicaUpsetByMtx = false;
                    _sessionState.CoffeeDateCount++;

                    DecorationItemSO giftedDecor = TryRollUniqueJessicaSouvenir(milestoneIndex);
                    if (giftedDecor != null)
                    {
                        souvenirId = giftedDecor.Id;
                        souvenirName = giftedDecor.DisplayName;
                        summary =
                            $"Wyskoczyliście na kawę po godzinach (-$150)! " +
                            $"Jessica podarowała Ci pamiątkę na biurko: „{souvenirName}”!";
                    }
                    else
                    {
                        summary =
                            "Spotkaliście się po zmianie w kawiarni Jessiki — ciepły wieczór zbliżył Was do siebie (-$150)!";
                    }

                    break;

                default:
                    return EveningActivityResult.AlreadyChosenTonight;
            }

            _sessionState.RecordEveningActivity(milestoneIndex, activityType);

            _eventBus.Publish(new EveningActivityExecutedEvent(
                milestoneIndex,
                activityType,
                cashDelta,
                relDelta,
                repDelta,
                souvenirId,
                souvenirName,
                summary));

            _eventBus.Publish(new SessionStateChangedEvent());
            return EveningActivityResult.Success;
        }

        private DecorationItemSO TryRollUniqueJessicaSouvenir(int milestoneIndex)
        {
            if (!_sessionState.HasDecoration(SouvenirJessicaMugId) &&
                _sessionState.JessicaAffinity >= 68)
            {
                return TryGrantSpecificSouvenir(SouvenirJessicaMugId);
            }

            // Second souvenir (Model motocykla) unlocks closer to Day 4–5 (milestoneIndex >= 3) at high affinity.
            if (_sessionState.HasDecoration(SouvenirJessicaMugId) &&
                !_sessionState.HasDecoration(SouvenirMotorcycleModelId) &&
                milestoneIndex >= 3 &&
                _sessionState.CoffeeDateCount >= 2 &&
                _sessionState.JessicaAffinity >= 86)
            {
                return TryGrantSpecificSouvenir(SouvenirMotorcycleModelId);
            }

            return null;
        }

        private DecorationItemSO TryGrantSpecificSouvenir(string souvenirId)
        {
            if (string.IsNullOrEmpty(souvenirId) || _sessionState.HasDecoration(souvenirId))
            {
                return null;
            }

            DecorationItemSO item = _database.GetDecorationById(souvenirId);
            if (item == null)
            {
                return null;
            }

            _sessionState.AddOwnedDecoration(item.Id);
            _eventBus.Publish(new DecorationPurchasedEvent(
                item.Id,
                item.DisplayName,
                price: 0,
                item.SlotIndex,
                _sessionState.PersonalCash));

            return item;
        }

        // ------------------------------------------------------------------ 3. Personal Rent & Bills

        public EveningRentSnapshot GetCurrentRentSnapshot()
        {
            int milestoneIndex = _sessionState.CurrentMilestoneIndex;
            MilestoneSO currentMilestone = _database.GetMilestone(milestoneIndex);
            GameBalanceConfigSO balance = _database.BalanceConfig;

            int salary = balance != null ? Math.Max(0, balance.PersonalSalaryPerMilestone) : 800;
            int currentMilestoneRent = currentMilestone != null ? Math.Max(0, currentMilestone.RentDueAmount) : 0;
            int totalOwed = Math.Max(0, _sessionState.CurrentRentOwed);
            int paidThisMilestone = _sessionState.GetPaidRentForMilestone(milestoneIndex);

            int unpaidPortionOfCurrent = Math.Max(0, currentMilestoneRent - paidThisMilestone);
            int arrears = Math.Max(0, totalOwed - unpaidPortionOfCurrent);

            int nextRentDayNumber = 0;
            string nextRentDateLabel = string.Empty;
            int nextRentAmount = 0;

            IReadOnlyList<MilestoneSO> milestones = _database.Milestones;
            if (milestones != null)
            {
                for (int i = 0; i < milestones.Count; i++)
                {
                    MilestoneSO candidate = milestones[i];
                    if (candidate != null && candidate.Index > milestoneIndex && candidate.RentDueAmount > 0)
                    {
                        nextRentDayNumber = candidate.DayNumber;
                        nextRentDateLabel = candidate.DateLabel;
                        nextRentAmount = candidate.RentDueAmount;
                        break;
                    }
                }
            }

            return new EveningRentSnapshot(
                personalCash: _sessionState.PersonalCash,
                salaryPerMilestone: salary,
                currentMilestoneRent: currentMilestoneRent,
                arrearsFromPreviousMilestones: arrears,
                totalOwedNow: totalOwed,
                paidThisMilestone: paidThisMilestone,
                unpaidRentCount: _sessionState.UnpaidRentCount,
                nextScheduledRentDayNumber: nextRentDayNumber,
                nextScheduledRentDateLabel: nextRentDateLabel,
                nextScheduledRentAmount: nextRentAmount);
        }

        public RentPaymentResult TryPayRent()
        {
            int amountDue = _sessionState.CurrentRentOwed;
            if (amountDue <= 0)
            {
                return RentPaymentResult.NothingToPay;
            }

            if (_sessionState.PersonalCash < amountDue)
            {
                return RentPaymentResult.InsufficientFunds;
            }

            int milestoneIndex = _sessionState.CurrentMilestoneIndex;
            _sessionState.PersonalCash -= amountDue;
            _sessionState.CurrentRentOwed = 0;
            _sessionState.UnpaidRentCount = 0;
            _sessionState.LastSleepHadUnpaidRent = false;
            _sessionState.RecordRentPayment(milestoneIndex, amountDue);

            _eventBus.Publish(new RentPaidEvent(
                milestoneIndex,
                amountDue,
                _sessionState.PersonalCash,
                _sessionState.CurrentRentOwed));

            _eventBus.Publish(new SessionStateChangedEvent());
            return RentPaymentResult.Success;
        }

        // ------------------------------------------------------------------ 4. Decoration Shop

        public bool IsSouvenirDecoration(DecorationItemSO item)
        {
            return GameDatabaseSO.IsSouvenirDecoration(item);
        }

        public bool CanPurchaseDecoration(DecorationItemSO item)
        {
            return item != null &&
                   !string.IsNullOrEmpty(item.Id) &&
                   !IsSouvenirDecoration(item) &&
                   !_sessionState.HasDecoration(item.Id) &&
                   _sessionState.PersonalCash >= item.Price;
        }

        public DecorationPurchaseResult TryBuyDecoration(string decorId)
        {
            DecorationItemSO item = _database.GetDecorationById(decorId);
            return TryBuyDecoration(item);
        }

        public DecorationPurchaseResult TryBuyDecoration(DecorationItemSO item)
        {
            if (item == null || string.IsNullOrEmpty(item.Id) || IsSouvenirDecoration(item))
            {
                return DecorationPurchaseResult.InvalidDecoration;
            }

            if (_sessionState.HasDecoration(item.Id))
            {
                return DecorationPurchaseResult.AlreadyOwned;
            }

            int price = Math.Max(0, item.Price);
            if (_sessionState.PersonalCash < price)
            {
                return DecorationPurchaseResult.InsufficientFunds;
            }

            _sessionState.PersonalCash -= price;
            _sessionState.AddOwnedDecoration(item.Id);

            _eventBus.Publish(new DecorationPurchasedEvent(
                item.Id,
                item.DisplayName,
                price,
                item.SlotIndex,
                _sessionState.PersonalCash));

            _eventBus.Publish(new SessionStateChangedEvent());
            return DecorationPurchaseResult.Success;
        }

        // ------------------------------------------------------------------ 5. Sleep & Advance Day

        public int CompleteEveningAndSleep()
        {
            int completedIndex = _sessionState.CurrentMilestoneIndex;

            // Default to calm evening rest if the player clicked Sleep without explicitly picking an evening activity.
            if (!_sessionState.HasCompletedEveningActivity(completedIndex))
            {
                bool distanced = _sessionState.HasJessicaDistanced ||
                                 _sessionState.JessicaAffinity < GameSessionState.JessicaDistancingThreshold;
                if (!distanced)
                {
                    TryPerformEveningActivity(EveningActivityType.RestAndChatWithJessica);
                }
            }

            bool wasRentSettled = _sessionState.CurrentRentOwed <= 0;

            if (!wasRentSettled)
            {
                _sessionState.UnpaidRentCount++;
                _sessionState.TotalOverdueRentIncidents++;
                _sessionState.LastSleepHadUnpaidRent = true;
                _eventBus.Publish(new RentOverdueEvent(
                    completedIndex,
                    _sessionState.CurrentRentOwed,
                    _sessionState.UnpaidRentCount));
            }
            else
            {
                _sessionState.LastSleepHadUnpaidRent = false;
            }

            int totalMilestones = Math.Max(1, _database.Milestones.Count);
            bool isFinalMilestone = completedIndex + 1 >= totalMilestones;
            if (isFinalMilestone)
            {
                if (_chapterEvaluationService != null)
                {
                    _chapterEvaluationService.EvaluateChapterEnd();
                    return completedIndex;
                }

                _sessionState.ClearCycleEveningRecordsForWrapAround();
            }

            int nextIndex;
            if (_marketSimulator != null)
            {
                nextIndex = _marketSimulator.AdvanceToNextMilestone();
            }
            else
            {
                nextIndex = (completedIndex + 1) % totalMilestones;
                _sessionState.CurrentMilestoneIndex = nextIndex;

                MilestoneSO nextMilestone = _database.GetMilestone(nextIndex);
                if (nextMilestone != null && nextMilestone.RentDueAmount > 0)
                {
                    _sessionState.CurrentRentOwed += nextMilestone.RentDueAmount;
                }

                int dayNumber = nextMilestone != null ? nextMilestone.DayNumber : nextIndex + 1;
                _eventBus.Publish(new MilestoneAdvancedEvent(completedIndex, nextIndex, dayNumber));
                _eventBus.Publish(new SessionStateChangedEvent());
            }

            _eventBus.Publish(new EveningCompletedEvent(
                completedIndex,
                nextIndex,
                wasRentSettled,
                _sessionState.UnpaidRentCount));

            if (_stateMachine != null && _stateMachine.CurrentPhase != GamePhase.Office)
            {
                _stateMachine.TransitionTo(GamePhase.Office);
            }

            return nextIndex;
        }

        // ------------------------------------------------------------------ Cold & Fallback Dialogue Builders

        private EveningDialogueSnapshot BuildColdOffendedDialogue(int milestoneIndex, DialogueNodeSO node)
        {
            string dialogueId = (node != null && !string.IsNullOrEmpty(node.Id))
                ? node.Id
                : FallbackDialoguePrefix + milestoneIndex.ToString(CultureInfo.InvariantCulture);

            string coldText;
            var options = new List<EveningDialogueOption>(2);

            if (_sessionState.JessicaUpsetByMtx)
            {
                coldText =
                    "Hej. Klienci przy ekspresie w kawiarni gadali dziś o Twoim wydawnictwie i agresywnych mikropłatnościach. " +
                    "Naprawdę tak chcesz budować firmę? Wróciłam do siebie, nakarmiłam Piankę i nie mam dziś ochoty na długie rozmowy.";

                options.Add(new EveningDialogueOption(
                    0,
                    "Masz rację, poniosła mnie presja wyniku. Wyłączę to i wrócimy do uczciwego traktowania graczy. Przepraszam, Jess.",
                    "Dobrze to słyszeć... Zależy mi na Tobie, nie na jakimś bezdusznym prezesie. Dobranoc.",
                    relationshipDelta: 4,
                    ethicsDelta: 4));

                options.Add(new EveningDialogueOption(
                    1,
                    "Taki jest dzisiejszy rynek gier, Jessica. Liczy się zysk kwartału, nie sentymenty.",
                    "Świetnie. To pogadaj dziś ze swoim kontem bankowym. Ja idę pisać książkę. Cześć.",
                    relationshipDelta: -9,
                    ethicsDelta: -4));
            }
            else
            {
                coldText = (node != null && !string.IsNullOrWhiteSpace(node.ColdMessageOverride))
                    ? node.ColdMessageOverride
                    : "Znowu zarwałeś noc nad raportami i cały dzień nie dałeś znaku życia. Wróciłam motocyklem ze zmiany w kawiarni do swojego mieszkania i padam z nóg. Dobranoc.";

                options.Add(new EveningDialogueOption(
                    0,
                    "Przepraszam, że znowu przepadłem w tabelkach. Tęsknię za Tobą i małą Pianką — jutro nadrobimy wspólną kawą!",
                    "Trzymam Cię za słowo... Nie chcę rozmawiać wyłącznie z Twoją pocztą głosową. Śpij dobrze.",
                    relationshipDelta: 4,
                    ethicsDelta: 2));

                options.Add(new EveningDialogueOption(
                    1,
                    "Przesadzasz, prowadzę firmę i nie mam czasu odpisywać co godzinę.",
                    "Aha. Rozumiem. Nie przeszkadzam więc w wielkim biznesie.",
                    relationshipDelta: -8,
                    ethicsDelta: -2));
            }

            AnsweredDialogueRecord record = _sessionState.FindDialogueAnswer(dialogueId);
            return new EveningDialogueSnapshot(
                dialogueId: dialogueId,
                milestoneIndex: milestoneIndex,
                senderName: _sessionState.JessicaContactName,
                messageText: coldText,
                hasVoiceMessage: false,
                voiceDurationLabel: string.Empty,
                voiceTranscript: string.Empty,
                showKittenPhotoAttachment: false,
                attachmentCaption: string.Empty,
                isColdMood: true,
                isJessicaDistanced: false,
                isContextualFallback: false,
                options: options,
                answeredRecord: record);
        }

        private EveningDialogueSnapshot BuildContextualFallbackDialogue(int milestoneIndex)
        {
            string dialogueId = FallbackDialoguePrefix + milestoneIndex.ToString(CultureInfo.InvariantCulture);
            GameBalanceConfigSO balance = _database.BalanceConfig;

            int targetCash = balance != null ? balance.TargetCompanyCash : 25000;
            bool nearOrAtGoal = _sessionState.CompanyCash >= targetCash;

            string companyComment = nearOrAtGoal
                ? $"Słyszałam, że Twoje wydawnictwo przebiło już ${targetCash.ToString("N0", CultureInfo.InvariantCulture)}!"
                : "To były szalone tygodnie rozkręcania Twojej firmy z drugiego końca miasta!";

            string messageText =
                $"Hej, Panie Wydawco! Właśnie zamknęłam kawiarnię, dojechałam motocyklem do domu, a mała Pianka już mruczy na moim biurku obok szkicu nowego rozdziału powieści. {companyComment} Widzimy się na nocnej kawie po finałowym rozliczeniu?";

            var options = new List<EveningDialogueOption>(2)
            {
                new EveningDialogueOption(
                    0,
                    "Jasne! Zamykam firmowe arkusze i jutro przyjeżdżam do Twojej kawiarni świętować — ucałuj małą Piankę w nosek!",
                    "Najlepsza wiadomość wieczoru! Szykuję świeżo mielone ziarna i drugi kask na przejażdżkę <3",
                    relationshipDelta: 5,
                    ethicsDelta: 2),
                new EveningDialogueOption(
                    1,
                    "Jeszcze dzisiaj muszę przeklikać u siebie w mieszkaniu końcowy bilans portfela.",
                    "Nawet w finałowy wieczór nie puszczasz wykresów? Ech... tylko obiecaj, że w końcu się wyśpisz.",
                    relationshipDelta: -5,
                    ethicsDelta: -1)
            };

            AnsweredDialogueRecord record = _sessionState.FindDialogueAnswer(dialogueId);
            return new EveningDialogueSnapshot(
                dialogueId: dialogueId,
                milestoneIndex: milestoneIndex,
                senderName: _sessionState.JessicaContactName,
                messageText: messageText,
                hasVoiceMessage: false,
                voiceDurationLabel: string.Empty,
                voiceTranscript: string.Empty,
                showKittenPhotoAttachment: _sessionState.LastShiftWasToughDay,
                attachmentCaption: "Pianka pilnuje mojego rękopisu i trzyma łapki za Twój finałowy wynik!",
                isColdMood: false,
                isJessicaDistanced: false,
                isContextualFallback: true,
                options: options,
                answeredRecord: record);
        }
    }
}
