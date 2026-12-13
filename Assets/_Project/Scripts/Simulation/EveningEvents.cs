using GameMarketSim.Core;

namespace GameMarketSim.Simulation
{
    public enum DialogueAnswerResult
    {
        Success = 0,
        NoDialogueAvailable = 1,
        AlreadyAnswered = 2,
        InvalidChoice = 3,
        JessicaDistanced = 4
    }

    public enum RentPaymentResult
    {
        Success = 0,
        NothingToPay = 1,
        InsufficientFunds = 2
    }

    public enum DecorationPurchaseResult
    {
        Success = 0,
        InvalidDecoration = 1,
        AlreadyOwned = 2,
        InsufficientFunds = 3
    }

    /// <summary>
    /// Evening personal-time choice before going to sleep (one choice per evening).
    /// </summary>
    public enum EveningActivityType
    {
        OverworkReports = 0,
        RestAndChatWithJessica = 1,
        CoffeeOrGiftForJessica = 2
    }

    public enum EveningActivityResult
    {
        Success = 0,
        AlreadyChosenTonight = 1,
        InsufficientFunds = 2,
        JessicaDistanced = 3
    }

    /// <summary>
    /// Published when the player selects a reply in the evening smartphone chat with Jessica.
    /// </summary>
    public readonly struct JessicaDialogueAnsweredEvent : IGameEvent
    {
        public readonly string DialogueId;
        public readonly int MilestoneIndex;
        public readonly int ChoiceIndex;
        public readonly int RelationshipDelta;
        public readonly int NewJessicaAffinity;
        public readonly int NewEthicsScore;

        public JessicaDialogueAnsweredEvent(
            string dialogueId,
            int milestoneIndex,
            int choiceIndex,
            int relationshipDelta,
            int newJessicaAffinity,
            int newEthicsScore)
        {
            DialogueId = dialogueId;
            MilestoneIndex = milestoneIndex;
            ChoiceIndex = choiceIndex;
            RelationshipDelta = relationshipDelta;
            NewJessicaAffinity = newJessicaAffinity;
            NewEthicsScore = newEthicsScore;
        }
    }

    /// <summary>
    /// Published when the player chooses their evening activity before going to sleep.
    /// </summary>
    public readonly struct EveningActivityExecutedEvent : IGameEvent
    {
        public readonly int MilestoneIndex;
        public readonly EveningActivityType ActivityType;
        public readonly int PersonalCashDelta;
        public readonly int RelationshipDelta;
        public readonly int ReputationDelta;
        public readonly string AwardedDecorationId;
        public readonly string AwardedDecorationName;
        public readonly string SummaryMessage;

        public EveningActivityExecutedEvent(
            int milestoneIndex,
            EveningActivityType activityType,
            int personalCashDelta,
            int relationshipDelta,
            int reputationDelta,
            string awardedDecorationId,
            string awardedDecorationName,
            string summaryMessage)
        {
            MilestoneIndex = milestoneIndex;
            ActivityType = activityType;
            PersonalCashDelta = personalCashDelta;
            RelationshipDelta = relationshipDelta;
            ReputationDelta = reputationDelta;
            AwardedDecorationId = awardedDecorationId ?? string.Empty;
            AwardedDecorationName = awardedDecorationName ?? string.Empty;
            SummaryMessage = summaryMessage ?? string.Empty;
        }
    }

    /// <summary>
    /// Published when the player pays personal rent/bills in the evening smartphone UI.
    /// </summary>
    public readonly struct RentPaidEvent : IGameEvent
    {
        public readonly int MilestoneIndex;
        public readonly int AmountPaid;
        public readonly int RemainingPersonalCash;
        public readonly int RemainingRentOwed;

        public RentPaidEvent(
            int milestoneIndex,
            int amountPaid,
            int remainingPersonalCash,
            int remainingRentOwed)
        {
            MilestoneIndex = milestoneIndex;
            AmountPaid = amountPaid;
            RemainingPersonalCash = remainingPersonalCash;
            RemainingRentOwed = remainingRentOwed;
        }
    }

    /// <summary>
    /// Published when the player ends the evening without paying outstanding personal rent/bills.
    /// </summary>
    public readonly struct RentOverdueEvent : IGameEvent
    {
        public readonly int MilestoneIndex;
        public readonly int UnpaidAmount;
        public readonly int UnpaidRentCount;

        public RentOverdueEvent(int milestoneIndex, int unpaidAmount, int unpaidRentCount)
        {
            MilestoneIndex = milestoneIndex;
            UnpaidAmount = unpaidAmount;
            UnpaidRentCount = unpaidRentCount;
        }
    }

    /// <summary>
    /// Published when the player buys (or receives as a gift from Jessica) an office desk decoration.
    /// Consumed by World2D to display the corresponding sprite on the office desk.
    /// </summary>
    public readonly struct DecorationPurchasedEvent : IGameEvent
    {
        public readonly string DecorationId;
        public readonly string DisplayName;
        public readonly int Price;
        public readonly int SlotIndex;
        public readonly int RemainingPersonalCash;

        public DecorationPurchasedEvent(
            string decorationId,
            string displayName,
            int price,
            int slotIndex,
            int remainingPersonalCash)
        {
            DecorationId = decorationId;
            DisplayName = displayName;
            Price = price;
            SlotIndex = slotIndex;
            RemainingPersonalCash = remainingPersonalCash;
        }
    }

    /// <summary>
    /// Published when the player goes to sleep in the apartment and advances to the next milestone day.
    /// </summary>
    public readonly struct EveningCompletedEvent : IGameEvent
    {
        public readonly int CompletedMilestoneIndex;
        public readonly int NextMilestoneIndex;
        public readonly bool WasRentSettled;
        public readonly int UnpaidRentCount;

        public EveningCompletedEvent(
            int completedMilestoneIndex,
            int nextMilestoneIndex,
            bool wasRentSettled,
            int unpaidRentCount)
        {
            CompletedMilestoneIndex = completedMilestoneIndex;
            NextMilestoneIndex = nextMilestoneIndex;
            WasRentSettled = wasRentSettled;
            UnpaidRentCount = unpaidRentCount;
        }
    }
}
