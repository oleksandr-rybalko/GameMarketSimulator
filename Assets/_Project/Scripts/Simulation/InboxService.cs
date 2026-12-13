using System;
using System.Collections.Generic;
using System.Globalization;
using GameMarketSim.Core;
using GameMarketSim.Data;

namespace GameMarketSim.Simulation
{
    /// <summary>
    /// Pure C# domain service managing the PublisherOS Inbox (Poczta):
    /// 1) Seeds Marek's Day 1 morning welcome &amp; quarterly strategy email,
    /// 2) Automatically sends Marek's concrete per-game market &amp; server analysis after each license purchase,
    /// 3) Delivers competitor poaching notifications when rival corporations snap up ignored offers.
    /// Strictly free of UnityEngine dependencies.
    /// </summary>
    public sealed class InboxService : IDisposable
    {
        public const string DefaultAnalystSender = "Marek Kowalski — Analityk Rynku";
        public const string MarketAlertSender = "Marek Kowalski — Alert Konkurencji";
        public const string CommunityManagerSender = "Dorota Nowak — Community Manager";

        private readonly GameSessionState _sessionState;
        private readonly GameDatabaseSO _database;
        private readonly EventBus _eventBus;
        private DailySimulationReport _lastDailyReport;
        private bool _isSubscribed;

        public InboxService(GameSessionState sessionState, GameDatabaseSO database, EventBus eventBus)
        {
            _sessionState = sessionState ?? throw new ArgumentNullException(nameof(sessionState));
            _database = database ?? throw new ArgumentNullException(nameof(database));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));

