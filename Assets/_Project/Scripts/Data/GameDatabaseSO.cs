using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameMarketSim.Data
{
    /// <summary>
    /// Central ScriptableObject container referencing balance settings, content assets,
    /// custom voice message clips, and Inspector-editable Day 1 Polish onboarding texts.
    /// </summary>
    [CreateAssetMenu(fileName = "GameDatabase", menuName = "Game Market Simulator/Game Database")]
    public sealed class GameDatabaseSO : ScriptableObject
    {
        public const string DefaultOfficeBriefingTag = "TRANSMISJA NA ŻYWO • ODPRAWA OPERACYJNA";
        public const string DefaultOfficeBriefingSender = "Marek — Twój analityk";
        public const string DefaultOfficeBriefingTitle = "Pierwszy dzień na antenie własnego wydawnictwa!";
        public const string DefaultOfficeBriefingBody =
            "Czołem Szefie! Mikrofony włączone, kawa zaparzona — właśnie startuje Twoje niezależne wydawnictwo gier indie.\n\n" +
            "• Dwa osobne rachunki: z Budżetu firmy finansujesz licencje gier, serwery i rozwój katalogu. Na Konto osobiste trafia Twoja pensja po każdej zmianie — z niego opłacasz mieszkanie i życie prywatne.\n" +
            "• Pierwsze kroki: zajrzyj do zakładki Poczta po mój poranny przegląd rynku, a potem podpisz pierwsze kontrakty na Rynku, zanim wielkie korporacje sprzątną najlepsze licencje sprzed nosa!";
        public const string DefaultOfficeBriefingConfirmButton = "Rozumiem, zaczynamy!";

        public const string DefaultPhoneTutorialCard1Title = "Czat z Jessicą";
        public const string DefaultPhoneTutorialCard1Body =
            "Jessica to Twoja dziewczyna — każdego wieczoru pisze do Ciebie po swojej zmianie w kawiarni. Możesz poświęcić jej chwilę albo zignorować rozmowę dla spraw firmy. Od Twoich decyzji zależy Wasza relacja oraz odkrycie wyjątkowych pamiątek na biurko.";

        public const string DefaultPhoneTutorialCard2Title = "Czynsz i Konto prywatne";
        public const string DefaultPhoneTutorialCard2Body =
            "Pamiętaj, że opłata za wynajmowane mieszkanie (Czynsz) oraz prywatne zakupy są zawsze pobierane z Twojego Konta prywatnego — nigdy z budżetu firmy! Pilnuj rachunków, aby uniknąć eksmisji.";

        public const string DefaultPhoneTutorialCard3Title = "Wybór na resztę nocy";
        public const string DefaultPhoneTutorialCard3Body =
            "Przed snem wybierasz jedną aktywność na wieczór. Zarywanie nocy nad raportami napędza jutrzejszą sprzedaż kosztem relacji, natomiast odpoczynek i wspólny czas z Jessicą pozwalają zachować życiowy balans.";

        public const string DefaultPhoneTutorialNextButton = "Dalej";
        public const string DefaultPhoneTutorialFinishButton = "Gotowe";
        public const string DefaultPhoneTutorialSkipButton = "Pomiń";

        [Header("Core Campaign Content")]
        [SerializeField] private GameBalanceConfigSO balanceConfig;
        [SerializeField] private List<MilestoneSO> milestones = new List<MilestoneSO>();
        [SerializeField] private List<GameOfferSO> gameOffers = new List<GameOfferSO>();
        [SerializeField] private List<DecorationItemSO> decorations = new List<DecorationItemSO>();
        [SerializeField] private List<DialogueNodeSO> dialogues = new List<DialogueNodeSO>();
        [SerializeField] private List<EmailTemplateSO> emailTemplates = new List<EmailTemplateSO>();

        [Header("Portraits & Jessica Voice Clips (.mp3 / .wav)")]
        [SerializeField] private Sprite marekAvatar;
        [SerializeField] private Sprite dorotaAvatar;
        [SerializeField] private AudioClip defaultJessicaVoiceClip;
        [SerializeField] private List<AudioClip> jessicaVoiceClipsByDay = new List<AudioClip>();

        [Header("Onboarding — Dzień 1 Rano w Biurze (Marek)")]
        [SerializeField, TextArea(1, 2)] private string officeBriefingTag = DefaultOfficeBriefingTag;
        [SerializeField, TextArea(1, 2)] private string officeBriefingSender = DefaultOfficeBriefingSender;
        [SerializeField, TextArea(1, 3)] private string officeBriefingTitle = DefaultOfficeBriefingTitle;
        [SerializeField, TextArea(5, 10)] private string officeBriefingBody = DefaultOfficeBriefingBody;
        [SerializeField, TextArea(1, 2)] private string officeBriefingConfirmButton = DefaultOfficeBriefingConfirmButton;

        [Header("Onboarding — Dzień 1 Wieczór w Mieszkaniu (Smartfon 1/3 – 3/3)")]
        [SerializeField, TextArea(1, 2)] private string phoneTutorialCard1Title = DefaultPhoneTutorialCard1Title;
        [SerializeField, TextArea(3, 6)] private string phoneTutorialCard1Body = DefaultPhoneTutorialCard1Body;
        [SerializeField, TextArea(1, 2)] private string phoneTutorialCard2Title = DefaultPhoneTutorialCard2Title;
        [SerializeField, TextArea(3, 6)] private string phoneTutorialCard2Body = DefaultPhoneTutorialCard2Body;
        [SerializeField, TextArea(1, 2)] private string phoneTutorialCard3Title = DefaultPhoneTutorialCard3Title;
        [SerializeField, TextArea(3, 6)] private string phoneTutorialCard3Body = DefaultPhoneTutorialCard3Body;
        [SerializeField, TextArea(1, 2)] private string phoneTutorialNextButton = DefaultPhoneTutorialNextButton;
        [SerializeField, TextArea(1, 2)] private string phoneTutorialFinishButton = DefaultPhoneTutorialFinishButton;
        [SerializeField, TextArea(1, 2)] private string phoneTutorialSkipButton = DefaultPhoneTutorialSkipButton;

        public GameBalanceConfigSO BalanceConfig => balanceConfig;
        public IReadOnlyList<MilestoneSO> Milestones => milestones;
        public IReadOnlyList<GameOfferSO> GameOffers => gameOffers;
        public IReadOnlyList<DecorationItemSO> Decorations => decorations;
        public IReadOnlyList<DialogueNodeSO> Dialogues => dialogues;
        public IReadOnlyList<EmailTemplateSO> EmailTemplates => emailTemplates;

        public Sprite MarekAvatar => marekAvatar;
        public Sprite DorotaAvatar => dorotaAvatar;
        public AudioClip DefaultJessicaVoiceClip => defaultJessicaVoiceClip;
        public IReadOnlyList<AudioClip> JessicaVoiceClipsByDay => jessicaVoiceClipsByDay;

        public string OfficeBriefingTag => OrDefault(officeBriefingTag, DefaultOfficeBriefingTag);
        public string OfficeBriefingSender => OrDefault(officeBriefingSender, DefaultOfficeBriefingSender);
        public string OfficeBriefingTitle => OrDefault(officeBriefingTitle, DefaultOfficeBriefingTitle);
        public string OfficeBriefingBody => OrDefault(officeBriefingBody, DefaultOfficeBriefingBody);
        public string OfficeBriefingConfirmButton => OrDefault(officeBriefingConfirmButton, DefaultOfficeBriefingConfirmButton);

        public string PhoneTutorialCard1Title => OrDefault(phoneTutorialCard1Title, DefaultPhoneTutorialCard1Title);
        public string PhoneTutorialCard1Body => OrDefault(phoneTutorialCard1Body, DefaultPhoneTutorialCard1Body);
        public string PhoneTutorialCard2Title => OrDefault(phoneTutorialCard2Title, DefaultPhoneTutorialCard2Title);
        public string PhoneTutorialCard2Body => OrDefault(phoneTutorialCard2Body, DefaultPhoneTutorialCard2Body);
        public string PhoneTutorialCard3Title => OrDefault(phoneTutorialCard3Title, DefaultPhoneTutorialCard3Title);
        public string PhoneTutorialCard3Body => OrDefault(phoneTutorialCard3Body, DefaultPhoneTutorialCard3Body);
        public string PhoneTutorialNextButton => OrDefault(phoneTutorialNextButton, DefaultPhoneTutorialNextButton);
        public string PhoneTutorialFinishButton => OrDefault(phoneTutorialFinishButton, DefaultPhoneTutorialFinishButton);
        public string PhoneTutorialSkipButton => OrDefault(phoneTutorialSkipButton, DefaultPhoneTutorialSkipButton);

        public MilestoneSO GetMilestone(int milestoneIndex)
        {
            for (int i = 0; i < milestones.Count; i++)
            {
                MilestoneSO milestone = milestones[i];
                if (milestone != null && milestone.Index == milestoneIndex)
                {
                    return milestone;
                }
            }

            if (milestoneIndex >= 0 && milestoneIndex < milestones.Count)
            {
                return milestones[milestoneIndex];
            }

            return null;
        }

        public GameOfferSO GetOfferById(string offerId)
        {
            if (string.IsNullOrEmpty(offerId))
            {
                return null;
            }

            for (int i = 0; i < gameOffers.Count; i++)
            {
                GameOfferSO offer = gameOffers[i];
                if (offer != null && string.Equals(offer.Id, offerId, StringComparison.Ordinal))
                {
                    return offer;
                }
            }

            return null;
        }

        public DecorationItemSO GetDecorationById(string decorId)
        {
            if (string.IsNullOrEmpty(decorId))
            {
                return null;
            }

            for (int i = 0; i < decorations.Count; i++)
            {
                DecorationItemSO item = decorations[i];
                if (item != null && string.Equals(item.Id, decorId, StringComparison.Ordinal))
                {
                    return item;
                }
            }

            return null;
        }

        public DialogueNodeSO GetDialogueForMilestone(int milestoneIndex)
        {
            for (int i = 0; i < dialogues.Count; i++)
            {
                DialogueNodeSO node = dialogues[i];
                if (node != null && node.MilestoneIndex == milestoneIndex)
                {
                    return node;
                }
            }

            return null;
        }

        public EmailTemplateSO GetWelcomeEmailTemplate()
        {
            for (int i = 0; i < emailTemplates.Count; i++)
            {
                EmailTemplateSO template = emailTemplates[i];
                if (template != null && template.Category == EmailCategory.WelcomeStrategy)
                {
                    return template;
                }
            }

            return null;
        }

        public EmailTemplateSO GetAnalysisEmailForOffer(string offerId)
        {
            if (string.IsNullOrEmpty(offerId))
            {
                return null;
            }

            for (int i = 0; i < emailTemplates.Count; i++)
            {
                EmailTemplateSO template = emailTemplates[i];
                if (template != null &&
                    template.Category == EmailCategory.GameAnalysis &&
                    string.Equals(template.RelatedOfferId, offerId, StringComparison.Ordinal))
                {
                    return template;
                }
            }

            return null;
        }

        public EmailTemplateSO GetCompetitorAlertTemplate()
        {
            for (int i = 0; i < emailTemplates.Count; i++)
            {
                EmailTemplateSO template = emailTemplates[i];
                if (template != null && template.Category == EmailCategory.CompetitorAlert)
                {
                    return template;
                }
            }

            return null;
        }

        public EmailTemplateSO GetMorningBriefingTemplate(int milestoneIndex)
        {
            for (int i = 0; i < emailTemplates.Count; i++)
            {
                EmailTemplateSO template = emailTemplates[i];
                if (template != null &&
                    (template.Category == EmailCategory.WelcomeStrategy || template.Category == EmailCategory.MarketNotice) &&
                    template.MilestoneIndex == milestoneIndex)
                {
                    return template;
                }
            }

            if (milestoneIndex == 0)
            {
                return GetWelcomeEmailTemplate();
            }

            return null;
        }

        public AudioClip GetJessicaVoiceClipForMilestone(int milestoneIndex)
        {
            DialogueNodeSO dialogue = GetDialogueForMilestone(milestoneIndex);
            if (dialogue != null && dialogue.VoiceMessageClip != null)
            {
                return dialogue.VoiceMessageClip;
            }

            if (jessicaVoiceClipsByDay != null &&
                milestoneIndex >= 0 &&
                milestoneIndex < jessicaVoiceClipsByDay.Count &&
                jessicaVoiceClipsByDay[milestoneIndex] != null)
            {
                return jessicaVoiceClipsByDay[milestoneIndex];
            }

            return defaultJessicaVoiceClip;
        }

        public static bool IsSouvenirDecoration(DecorationItemSO item)
        {
            if (item == null)
            {
                return false;
            }

            return item.IsJessicaSouvenir ||
                   string.Equals(item.Id, "decor_jessica_mug", StringComparison.Ordinal) ||
                   string.Equals(item.Id, "decor_motorcycle", StringComparison.Ordinal);
        }

        private static string OrDefault(string value, string fallback)
        {
            return string.IsNullOrWhiteSpace(value) ? fallback : value;
        }
    }
}
