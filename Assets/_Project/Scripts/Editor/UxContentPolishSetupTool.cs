using System;
using System.Collections.Generic;
using System.IO;
using GameMarketSim.Core;
using GameMarketSim.Data;
using GameMarketSim.UI;
using GameMarketSim.World2D;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace GameMarketSim.Editor
{
    /// <summary>
    /// Step 8 setup tool (<c>Tools/Game Market Simulator/8. Setup UX &amp; Content Polish</c>):
    /// 1) Generates ONLY missing audio/sprite files in <c>Assets/_Project/Audio/</c> and <c>Assets/_Project/Art/</c>
    ///    (strictly preserving any existing custom user art/audio assets),
    /// 2) Populates <see cref="GameDatabaseSO"/> with Day 1 Polish onboarding texts, voice clip slots,
    ///    8 indie game offers (adding 3 new games), separated regular vs souvenir decorations, and Marek's 5 daily morning emails,
    /// 3) Non-destructively wires <see cref="ConfirmModalPresenter"/>, updated UI documents, and <see cref="AudioManager"/>
    ///    voice/ambient settings into <c>MainGame.unity</c> without breaking any existing scene links.
    /// </summary>
    public static class UxContentPolishSetupTool
    {
        private const string MenuPath = "Tools/Game Market Simulator/8. Setup UX & Content Polish";
        private const string ConfirmModalObjectName = "ConfirmModalUI";
        private const string TransitionObjectName = "TransitionUI";
        private const string AudioManagerObjectName = "AudioManager";

        private const float OfficeSortingOrder = 10f;
        private const float ApartmentSortingOrder = 20f;
        private const float DailyReportSortingOrder = 30f;
        private const float ChapterEndSortingOrder = 50f;
        private const float ConfirmModalSortingOrder = 65f;
        private const float TransitionSortingOrder = 85f;
        private const float DebugSortingOrder = 100f;

        [MenuItem(MenuPath, false, 8)]
        public static void SetupUxAndContentPolish()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog(
                    "Game Market Simulator",
                    "Wyjdź z trybu Play przed uruchomieniem '8. Setup UX & Content Polish'.",
                    "OK");
                return;
            }

            EditorAssetUtility.EnsureFolders(EditorPaths.RequiredFolders);

            // 1. Strictly non-destructive asset generation: NEVER overwrite existing files in Art/ or Audio/
            PlaceholderArtGenerator.GenerateMissingSprites();
            ProceduralAudioGenerator.GenerateMissingAudioAssets();

            // 2. Update GameDatabaseSO (onboarding Polish texts, 8 game offers, 5 separated decorations, 14 emails, voice slots)
            GameDatabaseSO database = UpdateDatabaseAndContent();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 3. Non-destructively wire ConfirmModalUI, AudioManager voice/volume, and refreshed UXMLs into MainGame.unity
            WireMainScene(database);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log(
                "[UxContentPolishSetupTool] Step 8 completed! " +
                "Updated GameDatabaseSO (Day 1 onboarding Polish texts, 8 game offers, 3 shop items + 2 Jessica souvenirs, " +
                "5 daily morning Marek briefings + 8 game analysis emails, voice clip slots), wired ConfirmModalUI & AudioManager " +
                "into MainGame.unity, and preserved all existing custom files in Assets/_Project/Art/ and Assets/_Project/Audio/.");
        }

        // ------------------------------------------------------------------ 1. GameDatabaseSO & Content Assets

        private static GameDatabaseSO UpdateDatabaseAndContent()
        {
            var database = AssetDatabase.LoadAssetAtPath<GameDatabaseSO>(EditorPaths.GameDatabase);
            if (database == null)
            {
                MvpAssetGenerator.GenerateMvpDataAssets();
                database = EditorAssetUtility.LoadRequiredAsset<GameDatabaseSO>(EditorPaths.GameDatabase);
            }

            GameOfferSO[] offers = GenerateEightGameOffers();
            DecorationItemSO[] decorations = GenerateSeparatedDecorations();
            DialogueNodeSO[] dialogues = EnsureDialoguesPreserveVoiceClips(database);
            EmailTemplateSO[] emails = GenerateFourteenEmailTemplates();

            EditorAssetUtility.SetObjectReferenceArray(database, "gameOffers", offers);
            EditorAssetUtility.SetObjectReferenceArray(database, "decorations", decorations);
            if (dialogues != null && dialogues.Length > 0)
            {
                EditorAssetUtility.SetObjectReferenceArray(database, "dialogues", dialogues);
            }

            EditorAssetUtility.SetObjectReferenceArray(database, "emailTemplates", emails);

            PopulateDatabaseOnboardingAndAudioSlots(database);

            EditorUtility.SetDirty(database);
            return database;
        }

        private static void PopulateDatabaseOnboardingAndAudioSlots(GameDatabaseSO database)
        {
            var so = new SerializedObject(database);

            // Preserve any custom sprite/audio already dragged into GameDatabaseSO by the user
            SerializedProperty marekAvatarProp = FindRequired(so, "marekAvatar");
            if (marekAvatarProp.objectReferenceValue == null)
            {
                marekAvatarProp.objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(EditorPaths.AvatarMarek);
            }

            SerializedProperty defaultVoiceProp = FindRequired(so, "defaultJessicaVoiceClip");
            if (defaultVoiceProp.objectReferenceValue == null)
            {
                defaultVoiceProp.objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(EditorPaths.AudioSfxJessicaVoiceDefault);
            }

            SerializedProperty voiceByDayProp = FindRequired(so, "jessicaVoiceClipsByDay");
            if (voiceByDayProp.arraySize < 5)
            {
                int prevSize = voiceByDayProp.arraySize;
                voiceByDayProp.arraySize = 5;
                for (int i = prevSize; i < 5; i++)
                {
                    voiceByDayProp.GetArrayElementAtIndex(i).objectReferenceValue = null;
                }
            }

            // Populate Polish onboarding texts only when empty so user Inspector edits are preserved
            SetStringIfEmpty(so, "officeBriefingTag", GameDatabaseSO.DefaultOfficeBriefingTag);
            SetStringIfEmpty(so, "officeBriefingSender", GameDatabaseSO.DefaultOfficeBriefingSender);
            SetStringIfEmpty(so, "officeBriefingTitle", GameDatabaseSO.DefaultOfficeBriefingTitle);
            SetStringIfEmpty(so, "officeBriefingBody", GameDatabaseSO.DefaultOfficeBriefingBody);
            SetStringIfEmpty(so, "officeBriefingConfirmButton", GameDatabaseSO.DefaultOfficeBriefingConfirmButton);

            SetStringIfEmpty(so, "phoneTutorialCard1Title", GameDatabaseSO.DefaultPhoneTutorialCard1Title);
            SetStringIfEmpty(so, "phoneTutorialCard1Body", GameDatabaseSO.DefaultPhoneTutorialCard1Body);
            SetStringIfEmpty(so, "phoneTutorialCard2Title", GameDatabaseSO.DefaultPhoneTutorialCard2Title);
            SetStringIfEmpty(so, "phoneTutorialCard2Body", GameDatabaseSO.DefaultPhoneTutorialCard2Body);
            SetStringIfEmpty(so, "phoneTutorialCard3Title", GameDatabaseSO.DefaultPhoneTutorialCard3Title);
            SetStringIfEmpty(so, "phoneTutorialCard3Body", GameDatabaseSO.DefaultPhoneTutorialCard3Body);
            SetStringIfEmpty(so, "phoneTutorialNextButton", GameDatabaseSO.DefaultPhoneTutorialNextButton);
            SetStringIfEmpty(so, "phoneTutorialFinishButton", GameDatabaseSO.DefaultPhoneTutorialFinishButton);
            SetStringIfEmpty(so, "phoneTutorialSkipButton", GameDatabaseSO.DefaultPhoneTutorialSkipButton);

            ApplyAndMarkDirty(so, database);
        }

        private static GameOfferSO[] GenerateEightGameOffers()
        {
            var specs = new (string fileName, string id, string title, string dev, string genre, int cost, int suggestedPrice, int demand, int quality, bool multi, int unlockIndex, string pitch)[]
            {
                (
                    "Offer_01_KociaKawiarnia.asset",
                    "offer_kocia_kawiarnia",
                    "Kocia Kawiarnia: Pixel Brew",
                    "Mruczek Studio",
                    "Symulator / Cozy",
                    2200,
                    15,
                    340,
                    74,
                    false,
                    0,
                    "Uroczy symulator prowadzenia kawiarni z przygarniętymi kotami. Bezpieczny debiut i bardzo ciepła społeczność."
                ),
                (
                    "Offer_06_SzeptyPuszczy.asset",
                    "offer_szepty_puszczy",
                    "Szepty Puszczy",
                    "Paprotka Kolektyw",
                    "Przygodowa / Detektywistyczna",
                    2900,
                    18,
                    430,
                    82,
                    false,
                    0,
                    "Klimatyczny kryminał narracyjny osadzony w mglistej Puszczy Białowieskiej. Świetne recenzje prasy i wierni fani fabuły."
                ),
                (
                    "Offer_02_KryptaZaru.asset",
                    "offer_krypta_zaru",
                    "Krypta Żaru",
                    "Kuźnia Pikseli",
                    "Roguelike / Akcja",
                    3800,
                    20,
                    500,
                    79,
                    false,
                    0,
                    "Dynamiczny dungeon crawler z losowymi lochami i wysoką regrywalnością. Świetny stosunek ceny licencji do popytu."
                ),
                (
                    "Offer_07_GildiaAlchemikow.asset",
                    "offer_gildia_alchemikow",
                    "Gildia Alchemików Online",
                    "Kociołek Works",
                    "RPG / Rzemiosło Co-op",
                    4400,
                    22,
                    590,
                    80,
                    true,
                    1,
                    "Sieciowe prowadzenie warsztatu alchemicznego w kooperacji do 4 osób. Wciągająca pętla rozgrywki, lecz wymaga stabilnych serwerów!"
                ),
                (
                    "Offer_03_StacjaOrbita.asset",
                    "offer_stacja_orbita",
                    "Stacja Orbita: Co-op",
                    "Kometa Games",
                    "Survival / Kooperacja",
                    5200,
                    25,
                    680,
                    81,
                    true,
                    1,
                    "Kooperacyjny survival dla 4 graczy na uszkodzonej stacji kosmicznej. Tryb sieciowy wymaga budżetu na serwery!"
                ),
                (
                    "Offer_04_ZelazneTory.asset",
                    "offer_zelazne_tory",
                    "Żelazne Tory: Europa",
                    "Semafor Interactive",
                    "Strategia / Ekonomiczna",
                    6500,
                    30,
                    780,
                    85,
                    false,
                    2,
                    "Rozbudowana strategia kolejowa dla fanów optymalizacji logistyki. Wysoka jakość gwarantuje długą sprzedaż."
                ),
                (
                    "Offer_08_TurboDrift1999.asset",
                    "offer_turbo_drift",
                    "Turbo Drift 1999",
                    "Kaseta Studio",
                    "Wyścigi Arcade / Retro",
                    4800,
                    21,
                    720,
                    84,
                    false,
                    3,
                    "Pełne adrenaliny nocne wyścigi w estetyce lat 90. z syntezatorową ścieżką dźwiękową — idealny pewniak na Sezonową Wyprzedaż!"
                ),
                (
                    "Offer_05_NeonowiKurierzy.asset",
                    "offer_neonowi_kurierzy",
                    "Neonowi Kurierzy Arena",
                    "Turbina Kolektyw",
                    "Party / Strzelanka Online",
                    8000,
                    28,
                    960,
                    89,
                    true,
                    3,
                    "Szalona sieciowa gra imprezowa w cyberpunkowej Warszawie. Murowany hit wyprzedaży, ale mocno obciąża serwery!"
                )
            };

            var results = new GameOfferSO[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                var s = specs[i];
                string path = $"{EditorPaths.DataOffers}/{s.fileName}";
                var asset = EditorAssetUtility.CreateOrLoadAsset<GameOfferSO>(path);
                var so = new SerializedObject(asset);

                FindRequired(so, "id").stringValue = s.id;
                FindRequired(so, "title").stringValue = s.title;
                FindRequired(so, "developerName").stringValue = s.dev;
                FindRequired(so, "genre").stringValue = s.genre;
                FindRequired(so, "licenseCost").intValue = s.cost;
                FindRequired(so, "suggestedPrice").intValue = s.suggestedPrice;
                FindRequired(so, "baseDemand").intValue = s.demand;
                FindRequired(so, "qualityScore").intValue = s.quality;
                FindRequired(so, "isMultiplayer").boolValue = s.multi;
                FindRequired(so, "unlockMilestoneIndex").intValue = s.unlockIndex;
                FindRequired(so, "pitchDescription").stringValue = s.pitch;

                ApplyAndMarkDirty(so, asset);
                results[i] = asset;
            }

            return results;
        }

        private static DecorationItemSO[] GenerateSeparatedDecorations()
        {
            Sprite cactusSprite = AssetDatabase.LoadAssetAtPath<Sprite>(EditorPaths.DecorCactus);
            Sprite mugSprite = AssetDatabase.LoadAssetAtPath<Sprite>(EditorPaths.DecorMug);
            Sprite figurineSprite = AssetDatabase.LoadAssetAtPath<Sprite>(EditorPaths.DecorFigurine);
            Sprite jessicaMugSprite = AssetDatabase.LoadAssetAtPath<Sprite>(EditorPaths.DecorJessicaMug);
            Sprite motorcycleSprite = AssetDatabase.LoadAssetAtPath<Sprite>(EditorPaths.DecorMotorcycle);

            var specs = new (string fileName, string id, string displayName, string desc, int price, int slotIndex, Sprite fallbackSprite, bool isSouvenir, string lockedHint)[]
            {
                (
                    "Decor_01_Kaktus.asset",
                    "decor_cactus",
                    "Sukulent",
                    "Niewymagający zielony sukulent w terakotowej doniczce. Przetrwa każdy gorący okres premierowy na biurku.",
                    180,
                    0,
                    cactusSprite,
                    false,
                    string.Empty
                ),
                (
                    "Decor_02_Kubek.asset",
                    "decor_mug",
                    "Kubek wydawcy",
                    "Klasyczny ceramiczny kubek na poranną kawę podczas przeglądania kontraktów wydawniczych.",
                    240,
                    1,
                    mugSprite,
                    false,
                    string.Empty
                ),
                (
                    "Decor_03_Figurka.asset",
                    "decor_figurine",
                    "Figurka retro RPG",
                    "Kolekcjonerska figurka bohatera klasycznego RPG — duma każdego niezależnego wydawcy gier.",
                    420,
                    2,
                    figurineSprite,
                    false,
                    string.Empty
                ),
                (
                    "Decor_04_KubekJessiki.asset",
                    "decor_jessica_mug",
                    "Kubek z kawiarni Jessiki",
                    "Ulubiony kubek z kawiarni Jessiki z odręcznie narysowanym serduszkiem na opasce — ciepły prezent ze wspólnego wieczoru.",
                    0,
                    3,
                    jessicaMugSprite,
                    true,
                    "Tajemnicza pamiątka pachnąca świeżo mielonym espresso. Odblokujesz ją dzięki dobrej relacji i wspólnie spędzanym wieczorom z Jessicą."
                ),
                (
                    "Decor_05_ModelMotocykla.asset",
                    "decor_motorcycle",
                    "Model motocykla",
                    "Metalowa miniatura czerwonego cafe-racera Jessiki na podstawce — pamiątka nocnych przejażdżek po mieście.",
                    0,
                    4,
                    motorcycleSprite,
                    true,
                    "Ukryta pamiątka związana z największą pasją Jessiki po godzinach. Odblokujesz ją dbając o bliską więź i wspólne wyjścia wieczorem."
                )
            };

            var results = new DecorationItemSO[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                var s = specs[i];
                string path = $"{EditorPaths.DataDecorations}/{s.fileName}";
                var asset = EditorAssetUtility.CreateOrLoadAsset<DecorationItemSO>(path);
                var so = new SerializedObject(asset);

                FindRequired(so, "id").stringValue = s.id;
                FindRequired(so, "displayName").stringValue = s.displayName;
                FindRequired(so, "description").stringValue = s.desc;
                FindRequired(so, "price").intValue = s.price;
                FindRequired(so, "slotIndex").intValue = s.slotIndex;
                FindRequired(so, "isJessicaSouvenir").boolValue = s.isSouvenir;
                FindRequired(so, "lockedHintText").stringValue = s.lockedHint;

                SerializedProperty spriteProp = FindRequired(so, "sprite");
                if (spriteProp.objectReferenceValue == null && s.fallbackSprite != null)
                {
                    spriteProp.objectReferenceValue = s.fallbackSprite;
                }

                ApplyAndMarkDirty(so, asset);
                results[i] = asset;
            }

            return results;
        }

        private static DialogueNodeSO[] EnsureDialoguesPreserveVoiceClips(GameDatabaseSO database)
        {
            var existingList = new List<DialogueNodeSO>();
            if (database.Dialogues != null)
            {
                for (int i = 0; i < database.Dialogues.Count; i++)
                {
                    if (database.Dialogues[i] != null)
                    {
                        existingList.Add(database.Dialogues[i]);
                    }
                }
            }

            return existingList.ToArray();
        }

        private static EmailTemplateSO[] GenerateFourteenEmailTemplates()
        {
            var specs = new (string fileName, string id, EmailCategory cat, int milestoneIndex, string sender, string subject, string relatedOfferId, string body)[]
            {
                // --- 5 Daily Morning Briefings from Marek (Days 1..5) ---
                (
                    "Email_00_PowitanieAnalityka.asset",
                    "email_template_welcome",
                    EmailCategory.WelcomeStrategy,
                    0,
                    "Marek Kowalski — Twój Analityk",
                    "Poranny raport Dnia 1: Plan na 1. kwartał ($25,000) i otwarcie Rynku",
                    string.Empty,
                    "Cześć Szefie! Witaj przy sterach naszego wydawnictwa gier indie.\n\n" +
                    "Cele zarządu na koniec Dnia 5:\n" +
                    "• Budżet firmy: minimum $25,000 na koncie wydawnictwa,\n" +
                    "• Portfolio: minimum 2 rentowne gry z dodatnim bilansem netto,\n" +
                    "• Prywatnie: pamiętaj o opłacaniu czynszu ($600 w Dniu 2 oraz $600 w Dniu 4) z Konta osobistego.\n\n" +
                    "Rekomendacja na poranek Dnia 1:\n" +
                    "• Na Rynku czekają aż 3 świeże licencje: bezpieczna „Kocia Kawiarnia: Pixel Brew” ($2,200), fabularne „Szepty Puszczy” ($2,900) oraz dynamiczna „Krypta Żaru” ($3,800). Dysponując $10,000 kapitału, możesz śmiało podpisać od razu 2 tytuły!\n\n" +
                    "UWAGA NA KONKURENCJĘ: Wielkie korporacje (m.in. Goliath Interactive) przejmują oferty wiszące na rynku bez decyzji przez 2 dni z rzędu.\n\n" +
                    "— Marek Kowalski, Dział Analiz"
                ),
                (
                    "Email_00b_Poranek_Dzien2.asset",
                    "email_morning_day2",
                    EmailCategory.MarketNotice,
                    1,
                    "Marek Kowalski — Twój Analityk",
                    "Poranny raport Dnia 2: Wejście gier Co-op na giełdę i ruchy rywali",
                    string.Empty,
                    "Dzień dobry Szefie! Pierwsza zmiana za nami, a na rynku robi się gorąco — gracze szukają dziś wspólnej zabawy sieciowej.\n\n" +
                    "Rekomendacja operacyjna na Dzień 2:\n" +
                    "• Na giełdę trafiły dwie mocne gry wieloosobowe: „Gildia Alchemików Online” ($4,400) oraz „Stacja Orbita: Co-op” ($5,200). Po zakupie gry Multiplayer od razu ustaw suwak Budżetu serwerów!\n" +
                    "• Jeśli na Rynku widnieje oferta z ostrzeżeniem „Ostatni dzień! Konkurencja”, to ostatnia szansa na jej zakup przed przejęciem przez korporację.\n\n" +
                    "UWAGA PRYWATNA: Dziś wieczorem mija termin pierwszego czynszu za mieszkanie ($600 z Konta prywatnego).\n\n" +
                    "— Marek Kowalski, Dział Analiz"
                ),
                (
                    "Email_00c_Poranek_Dzien3.asset",
                    "email_morning_day3",
                    EmailCategory.MarketNotice,
                    2,
                    "Marek Kowalski — Twój Analityk",
                    "Poranny raport Dnia 3: Chwilowy zastój przed Wielką Wyprzedażą!",
                    string.Empty,
                    "Cześć! Widzę w telemetrii sklepów wyraźne wyhamowanie popytu — gracze trzymają portfele w gotowości na jutrzejszą Sezonową Wyprzedaż.\n\n" +
                    "Rekomendacja przed wyprzedażą:\n" +
                    "• Obniż dziś ceny starszych gier w portfolio o $2–$3 względem ceny bazowej, aby podtrzymać sprzedaż mimo chłodniejszego rynku.\n" +
                    "• Na Rynku pojawiła się świetna strategia „Żelazne Tory: Europa” ($6,500) — jeśli budżet pozwala, warto rozbudować katalog przed jutrzejszym boomem.\n" +
                    "• Zostaw rezerwę gotówki w Budżecie firmy na jutrzejsze kampanie marketingowe!\n\n" +
                    "UWAGA NA KONKURENCJĘ: Skauci Titan Games Corp polują dziś na niezakupione wczoraj licencje Co-op.\n\n" +
                    "— Marek Kowalski, Dział Analiz"
                ),
                (
                    "Email_00d_Poranek_Dzien4.asset",
                    "email_morning_day4",
                    EmailCategory.MarketNotice,
                    3,
                    "Marek Kowalski — Twój Analityk",
                    "Poranny raport Dnia 4: SEZONOWA WYPRZEDAŻ wystartowała — pełna moc!",
                    string.Empty,
                    "Szefie, sklepy zapłonęły na zielono! Ruszyła Wielka Wyprzedaż Sezonowa i tłumy graczy szturmują karty naszych tytułów.\n\n" +
                    "Rekomendacja na szczyt sprzedaży:\n" +
                    "• Ustaw atrakcyjne ceny promocyjne (ok. $1–$3 poniżej progu sugerowanego), aby wykręcić rekordowy wolumen sprzedanych kopii.\n" +
                    "• Uruchom „Kampanię marketingową” dla naszego najmocniejszego tytułu — w trakcie wyprzedaży zwrot z promocji jest najwyższy! Sprawdź też nowe hity na Rynku: „Turbo Drift 1999” oraz „Neonowi Kurierzy Arena”.\n\n" +
                    "UWAGA NA SERWERY: Ruch online jest dziś znacznie wyższy niż zwykle — koniecznie zwiększ Budżet serwerów w grach sieciowych (i rozważ czynsz $600 wieczorem)!\n\n" +
                    "— Marek Kowalski, Dział Analiz"
                ),
                (
                    "Email_00e_Poranek_Dzien5.asset",
                    "email_morning_day5",
                    EmailCategory.MarketNotice,
                    4,
                    "Marek Kowalski — Twój Analityk",
                    "Poranny raport Dnia 5: Ostatnia zmiana przed zamknięciem kwartału!",
                    string.Empty,
                    "To już finałowy poranek Rozdziału 1! Wieczorem po tej zmianie podsumujemy kapitał wydawnictwa ($25,000) oraz liczbę rentownych gier (min. 2).\n\n" +
                    "Rekomendacja na finał:\n" +
                    "• Przejrzyj bilans każdej gry w Portfolio — jeśli któremuś tytułowi brakuje niewiele do wyjścia na plus, dopasuj cenę pod wysoki popyt.\n" +
                    "• Zadbaj o bezawaryjne serwery, aby utrzymać wysoką ocenę graczy i zdobyć prestiżową rangę A w Wyniku Wydawcy.\n" +
                    "• Jeśli cel finansowy jest bezpieczny, nie psuj reputacji agresywnymi mikropłatnościami na ostatniej prostej!\n\n" +
                    "Powodzenia, Szefie — cała redakcja trzyma kciuki!\n— Marek Kowalski, Dział Analiz"
                ),

                // --- 8 Per-Game Analysis Emails ---
                (
                    "Email_01_Analiza_KociaKawiarnia.asset",
                    "email_template_kocia_kawiarnia",
                    EmailCategory.GameAnalysis,
                    -1,
                    "Marek Kowalski — Analityk Rynku",
                    "Analiza wydawnicza: „Kocia Kawiarnia: Pixel Brew”",
                    "offer_kocia_kawiarnia",
                    "Świetny ruch na spokojne otwarcie katalogu! Przeanalizowałem odbiorców gry „Kocia Kawiarnia: Pixel Brew” (Mruczek Studio):\n\n" +
                    "Rekomendacje dla tytułu:\n" +
                    "• Optymalny przedział ceny: $14 – $16 (cena bazowa $15). Społeczność cozy uwielbia uczciwe wyceny; powyżej $19 popyt szybko maleje.\n" +
                    "• Infrastruktura sieciowa: Gra jednoosobowa (Singleplayer) — brak kosztów serwerów.\n" +
                    "• Rozwój: Wdrożenie „Patch i optymalizacja” podniesie ocenę graczy i zapewni stabilny dochód przez cały kwartał."
                ),
                (
                    "Email_07_Analiza_SzeptyPuszczy.asset",
                    "email_template_szepty_puszczy",
                    EmailCategory.GameAnalysis,
                    -1,
                    "Marek Kowalski — Analityk Rynku",
                    "Analiza wydawnicza: „Szepty Puszczy” — perełka fabularna",
                    "offer_szepty_puszczy",
                    "Bardzo ciekawy nabytek! „Szepty Puszczy” (Paprotka Kolektyw) przyciągają graczy wysoką jakością scenariusza:\n\n" +
                    "Rekomendacje dla tytułu:\n" +
                    "• Optymalny przedział ceny: $17 – $20 (cena sugerowana $18). Na wyprzedaży warto zejść w okolice $16, aby przyciągnąć szeroką widownię.\n" +
                    "• Infrastruktura sieciowa: Gra Singleplayer — $0 kosztów utrzymania serwerów.\n" +
                    "• Wskazówka: Wysoka ocena startowa sprawia, że tytuł zwróci koszt licencji ($2,900) wyjątkowo gładko i bez ryzyka."
                ),
                (
                    "Email_02_Analiza_KryptaZaru.asset",
                    "email_template_krypta_zaru",
                    EmailCategory.GameAnalysis,
                    -1,
                    "Marek Kowalski — Analityk Rynku",
                    "Analiza wydawnicza: „Krypta Żaru” — motor napędowy portfela",
                    "offer_krypta_zaru",
                    "Znakomity kontrakt! „Krypta Żaru” (Kuźnia Pikseli) ma wszystko, by stać się naszym pierwszym dużym przebojem:\n\n" +
                    "Rekomendacje dla tytułu:\n" +
                    "• Optymalny przedział ceny: $18 – $21 (sugerowane $20).\n" +
                    "• Infrastruktura sieciowa: Gra Singleplayer ($0 na serwery).\n" +
                    "• Taktyka: Zleć „Kampanię marketingową” w dniu wyprzedaży sezonowej, aby zmaksymalizować sprzedaż bez sięgania po kontrowersyjne mikrotransakcje."
                ),
                (
                    "Email_08_Analiza_GildiaAlchemikow.asset",
                    "email_template_gildia_alchemikow",
                    EmailCategory.GameAnalysis,
                    -1,
                    "Marek Kowalski — Analityk Rynku",
                    "Analiza wydawnicza: „Gildia Alchemików Online” (Tryb Co-op!)",
                    "offer_gildia_alchemikow",
                    "Wchodzimy w kooperacyjne RPG! „Gildia Alchemików Online” (Kociołek Works) buduje bardzo zaangażowaną społeczność sieciową:\n\n" +
                    "Rekomendacje dla tytułu:\n" +
                    "• Optymalny przedział ceny: $20 – $24 (sugerowane $22).\n" +
                    "• Budżet serwerów (Multiplayer): ustaw suwak w okolicach $380–$480 w zwykły dzień oraz ok. $600–$720 podczas Sezonowej Wyprzedaży!\n" +
                    "• Wskazówka techniczna: „Patch i optymalizacja” trwale odciąży serwery i szybko zwróci się na mniejszych rachunkach za chmurę."
                ),
                (
                    "Email_03_Analiza_StacjaOrbita.asset",
                    "email_template_stacja_orbita",
                    EmailCategory.GameAnalysis,
                    -1,
                    "Marek Kowalski — Analityk Rynku",
                    "Analiza wydawnicza: „Stacja Orbita: Co-op” (UWAGA: Serwery!)",
                    "offer_stacja_orbita",
                    "Mocny tytuł survivalowy w naszym katalogu! „Stacja Orbita: Co-op” wymaga jednak bacznego pilnowania infrastruktury:\n\n" +
                    "Rekomendacje dla tytułu:\n" +
                    "• Optymalny przedział ceny: $23 – $27 (sugerowane $25).\n" +
                    "• Budżet serwerów (Multiplayer): utrzymuj min. $430–$550 na zwykłej zmianie oraz $680–$820 w trakcie Sezonowej Wyprzedaży.\n" +
                    "• Wskazówka: Zlecenie „Patch i optymalizacja” wyraźnie zmniejszy zapotrzebowanie gry na moc serwerową!"
                ),
                (
                    "Email_04_Analiza_ZelazneTory.asset",
                    "email_template_zelazne_tory",
                    EmailCategory.GameAnalysis,
                    -1,
                    "Marek Kowalski — Analityk Rynku",
                    "Analiza wydawnicza: „Żelazne Tory: Europa”",
                    "offer_zelazne_tory",
                    "Prestiżowa strategia ekonomiczna w naszym portfolio! Fani gatunku doceniają wysokie dopracowanie:\n\n" +
                    "Rekomendacje dla tytułu:\n" +
                    "• Optymalny przedział ceny: $28 – $32 (sugerowane $30). Przy słabszej koniunkturze w Dniu 3 warto zejść przejściowo do $26–$27.\n" +
                    "• Infrastruktura sieciowa: Singleplayer ($0 kosztów serwerów).\n" +
                    "• Potencjał: Znakomita jakość (85/100) gwarantuje potężny zysk podczas wyprzedaży w Dniu 4!"
                ),
                (
                    "Email_09_Analiza_TurboDrift.asset",
                    "email_template_turbo_drift",
                    EmailCategory.GameAnalysis,
                    -1,
                    "Marek Kowalski — Analityk Rynku",
                    "Analiza wydawnicza: „Turbo Drift 1999” — przebój wyprzedaży!",
                    "offer_turbo_drift",
                    "Strzał w dziesiątkę na końcówkę kwartału! „Turbo Drift 1999” (Kaseta Studio) rozchodzi się błyskawicznie wśród fanów arcade:\n\n" +
                    "Rekomendacje dla tytułu:\n" +
                    "• Optymalny przedział ceny: $19 – $22 (sugerowane $21). W cenie promocyjnej $19–$20 podczas wyprzedaży potrafi zwrócić koszt licencji już po jednej zmianie!\n" +
                    "• Infrastruktura sieciowa: Singleplayer — zerowe ryzyko awarii serwerów.\n" +
                    "• Taktyka: Połącz premierę z „Kampanią marketingową”, aby wycisnąć maksimum z gorącego okresu zakupowego."
                ),
                (
                    "Email_05_Analiza_NeonowiKurierzy.asset",
                    "email_template_neonowi_kurierzy",
                    EmailCategory.GameAnalysis,
                    -1,
                    "Marek Kowalski — Analityk Rynku",
                    "Analiza wydawnicza: „Neonowi Kurierzy Arena” (Szczytowy ruch online!)",
                    "offer_neonowi_kurierzy",
                    "Mamy w rękach flagowy hit końcówki kwartału! „Neonowi Kurierzy Arena” przyciągają gigantyczną liczbę graczy naraz:\n\n" +
                    "Rekomendacje dla tytułu:\n" +
                    "• Optymalny przedział ceny: $26 – $30 (sugerowane $28).\n" +
                    "• Budżet serwerów (Multiplayer): gra generuje ogromne obciążenie! Ustaw $820–$1,050 na wyprzedaży (lub ok. $620–$750 po wdrożeniu „Patch i optymalizacja”).\n\n" +
                    "UWAGA: Nie zostawiaj tej gry z zerowym budżetem serwerów, bo awaria w szczycie sezonu zaboli finansowo i wizerunkowo!"
                ),

                // --- Competitor Poaching Alert Template ---
                (
                    "Email_06_KonkurencjaPrzejecie.asset",
                    "email_template_competitor_poach",
                    EmailCategory.CompetitorAlert,
                    -1,
                    "Marek Kowalski — Alert Konkurencji",
                    "ALERT RYNKOWY: Konkurencja wykupiła licencję sprzed nosa!",
                    string.Empty,
                    "Szefie, mam pilny meldunek z giełdy wydawniczej.\n\n" +
                    "Gra „{GAME_TITLE}” od studia {DEV_NAME} (wycena licencji: {LICENSE_COST}) czekała na naszą decyzję przez 2 pełne dni z rzędu.\n\n" +
                    "UWAGA: Dziś rano gigant {RIVAL_CORP} wyłożył gotówkę na stół i przejął pełne prawa wydawnicze na wyłączność. Oferta zniknęła z naszego Rynku.\n\n" +
                    "Rekomendacja na przyszłość:\n" +
                    "• Najciekawsze licencje warto zabezpieczać najpóźniej w drugim dniu ich obecności w ofercie!\n\n" +
                    "— Marek Kowalski, Dział Analiz"
                )
            };

            var results = new EmailTemplateSO[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                var s = specs[i];
                string path = $"{EditorPaths.DataEmails}/{s.fileName}";
                var asset = EditorAssetUtility.CreateOrLoadAsset<EmailTemplateSO>(path);
                var so = new SerializedObject(asset);

                FindRequired(so, "id").stringValue = s.id;
                FindRequired(so, "category").enumValueIndex = (int)s.cat;
                FindRequired(so, "milestoneIndex").intValue = s.milestoneIndex;
                FindRequired(so, "senderName").stringValue = s.sender;
                FindRequired(so, "subject").stringValue = s.subject;
                FindRequired(so, "relatedOfferId").stringValue = s.relatedOfferId;
                FindRequired(so, "bodyText").stringValue = s.body;

                ApplyAndMarkDirty(so, asset);
                results[i] = asset;
            }

            return results;
        }

        // ------------------------------------------------------------------ 2. Non-Destructive MainGame.unity Wiring

        private static void WireMainScene(GameDatabaseSO database)
        {
            string absoluteScenePath = EditorAssetUtility.ToAbsolutePath(EditorPaths.MainGameScene);
            if (!File.Exists(absoluteScenePath))
            {
                Debug.LogError(
                    $"[UxContentPolishSetupTool] Scene '{EditorPaths.MainGameScene}' was not found. " +
                    "Run previous setup steps first.");
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != EditorPaths.MainGameScene)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    Debug.LogWarning("[UxContentPolishSetupTool] Scene open cancelled by user.");
                    return;
                }

                activeScene = EditorSceneManager.OpenScene(EditorPaths.MainGameScene, OpenSceneMode.Single);
            }

            GameBootstrap bootstrap = Object.FindFirstObjectByType<GameBootstrap>();
            if (bootstrap == null)
            {
                Debug.LogError($"[UxContentPolishSetupTool] GameBootstrap not found in '{EditorPaths.MainGameScene}'.");
                return;
            }

            if (bootstrap.GameDatabase == null && database != null)
            {
                EditorAssetUtility.SetObjectReference(bootstrap, "gameDatabase", database);
            }

            PanelSettings sharedPanelSettings = ResolveExistingPanelSettings();

            // 1. Refresh existing UI documents while strictly preserving PanelSettings and serialized templates
            RefreshExistingUiDocuments(sharedPanelSettings);

            // 2. Wire ConfirmModalUI (ConfirmModal.uxml + ConfirmModalPresenter)
            var confirmModalAsset = EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.ConfirmModalUxml);
            ConfirmModalPresenter confirmPresenter = ResolveOrCreateConfirmModalObject(sharedPanelSettings, confirmModalAsset);
            EditorAssetUtility.SetObjectReference(bootstrap, "confirmModalPresenter", confirmPresenter);

            // 3. Ensure TransitionUI stays wired with updated TransitionView.uxml
            var transitionViewAsset = EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.TransitionViewUxml);
            TransitionPresenter transitionPresenter = ResolveOrCreateTransitionObject(sharedPanelSettings, transitionViewAsset);
            EditorAssetUtility.SetObjectReference(bootstrap, "transitionPresenter", transitionPresenter);

            // 4. Update AudioManager (raised Office ambient volume + voiceSource + custom-safe clip links)
            AudioManager audioManager = ResolveOrUpdateAudioManagerObject();
            EditorAssetUtility.SetObjectReference(bootstrap, "audioManager", audioManager);

            EditorUtility.SetDirty(confirmPresenter);
            EditorUtility.SetDirty(confirmPresenter.gameObject);
            EditorUtility.SetDirty(transitionPresenter);
            EditorUtility.SetDirty(transitionPresenter.gameObject);
            EditorUtility.SetDirty(audioManager);
            EditorUtility.SetDirty(audioManager.gameObject);
            EditorUtility.SetDirty(bootstrap);

            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
        }

        private static void RefreshExistingUiDocuments(PanelSettings sharedPanelSettings)
        {
            OfficeMonitorPresenter office = Object.FindFirstObjectByType<OfficeMonitorPresenter>();
            if (office != null)
            {
                UIDocument doc = office.GetComponent<UIDocument>();
                if (doc != null)
                {
                    PanelSettings panel = doc.panelSettings != null ? doc.panelSettings : sharedPanelSettings;
                    var asset = EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.OfficeViewUxml);
                    ConfigureRootUiDocument(doc, panel, asset, OfficeSortingOrder);
                }

                EditorUtility.SetDirty(office);
            }

            ApartmentPresenter apartment = Object.FindFirstObjectByType<ApartmentPresenter>();
            if (apartment != null)
            {
                UIDocument doc = apartment.GetComponent<UIDocument>();
                if (doc != null)
                {
                    PanelSettings panel = doc.panelSettings != null ? doc.panelSettings : sharedPanelSettings;
                    var asset = EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.ApartmentViewUxml);
                    ConfigureRootUiDocument(doc, panel, asset, ApartmentSortingOrder);
                }

                var apartmentSo = new SerializedObject(apartment);
                SerializedProperty fallbackPhotoProp = apartmentSo.FindProperty("fallbackKittenPhoto");
                if (fallbackPhotoProp != null && fallbackPhotoProp.objectReferenceValue == null)
                {
                    Sprite piankaSprite = AssetDatabase.LoadAssetAtPath<Sprite>(EditorPaths.PhotoPianka);
                    if (piankaSprite != null)
                    {
                        fallbackPhotoProp.objectReferenceValue = piankaSprite;
                        apartmentSo.ApplyModifiedPropertiesWithoutUndo();
                    }
                }

                EditorUtility.SetDirty(apartment);
            }

            DailyReportPresenter report = Object.FindFirstObjectByType<DailyReportPresenter>();
            if (report != null)
            {
                UIDocument doc = report.GetComponent<UIDocument>();
                if (doc != null && doc.panelSettings == null)
                {
                    var asset = EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.DailyReportViewUxml);
                    ConfigureRootUiDocument(doc, sharedPanelSettings, asset, DailyReportSortingOrder);
                }
            }

            ChapterEndPresenter chapterEnd = Object.FindFirstObjectByType<ChapterEndPresenter>();
            if (chapterEnd != null)
            {
                UIDocument doc = chapterEnd.GetComponent<UIDocument>();
                if (doc != null && doc.panelSettings == null)
                {
                    var asset = EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.ChapterEndViewUxml);
                    ConfigureRootUiDocument(doc, sharedPanelSettings, asset, ChapterEndSortingOrder);
                }
            }

            DebugRoomTogglePresenter debug = Object.FindFirstObjectByType<DebugRoomTogglePresenter>();
            if (debug != null)
            {
                UIDocument doc = debug.GetComponent<UIDocument>();
                if (doc != null && doc.panelSettings == null)
                {
                    var asset = EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.DebugOverlayUxml);
                    ConfigureRootUiDocument(doc, sharedPanelSettings, asset, DebugSortingOrder);
                }
            }
        }

        private static ConfirmModalPresenter ResolveOrCreateConfirmModalObject(
            PanelSettings sharedPanelSettings,
            VisualTreeAsset confirmModalAsset)
        {
            ConfirmModalPresenter existing = Object.FindFirstObjectByType<ConfirmModalPresenter>();
            GameObject modalObject = existing != null ? existing.gameObject : FindRootObjectByName(ConfirmModalObjectName);

            if (modalObject == null)
            {
                modalObject = new GameObject(ConfirmModalObjectName);
            }

            modalObject.name = ConfirmModalObjectName;
            modalObject.SetActive(true);
            if (modalObject.transform.parent != null)
            {
                modalObject.transform.SetParent(null, false);
            }

            UIDocument document = modalObject.GetComponent<UIDocument>();
            if (document == null)
            {
                document = modalObject.AddComponent<UIDocument>();
            }

            PanelSettings panel = document.panelSettings != null ? document.panelSettings : sharedPanelSettings;
            ConfigureRootUiDocument(document, panel, confirmModalAsset, ConfirmModalSortingOrder);

            ConfirmModalPresenter presenter = modalObject.GetComponent<ConfirmModalPresenter>();
            if (presenter == null)
            {
                presenter = modalObject.AddComponent<ConfirmModalPresenter>();
            }

            presenter.enabled = true;
            EditorAssetUtility.SetObjectReference(presenter, "uiDocument", document);
            return presenter;
        }

        private static TransitionPresenter ResolveOrCreateTransitionObject(
            PanelSettings sharedPanelSettings,
            VisualTreeAsset transitionViewAsset)
        {
            TransitionPresenter existing = Object.FindFirstObjectByType<TransitionPresenter>();
            GameObject transitionObject = existing != null ? existing.gameObject : FindRootObjectByName(TransitionObjectName);

            if (transitionObject == null)
            {
                transitionObject = new GameObject(TransitionObjectName);
            }

            transitionObject.name = TransitionObjectName;
            transitionObject.SetActive(true);
            if (transitionObject.transform.parent != null)
            {
                transitionObject.transform.SetParent(null, false);
            }

            UIDocument document = transitionObject.GetComponent<UIDocument>();
            if (document == null)
            {
                document = transitionObject.AddComponent<UIDocument>();
            }

            PanelSettings panel = document.panelSettings != null ? document.panelSettings : sharedPanelSettings;
            ConfigureRootUiDocument(document, panel, transitionViewAsset, TransitionSortingOrder);

            TransitionPresenter presenter = transitionObject.GetComponent<TransitionPresenter>();
            if (presenter == null)
            {
                presenter = transitionObject.AddComponent<TransitionPresenter>();
            }

            presenter.enabled = true;
            EditorAssetUtility.SetObjectReference(presenter, "uiDocument", document);
            return presenter;
        }

        private static AudioManager ResolveOrUpdateAudioManagerObject()
        {
            AudioManager existing = Object.FindFirstObjectByType<AudioManager>();
            GameObject audioObject = existing != null ? existing.gameObject : FindRootObjectByName(AudioManagerObjectName);

            if (audioObject == null)
            {
                audioObject = new GameObject(AudioManagerObjectName);
            }

            audioObject.name = AudioManagerObjectName;
            audioObject.SetActive(true);
            if (audioObject.transform.parent != null)
            {
                audioObject.transform.SetParent(null, false);
            }

            AudioManager manager = audioObject.GetComponent<AudioManager>();
            if (manager == null)
            {
                manager = audioObject.AddComponent<AudioManager>();
            }

            AudioSource[] sources = audioObject.GetComponents<AudioSource>();
            while (sources.Length < 4)
            {
                audioObject.AddComponent<AudioSource>();
                sources = audioObject.GetComponents<AudioSource>();
            }

            ConfigureAudioSource(sources[0], loop: true);
            ConfigureAudioSource(sources[1], loop: true);
            ConfigureAudioSource(sources[2], loop: false);
            ConfigureAudioSource(sources[3], loop: false);

            var so = new SerializedObject(manager);
            FindRequired(so, "ambientSourceA").objectReferenceValue = sources[0];
            FindRequired(so, "ambientSourceB").objectReferenceValue = sources[1];
            FindRequired(so, "sfxSource").objectReferenceValue = sources[2];
            FindRequired(so, "voiceSource").objectReferenceValue = sources[3];

            // Clearly audible Office ambient contrasting with quiet nighttime Apartment
            FindRequired(so, "officeAmbientVolume").floatValue = 0.85f;
            FindRequired(so, "dayReportAmbientVolume").floatValue = 0.50f;
            FindRequired(so, "apartmentAmbientVolume").floatValue = 0.24f;
            FindRequired(so, "endScreenAmbientVolume").floatValue = 0.16f;

            // Preserve any custom AudioClips assigned in Inspector; wire defaults only when null
            SetObjectRefIfNull(so, "officeAmbientClip", AssetDatabase.LoadAssetAtPath<AudioClip>(EditorPaths.AudioAmbientOffice));
            SetObjectRefIfNull(so, "apartmentNightAmbientClip", AssetDatabase.LoadAssetAtPath<AudioClip>(EditorPaths.AudioAmbientApartment));
            SetObjectRefIfNull(so, "uiClickClip", AssetDatabase.LoadAssetAtPath<AudioClip>(EditorPaths.AudioSfxClick));
            SetObjectRefIfNull(so, "emailNotifyClip", AssetDatabase.LoadAssetAtPath<AudioClip>(EditorPaths.AudioSfxEmail));
            SetObjectRefIfNull(so, "phoneMessageClip", AssetDatabase.LoadAssetAtPath<AudioClip>(EditorPaths.AudioSfxPhone));
            SetObjectRefIfNull(so, "paymentClip", AssetDatabase.LoadAssetAtPath<AudioClip>(EditorPaths.AudioSfxPayment));
            SetObjectRefIfNull(so, "serverAlarmClip", AssetDatabase.LoadAssetAtPath<AudioClip>(EditorPaths.AudioSfxServerAlarm));
            SetObjectRefIfNull(so, "transitionStampClip", AssetDatabase.LoadAssetAtPath<AudioClip>(EditorPaths.AudioSfxTransitionStamp));
            SetObjectRefIfNull(so, "defaultJessicaVoiceClip", AssetDatabase.LoadAssetAtPath<AudioClip>(EditorPaths.AudioSfxJessicaVoiceDefault));

            SerializedProperty voiceArrayProp = FindRequired(so, "jessicaVoiceClips");
            if (voiceArrayProp.arraySize < 5)
            {
                int oldSize = voiceArrayProp.arraySize;
                voiceArrayProp.arraySize = 5;
                for (int i = oldSize; i < 5; i++)
                {
                    voiceArrayProp.GetArrayElementAtIndex(i).objectReferenceValue = null;
                }
            }

            ApplyAndMarkDirty(so, manager);
            return manager;
        }

        private static void ConfigureAudioSource(AudioSource source, bool loop)
        {
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.volume = loop ? 0f : 1f;
            EditorUtility.SetDirty(source);
        }

        private static PanelSettings ResolveExistingPanelSettings()
        {
            UIDocument[] docs = Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None);
            for (int i = 0; i < docs.Length; i++)
            {
                if (docs[i] != null && docs[i].panelSettings != null)
                {
                    return docs[i].panelSettings;
                }
            }

            return SceneBootstrapper.ResolveOrCreatePanelSettings();
        }

        private static GameObject FindRootObjectByName(string name)
        {
            Scene activeScene = SceneManager.GetActiveScene();
            GameObject[] roots = activeScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == name)
                {
                    return roots[i];
                }
            }

            return null;
        }

        private static void ConfigureRootUiDocument(
            UIDocument document,
            PanelSettings panelSettings,
            VisualTreeAsset visualTreeAsset,
            float sortingOrder)
        {
            document.enabled = false;

            document.panelSettings = panelSettings;
            document.visualTreeAsset = visualTreeAsset;
            document.sortingOrder = sortingOrder;

            var so = new SerializedObject(document);

            SerializedProperty parentUiProp = so.FindProperty("m_ParentUI");
            if (parentUiProp != null)
            {
                parentUiProp.objectReferenceValue = null;
            }

            SerializedProperty panelProp = so.FindProperty("m_PanelSettings");
            if (panelProp != null)
            {
                panelProp.objectReferenceValue = panelSettings;
            }

            SerializedProperty sourceProp = so.FindProperty("sourceAsset");
            if (sourceProp != null)
            {
                sourceProp.objectReferenceValue = visualTreeAsset;
            }

            SerializedProperty sortingProp = so.FindProperty("m_SortingOrder");
            if (sortingProp != null)
            {
                sortingProp.floatValue = sortingOrder;
            }

            so.ApplyModifiedPropertiesWithoutUndo();

            document.enabled = true;
            EditorUtility.SetDirty(document);
        }

        private static void SetStringIfEmpty(SerializedObject so, string propName, string defaultValue)
        {
            SerializedProperty prop = FindRequired(so, propName);
            if (string.IsNullOrWhiteSpace(prop.stringValue))
            {
                prop.stringValue = defaultValue;
            }
        }

        private static void SetObjectRefIfNull(SerializedObject so, string propName, Object fallbackValue)
        {
            SerializedProperty prop = FindRequired(so, propName);
            if (prop.objectReferenceValue == null && fallbackValue != null)
            {
                prop.objectReferenceValue = fallbackValue;
            }
        }

        private static SerializedProperty FindRequired(SerializedObject serializedObject, string propertyName)
        {
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            if (property == null)
            {
                throw new InvalidOperationException(
                    $"Serialized property '{propertyName}' not found on {serializedObject.targetObject.GetType().Name}.");
            }

            return property;
        }

        private static void ApplyAndMarkDirty(SerializedObject serializedObject, Object target)
        {
            serializedObject.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }
    }
}