            Subscribe();
            EnsureMorningBriefingForMilestone(_sessionState.CurrentMilestoneIndex, playSound: false);
        }

        public IReadOnlyList<InboxMessage> Messages => _sessionState.InboxMessages;
        public int UnreadCount => _sessionState.CountUnreadInboxMessages();

        public void Subscribe()
        {
            if (_isSubscribed)
            {
                return;
            }

            _eventBus.Subscribe<GameLicensePurchasedEvent>(HandleGameLicensePurchased);
            _eventBus.Subscribe<CompetitorPoachedOfferEvent>(HandleCompetitorPoachedOffer);
            _eventBus.Subscribe<DailyReportGeneratedEvent>(HandleDailyReportGenerated);
            _eventBus.Subscribe<MilestoneAdvancedEvent>(HandleMilestoneAdvanced);
            _eventBus.Subscribe<SessionRestartedEvent>(HandleSessionRestarted);
            _isSubscribed = true;
        }

        public void Dispose()
        {
            if (!_isSubscribed)
            {
                return;
            }

            _eventBus.Unsubscribe<GameLicensePurchasedEvent>(HandleGameLicensePurchased);
            _eventBus.Unsubscribe<CompetitorPoachedOfferEvent>(HandleCompetitorPoachedOffer);
            _eventBus.Unsubscribe<DailyReportGeneratedEvent>(HandleDailyReportGenerated);
            _eventBus.Unsubscribe<MilestoneAdvancedEvent>(HandleMilestoneAdvanced);
            _eventBus.Unsubscribe<SessionRestartedEvent>(HandleSessionRestarted);
            _isSubscribed = false;
        }

        public bool MarkAsRead(string messageId)
        {
            InboxMessage msg = _sessionState.FindInboxMessage(messageId);
            if (msg == null || msg.IsRead)
            {
                return false;
            }

            msg.IsRead = true;
            _eventBus.Publish(new SessionStateChangedEvent());
            return true;
        }

        public int MarkAllAsRead()
        {
            int changed = 0;
            IReadOnlyList<InboxMessage> all = _sessionState.InboxMessages;
            for (int i = 0; i < all.Count; i++)
            {
                if (!all[i].IsRead)
                {
                    all[i].IsRead = true;
                    changed++;
                }
            }

            if (changed > 0)
            {
                _eventBus.Publish(new SessionStateChangedEvent());
            }

            return changed;
        }

        public void EnsureWelcomeEmail(bool playSound)
        {
            EnsureMorningBriefingForMilestone(0, playSound);
        }

        public void EnsureMorningBriefingForMilestone(int milestoneIndex, bool playSound)
        {
            MilestoneSO milestone = _database.GetMilestone(milestoneIndex);
            int dayNumber = milestone != null ? milestone.DayNumber : Math.Max(1, milestoneIndex + 1);
            string messageId = milestoneIndex == 0
                ? "email_day1_welcome_marek"
                : $"email_morning_briefing_d{dayNumber}";

            if (_sessionState.FindInboxMessage(messageId) != null)
            {
                return;
            }

            string dateLabel = milestone != null ? StripDayPrefix(milestone.DateLabel) : $"Dzień {dayNumber}";
            EmailTemplateSO template = _database.GetMorningBriefingTemplate(milestoneIndex);

            string sender = template != null && !string.IsNullOrWhiteSpace(template.SenderName)
                ? template.SenderName
                : DefaultAnalystSender;

            (EmailCategory fallbackCategory, string fallbackSubject, string fallbackBody) =
                BuildFallbackMorningBriefing(milestoneIndex, dayNumber);

            EmailCategory category = template != null ? template.Category : fallbackCategory;
            string subject = template != null && !string.IsNullOrWhiteSpace(template.Subject)
                ? template.Subject
                : fallbackSubject;
            string body = template != null && !string.IsNullOrWhiteSpace(template.BodyText)
                ? template.BodyText
                : fallbackBody;

            var morningMsg = new InboxMessage(
                messageId: messageId,
                category: category,
                senderName: sender,
                subject: subject,
                body: body,
                dayNumber: dayNumber,
                dateLabel: dateLabel,
                relatedOfferId: string.Empty,
                isRead: false);

            _sessionState.AddInboxMessage(morningMsg, insertAtTop: true);
            _eventBus.Publish(new InboxMessageAddedEvent(
                morningMsg.MessageId,
                morningMsg.Category,
                morningMsg.Subject,
                UnreadCount,
                playSound));
        }

        private (EmailCategory Category, string Subject, string Body) BuildFallbackMorningBriefing(int milestoneIndex, int dayNumber)
        {
            GameBalanceConfigSO balance = _database.BalanceConfig;
            int targetCash = balance != null ? balance.TargetCompanyCash : 25000;
            int reqGames = balance != null ? balance.RequiredProfitableGames : 2;
            CultureInfo inv = CultureInfo.InvariantCulture;

            switch (milestoneIndex)
            {
                case 0:
                    return (
                        EmailCategory.WelcomeStrategy,
                        $"Poranny raport Dnia 1: Plan na kwartał (${targetCash.ToString("N0", inv)}) i pierwsze licencje",
                        $"Cześć Szefie! Witaj w pierwszym poranku naszego wydawnictwa.\n\n" +
                        $"Cele zarządu na koniec Dnia 5:\n" +
                        $"• Budżet firmy: min. ${targetCash.ToString("N0", inv)} na koncie wydawnictwa,\n" +
                        $"• Portfolio: min. {reqGames} rentowne gry z dodatnim bilansem netto,\n" +
                        $"• Prywatnie: pilnuj czynszu za mieszkanie ($600 w Dniu 2 i Dniu 4 z Konta osobistego).\n\n" +
                        $"Rekomendacja na dziś:\n" +
                        $"• Na Rynku czekają świeże oferty indie — bezpieczna „Kocia Kawiarnia: Pixel Brew”, klimatyczne „Szepty Puszczy” oraz dynamiczna „Krypta Żaru”. Na start spokojnie stać nas na 1–2 solidne licencje!\n\n" +
                        $"UWAGA NA KONKURENCJĘ: Wielkie korporacje (m.in. Goliath Interactive) wykupują oferty, które wiszą na rynku niekupione przez 2 dni z rzędu.\n\n" +
                        $"— Marek Kowalski, Twój Analityk");

                case 1:
                    return (
                        EmailCategory.MarketNotice,
                        "Poranny raport Dnia 2: Gry sieciowe na giełdzie i drapieżna konkurencja",
                        "Dzień dobry! Pierwsze wyniki sprzedaży mamy już za sobą, a rynek wyraźnie przyspiesza.\n\n" +
                        "Sytuacja na giełdzie licencji:\n" +
                        "• Pojawiły się nowe tytuły wieloosobowe (Multiplayer) — pamiętaj, że po ich zakupie musisz ustawić suwak Budżetu serwerów, inaczej przeciążenia obniżą oceny graczy!\n\n" +
                        "Rekomendacja na Dzień 2:\n" +
                        "• Wdrożenie „Patch i optymalizacja” w grze sieciowej na stałe zmniejszy koszty utrzymania serwerów i podniesie satysfakcję społeczności.\n" +
                        "• Sprawdź oferty z plakietką „Ostatni dzień! Konkurencja” — jeśli dziś ich nie podpiszemy, jutro rano przejmie je wielka korporacja.\n\n" +
                        "PS. Wieczorem mija termin pierwszego czynszu ($600) — zostaw zapas na Koncie osobistym!\n\n" +
                        "— Marek Kowalski, Twój Analityk");

                case 2:
                    return (
                        EmailCategory.MarketNotice,
                        "Poranny raport Dnia 3: Chwilowe ochłodzenie popytu — szykujmy się na Wyprzedaż!",
                        "Cześć Szefie! Dziś na całym rynku gier widać lekki zastój — gracze wstrzymują zakupy przed jutrzejszą Sezonową Wyprzedażą.\n\n" +
                        "Rekomendacja cenowa na dziś:\n" +
                        "• Obniż ceny naszych starszych gier o $2–$3 na dzisiejszą zmianę, aby utrzymać ruch kupujących mimo słabszej koniunktury.\n" +
                        "• Zachowaj przynajmniej $1,000–$2,000 rezerwy w Budżecie firmy na jutrzejsze kampanie promocyjne lub nową mocną licencję.\n\n" +
                        "UWAGA: Konkurenci z Titan Games Corp krążą wokół wczorajszych ofert — warto dziś zabezpieczyć interesujące nas tytuły przed wielką wyprzedażą!\n\n" +
                        "— Marek Kowalski, Twój Analityk");

                case 3:
                    return (
                        EmailCategory.MarketNotice,
                        "Poranny raport Dnia 4: WIELKA WYPRZEDAŻ SEZONOWA — czas na żniwa!",
                        "Szefie, zaczęło się! Sklepy cyfrowe wystartowały z Wielką Wyprzedażą Sezonową — ruch graczy wystrzelił w górę!\n\n" +
                        "Rekomendacja na szczyt wyprzedaży:\n" +
                        "• Lekka promocja cenowa (ustawienie ceny o $1–$3 poniżej progu sugerowanego) przyciągnie dziś ogromną falę kupujących.\n" +
                        "• To najlepszy moment w całym kwartale na „Kampanię marketingową” dla naszej najmocniejszej gry!\n\n" +
                        "UWAGA NA SERWERY: Podczas wyprzedaży liczba aktywnych graczy online gwałtownie rośnie — koniecznie podnieś Budżet serwerów w grach Multiplayer!\n\n" +
                        "— Marek Kowalski, Twój Analityk");

                default:
                    return (
                        EmailCategory.MarketNotice,
                        $"Poranny raport Dnia {dayNumber}: Finałowa zmiana przed audytem kwartału!",
                        $"Ostatnia prosta, Szefie! Po dzisiejszej zmianie i wieczorze zarząd podsumuje nasz 1. kwartał (cel: ${targetCash.ToString("N0", inv)} oraz min. {reqGames} rentowne gry).\n\n" +
                        "Rekomendacja na finałowy dzień:\n" +
                        "• Dopilnuj, aby gry bliskie progu zwrotu miały uczciwą, atrakcyjną cenę i wyszły na dodatni bilans netto.\n" +
                        "• Sprawdź stabilność serwerów — awaria w ostatnim dniu mocno obniży nasz końcowy Wynik Wydawcy.\n" +
                        "• Unikaj nerwowego włączania agresywnych mikropłatności na finiszu, jeśli cel kapitałowy jest już w zasięgu ręki — szkoda psuć oceny i relacje prywatne!\n\n" +
                        "Trzymam kciuki za rangę A!\n— Marek Kowalski, Twój Analityk");
            }
        }

        private void HandleDailyReportGenerated(DailyReportGeneratedEvent evt)
        {
            _lastDailyReport = evt.Report;
        }

        private void HandleMilestoneAdvanced(MilestoneAdvancedEvent evt)
        {
            if (evt.NewMilestoneIndex >= 1)
            {
                EnsureDorotaCommunityReportForMilestone(evt.NewMilestoneIndex, playSound: false);
            }

            EnsureMorningBriefingForMilestone(evt.NewMilestoneIndex, playSound: true);
        }

        private void HandleSessionRestarted(SessionRestartedEvent restarted)
        {
            _lastDailyReport = null;
            EnsureMorningBriefingForMilestone(0, playSound: false);
        }

        public void EnsureDorotaCommunityReportForMilestone(int milestoneIndex, bool playSound)
        {
            if (milestoneIndex < 1)
            {
                return;
            }

            MilestoneSO milestone = _database.GetMilestone(milestoneIndex);
            int dayNumber = milestone != null ? milestone.DayNumber : milestoneIndex + 1;
            string messageId = $"email_dorota_community_d{dayNumber}";

            if (_sessionState.FindInboxMessage(messageId) != null)
            {
                return;
            }

            string dateLabel = milestone != null ? StripDayPrefix(milestone.DateLabel) : $"Dzień {dayNumber}";
            (string subject, string body) = BuildDorotaCommunitySummary(dayNumber);

            var communityMsg = new InboxMessage(
                messageId: messageId,
                category: EmailCategory.CommunityReport,
                senderName: CommunityManagerSender,
                subject: subject,
                body: body,
                dayNumber: dayNumber,
                dateLabel: dateLabel,
                relatedOfferId: string.Empty,
                isRead: false);

            _sessionState.AddInboxMessage(communityMsg, insertAtTop: true);
            _eventBus.Publish(new InboxMessageAddedEvent(
                communityMsg.MessageId,
                communityMsg.Category,
                communityMsg.Subject,
                UnreadCount,
                playSound));
        }

        private (string Subject, string Body) BuildDorotaCommunitySummary(int dayNumber)
        {
            IReadOnlyList<OwnedGameRuntime> ownedGames = _sessionState.OwnedGames;
            if (ownedGames == null || ownedGames.Count == 0)
            {
                return (
                    $"Puls społeczności (Dzień {dayNumber}): Gracze czekają na naszą pierwszą premierę",
                    "Cześć! Przejrzałam poranne wzmianki na forach i Discordzie naszego wydawnictwa.\n\n" +
                    "• Społeczność: Kanały są gotowe, ale gracze dopytują, kiedy ogłosimy pierwszy tytuł w katalogu.\n" +
                    "• Wskazówka PR: Nawet mniejsza gra indie z uczciwą ceną szybko zbuduje nam pierwszą grupę fanów.\n\n" +
                    "— Dorota Nowak, Community Manager");
            }

            bool anyCrashed = false;
            bool anyOverloaded = false;
            bool anyMultiplayer = false;
            bool anyHighPrice = false;
            bool anyPromoPrice = false;
            bool anyMtx = _sessionState.UsedAggressiveMtxToday || _sessionState.HasAnyAggressiveMtxActive();

            if (_lastDailyReport?.GameEntries != null && _lastDailyReport.GameEntries.Count > 0)
            {
                for (int i = 0; i < _lastDailyReport.GameEntries.Count; i++)
                {
                    GameDailyReportEntry entry = _lastDailyReport.GameEntries[i];
                    if (entry.IsMultiplayer) anyMultiplayer = true;
                    if (entry.ServerStatus == ServerHealthStatus.Crashed) anyCrashed = true;
                    else if (entry.ServerStatus == ServerHealthStatus.Overloaded) anyOverloaded = true;

                    float ratio = (float)entry.PriceUsed / Math.Max(1, entry.SuggestedPrice);
                    if (ratio >= 1.25f) anyHighPrice = true;
                    else if (ratio <= 0.92f) anyPromoPrice = true;
                }
            }
            else
            {
                for (int i = 0; i < ownedGames.Count; i++)
                {
                    OwnedGameRuntime g = ownedGames[i];
                    if (g?.Offer == null) continue;
                    if (g.Offer.IsMultiplayer) anyMultiplayer = true;
                    int sug = g.Offer.SuggestedPrice > 0 ? g.Offer.SuggestedPrice : 20;
                    float ratio = (float)g.CurrentPrice / sug;
                    if (ratio >= 1.25f) anyHighPrice = true;
                    else if (ratio <= 0.92f) anyPromoPrice = true;
                }
            }

            int avgRating = (int)Math.Round(_sessionState.CalculateAverageGameRating(), MidpointRounding.AwayFromZero);

            string priceLine;
            if (anyMtx)
            {
                priceLine = "• Ceny i monetyzacja: W sieci zawrzało przez agresywne mikropłatności — gracze ostrzegają się w komentarzach.";
            }
            else if (anyHighPrice)
            {
                priceLine = "• Ceny: Na forach pojawiają się narzekania, że część naszego katalogu jest wyceniona zbyt wysoko.";
            }
            else if (anyPromoPrice)
            {
                priceLine = "• Ceny: Gracze chwalą przystępne wyceny i chętnie polecają nasze gry znajomym.";
            }
            else
            {
                priceLine = "• Ceny: Społeczność ocenia nasze ceny jako uczciwe i dobrze dopasowane do jakości gier.";
            }

            string ratingLine = avgRating >= 80
                ? $"• Oceny ({avgRating}%): Świetny odbiór! Streamerzy chwalą dopracowanie naszych tytułów."
                : (avgRating >= 62
                    ? $"• Oceny ({avgRating}%): Nastroje są pozytywne, choć gracze liczą na dalsze aktualizacje."
                    : $"• Oceny ({avgRating}%): W recenzjach widać sporo krytyki — przyda się patch lub korekta polityki.");

            string serverLine;
            if (anyCrashed)
            {
                serverLine = "• Serwery: ALARM na Discordzie! Wczorajsza awaria serwerów wywołała falę skarg na zerwane połączenia.";
            }
            else if (anyOverloaded)
            {
                serverLine = "• Serwery: Gracze zgłaszali wieczorne opóźnienia w trybie sieciowym — warto podnieść budżet chmury.";
            }
            else if (anyMultiplayer)
            {
                serverLine = "• Serwery: Rozgrywki online działały bez zarzutu — ekipy co-op chwalą stabilność połączeń.";
            }
            else
            {
                serverLine = "• Stabilność: Nasze gry singleplayer działają płynnie, na kanałach wsparcia panuje spokój.";
            }

            string subjectMood = anyCrashed
                ? $"Puls społeczności (Dzień {dayNumber}): Skargi na serwery i głosy z sieci"
                : (anyMtx
                    ? $"Puls społeczności (Dzień {dayNumber}): Krytyka monetyzacji w mediach społecznościowych"
                    : $"Puls społeczności (Dzień {dayNumber}): Podsumowanie opinii graczy i social mediów");

            string body =
                "Cześć! Zebrałam krótkie podsumowanie nastrojów z naszych mediów społecznościowych i kart sklepowych:\n\n" +
                $"{priceLine}\n{ratingLine}\n{serverLine}\n\n" +
                "— Dorota Nowak, Community Manager";

            return (subjectMood, body);
        }

        private void HandleGameLicensePurchased(GameLicensePurchasedEvent purchased)
        {
            GameOfferSO offer = _database.GetOfferById(purchased.OfferId);
            if (offer == null)
            {
                return;
            }

            string msgId = $"email_analysis_{offer.Id}";
            if (_sessionState.FindInboxMessage(msgId) != null)
            {
                return;
            }

            MilestoneSO milestone = _database.GetMilestone(_sessionState.CurrentMilestoneIndex);
            int dayNumber = milestone != null ? milestone.DayNumber : _sessionState.CurrentMilestoneIndex + 1;
            string dateLabel = milestone != null ? StripDayPrefix(milestone.DateLabel) : $"Dzień {dayNumber}";

            EmailTemplateSO template = _database.GetAnalysisEmailForOffer(offer.Id);
            string sender = template != null && !string.IsNullOrWhiteSpace(template.SenderName)
                ? template.SenderName
                : DefaultAnalystSender;
            string subject = template != null && !string.IsNullOrWhiteSpace(template.Subject)
                ? template.Subject
                : $"Analiza wydawnicza: „{offer.Title}” — cena i prognoza zwrotu";
            string body = template != null && !string.IsNullOrWhiteSpace(template.BodyText)
                ? template.BodyText
                : BuildDynamicOfferAnalysisBody(offer);

            var analysisMsg = new InboxMessage(
                messageId: msgId,
                category: EmailCategory.GameAnalysis,
                senderName: sender,
                subject: subject,
                body: body,
                dayNumber: dayNumber,
                dateLabel: dateLabel,
                relatedOfferId: offer.Id,
                isRead: false);

            _sessionState.AddInboxMessage(analysisMsg, insertAtTop: true);
            _eventBus.Publish(new InboxMessageAddedEvent(
                analysisMsg.MessageId,
                analysisMsg.Category,
                analysisMsg.Subject,
                UnreadCount,
                playNotificationSound: true));
        }

        private void HandleCompetitorPoachedOffer(CompetitorPoachedOfferEvent poached)
        {
            string msgId = $"email_poached_{poached.OfferId}_d{poached.DayNumber}";
            if (_sessionState.FindInboxMessage(msgId) != null)
            {
                return;
            }

            MilestoneSO milestone = _database.GetMilestone(_sessionState.CurrentMilestoneIndex);
            string dateLabel = milestone != null ? StripDayPrefix(milestone.DateLabel) : $"Dzień {poached.DayNumber}";
            CultureInfo inv = CultureInfo.InvariantCulture;
            string costStr = $"${poached.LicenseCost.ToString("N0", inv)}";

            EmailTemplateSO template = _database.GetCompetitorAlertTemplate();
            string sender = template != null && !string.IsNullOrWhiteSpace(template.SenderName)
                ? template.SenderName
                : MarketAlertSender;

            string subject = $"ALERT RYNKOWY: {poached.RivalCorporationName} przejęła „{poached.GameTitle}”!";
            string body;

            if (template != null && !string.IsNullOrWhiteSpace(template.BodyText))
            {
                body = template.BodyText
                    .Replace("{GAME_TITLE}", poached.GameTitle)
                    .Replace("{DEV_NAME}", poached.DeveloperName)
                    .Replace("{LICENSE_COST}", costStr)
                    .Replace("{RIVAL_CORP}", poached.RivalCorporationName);
            }
            else
            {
                body =
                    $"Szefie, mamy złe wieści z rynku wydawniczego.\n\n" +
                    $"Oferta gry „{poached.GameTitle}” od studia {poached.DeveloperName} ({costStr}) wisiała na rynku bez naszej decyzji przez 2 kolejne dni.\n\n" +
                    $"Dziś rano korporacja {poached.RivalCorporationName} przebiła stawkę i podpisała umowę na wyłączność. Tytuł został bezpowrotnie zdjęty z naszej giełdy ofert.\n\n" +
                    $"Wniosek na kolejne dni: jeśli na rynku pojawi się obiecująca gra, warto zabezpieczyć licencję najpóźniej drugiego dnia jej dostępności.\n\n" +
                    $"— Marek Kowalski, Dział Analiz";
            }

            var alertMsg = new InboxMessage(
                messageId: msgId,
                category: EmailCategory.CompetitorAlert,
                senderName: sender,
                subject: subject,
                body: body,
                dayNumber: poached.DayNumber,
                dateLabel: dateLabel,
                relatedOfferId: poached.OfferId,
                isRead: false);

            _sessionState.AddInboxMessage(alertMsg, insertAtTop: true);
            _eventBus.Publish(new InboxMessageAddedEvent(
                alertMsg.MessageId,
                alertMsg.Category,
                alertMsg.Subject,
                UnreadCount,
                playNotificationSound: true));
        }

        private static string BuildDynamicOfferAnalysisBody(GameOfferSO offer)
        {
            string segmentLabel = offer.SuggestedPrice <= 18
                ? "gra budżetowa"
                : (offer.SuggestedPrice <= 25 ? "średnia półka" : "tytuł premium");

            string serverAdvice = offer.IsMultiplayer
                ? "• Serwery (Multiplayer): Gra wymaga stałego budżetu serwerowego od pierwszej zmiany. Wdrożenie „Patch i optymalizacja” trwale zmniejszy obciążenie sieci."
                : "• Serwery (Singleplayer): Gra jednoosobowa — nie wymaga budżetu serwerów.";

            string marketingAdvice = offer.QualityScore >= 82
                ? "• Marketing: Wysoka jakość sprzyja promocji — „Kampania marketingowa” przyniesie świetny zwrot szczególnie podczas Sezonowej Wyprzedaży."
                : "• Rozwój: Warto zadbać o „Patch i optymalizacja”, aby podnieść ocenę graczy i wydłużyć sprzedaż katalogową.";

            return
                $"Podpisaliśmy kontrakt ze studiem {offer.DeveloperName} na grę „{offer.Title}”.\n\n" +
                $"Rekomendacje dla tytułu:\n" +
                $"• Pozycjonowanie rynkowe: {segmentLabel}. Obserwuj reakcję graczy przy suwaku ceny — zbyt wysoka marża szybko ograniczy popyt.\n" +
                $"{serverAdvice}\n" +
                $"{marketingAdvice}\n\n" +
                "— Marek Kowalski, Dział Analiz";
        }

        private static string StripDayPrefix(string dateLabel)
        {
            if (string.IsNullOrEmpty(dateLabel))
            {
                return string.Empty;
            }

            const string separator = " — ";
            int idx = dateLabel.IndexOf(separator, StringComparison.Ordinal);
            return idx >= 0 && idx + separator.Length < dateLabel.Length
                ? dateLabel.Substring(idx + separator.Length)
                : dateLabel;
        }
    }
}
