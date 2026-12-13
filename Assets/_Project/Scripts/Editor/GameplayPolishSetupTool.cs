using System;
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
    /// Step 7 setup tool:
    /// 1) Generates clean procedural .wav audio assets (office/apartment ambients + UI/gameplay SFX),
    /// 2) Generates Step 7 sprites (Jessica's cafe cup, motorcycle model, kitten Pianka photo),
    /// 3) Updates GameDatabaseSO with Marek's emails, 5 desk decorations, and 5 lore-accurate Jessica dialogues,
    /// 4) Non-destructively wires 5 desk slots, TransitionUI, and AudioManager into MainGame.unity
    ///    without breaking any existing PanelSettings, GameDatabaseSO, or UI presenter links.
    /// </summary>
    public static class GameplayPolishSetupTool
    {
        private const string MenuPath = "Tools/Game Market Simulator/7. Setup Gameplay & Atmosphere Polish";
        private const string TransitionObjectName = "TransitionUI";
        private const string AudioManagerObjectName = "AudioManager";

        private const float OfficeSortingOrder = 10f;
        private const float ApartmentSortingOrder = 20f;
        private const float DailyReportSortingOrder = 30f;
        private const float ChapterEndSortingOrder = 50f;
        private const float TransitionSortingOrder = 85f;
        private const float DebugSortingOrder = 100f;
        private const int DecorationSortingOrder = 10;

        // 5 non-overlapping desk decoration positions in 1920x1080 background pixel space (bottom-left origin).
        // Slots 0..2 keep Kaktus, Kubek, Figurka; Slot 3 = Kubek z kawiarni Jessiki (left desk); Slot 4 = Model motocykla (front-right desk below bezel).
        internal static readonly Vector2[] FiveDeskSlotPixelPositions =
        {
            new Vector2(110f, 192f),
            new Vector2(1695f, 192f),
            new Vector2(1835f, 192f),
            new Vector2(238f, 180f),
            new Vector2(1460f, 168f)
        };

        [MenuItem(MenuPath, false, 7)]
        public static void SetupGameplayAndAtmospherePolish()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog(
                    "Game Market Simulator",
                    "Exit Play Mode before running '7. Setup Gameplay & Atmosphere Polish'.",
                    "OK");
                return;
            }

            EditorAssetUtility.EnsureFolders(EditorPaths.RequiredFolders);

            // 1. Generate new sprites + procedural WAV audio
            PlaceholderArtGenerator.GenerateStep7Sprites();
            ProceduralAudioGenerator.GenerateAllAudioAssets();

            // 2. Update GameDatabaseSO (emails, 5 decorations, 5 lore-accurate Jessica dialogues)
            GameDatabaseSO database = UpdateGameDatabaseContent();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 3. Non-destructively wire MainGame.unity
            WireMainScene(database);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log(
                "[GameplayPolishSetupTool] Step 7 completed! Generated 8 procedural .wav clips, 5 desk decorations, " +
                "7 email templates, 5 lore-accurate Jessica dialogues (with voice notes & kitten Pianka photo), " +
                "and wired TransitionUI + AudioManager + 5 desk slots into MainGame.unity while preserving all existing links.");
        }

        // ------------------------------------------------------------------ 1. GameDatabaseSO Content Generation

        private static GameDatabaseSO UpdateGameDatabaseContent()
        {
            var database = AssetDatabase.LoadAssetAtPath<GameDatabaseSO>(EditorPaths.GameDatabase);
            if (database == null)
            {
                MvpAssetGenerator.GenerateMvpDataAssets();
                database = EditorAssetUtility.LoadRequiredAsset<GameDatabaseSO>(EditorPaths.GameDatabase);
            }

            DecorationItemSO[] decorations = GenerateFiveDecorations();
            DialogueNodeSO[] dialogues = GenerateLoreDialogues();
            EmailTemplateSO[] emails = GenerateEmailTemplates();

            EditorAssetUtility.SetObjectReferenceArray(database, "decorations", decorations);
            EditorAssetUtility.SetObjectReferenceArray(database, "dialogues", dialogues);
            EditorAssetUtility.SetObjectReferenceArray(database, "emailTemplates", emails);

            EditorUtility.SetDirty(database);
            return database;
        }

        private static DecorationItemSO[] GenerateFiveDecorations()
        {
            Sprite cactusSprite = EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.DecorCactus);
            Sprite mugSprite = EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.DecorMug);
            Sprite figurineSprite = EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.DecorFigurine);
            Sprite jessicaMugSprite = EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.DecorJessicaMug);
            Sprite motorcycleSprite = EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.DecorMotorcycle);

            var specs = new (string fileName, string id, string displayName, string desc, int price, int slotIndex, Sprite sprite)[]
            {
                (
                    "Decor_01_Kaktus.asset",
                    "decor_cactus",
                    "Kaktus biurowy",
                    "Niewymagający sukulent w terakotowej doniczce. Przetrwa każdy gorący okres premierowy w biurze.",
                    180,
                    0,
                    cactusSprite
                ),
                (
                    "Decor_02_Kubek.asset",
                    "decor_mug",
                    "Kubek wydawcy",
                    "Klasyczny ceramiczny kubek na poranną kawę podczas przeglądania kontraktów indie.",
                    240,
                    1,
                    mugSprite
                ),
                (
                    "Decor_03_Figurka.asset",
                    "decor_figurine",
                    "Figurka retro RPG",
                    "Kolekcjonerska figurka bohatera klasycznego RPG — duma każdego niezależnego wydawcy.",
                    420,
                    2,
                    figurineSprite
                ),
                (
                    "Decor_04_KubekJessiki.asset",
                    "decor_jessica_mug",
                    "Kubek z kawiarni Jessiki",
                    "Firmowy kubek z kawiarni, w której pracuje Jessica, z narysowanym przez nią serduszkiem na opasce (lub pamiątka ze spotkania!).",
                    320,
                    3,
                    jessicaMugSprite
                ),
                (
                    "Decor_05_ModelMotocykla.asset",
                    "decor_motorcycle",
                    "Model motocykla",
                    "Metalowa miniatura czerwonego cafe-racera Jessiki na podstawce — przypomina o wieczornych przejażdżkach po mieście.",
                    520,
                    4,
                    motorcycleSprite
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
                FindRequired(so, "sprite").objectReferenceValue = s.sprite;

                ApplyAndMarkDirty(so, asset);
                results[i] = asset;
            }

            return results;
        }

        private static DialogueNodeSO[] GenerateLoreDialogues()
        {
            Sprite jessicaAvatar = EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.AvatarJessica);
            Sprite piankaPhoto = EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.PhotoPianka);

            var specs = new (
                string fileName,
                string id,
                int milestoneIndex,
                string message,
                bool hasVoice,
                string voiceDuration,
                string voiceTranscript,
                Sprite photo,
                string photoCaption,
                string coldOverride,
                DialogueChoice choiceA,
                DialogueChoice choiceB)[]
            {
                (
                    "Dialogue_01_PierwszyDzien.asset",
                    "dialogue_jessica_01",
                    0,
                    "Hej Panie Prezesie! Właśnie zamknęłam kawiarnię, dojechałam motocyklem do mojego mieszkania i zdjęłam kask — a mała Pianka od progu wspina się po mojej kurtce! Jak minął Twój pierwszy dzień we własnym wydawnictwie po drugiej stronie miasta?",
                    true,
                    "0:19",
                    "„Słyszysz ten mały traktorek w tle? Pianka ugniata mój rękopis powieści i każe zapytać, czy nie zjadłeś dziś ze stresu wszystkich długopisów w biurze!”",
                    null,
                    string.Empty,
                    "Wróciłam ze zmiany w kawiarni do siebie. Widziałam, co dzieje się wokół Twojej firmy. Nie mam dziś siły na długie rozmowy.",
                    new DialogueChoice(
                        "Emocji co niemiara, ale ruszyliśmy! Odpocznij po zmianie za barem, ucałuj Piankę i opowiedz, jak idzie nowy rozdział książki.",
                        "Ooo, pamiętasz o moim rozdziale! Napisałam dziś dwie strony na zapleczu między jednym flat white a drugim. Jutro trzymam kciuki za Twoje gry <3",
                        relationshipDelta: 8,
                        ethicsDelta: 2),
                    new DialogueChoice(
                        "Ledwo mam czas spojrzeć w telefon, siedzę u siebie nad kalkulacją marży. Pogadamy kiedy indziej.",
                        "Pierwszy dzień i już przegrywam z Excelem na odległość? Ech... tylko nie zarwij całej nocy nad tymi tabelkami.",
                        relationshipDelta: -5,
                        ethicsDelta: 0)
                ),
                (
                    "Dialogue_02_CzynszIKawa.asset",
                    "dialogue_jessica_02",
                    1,
                    "Ale miałam dziś młyn przy ekspresie! Przy okazji, kiedy tankowałam motocykl w drodze do domu, przypomniało mi się, że dziś 15 stycznia — u Ciebie też mija termin czynszu za mieszkanie ($600), prawda? Kliknij przelew w telefonie, zanim wciągną Cię jutrzejsze premiery!",
                    true,
                    "0:16",
                    "„Serio, ustaw sobie przypomnienie w telefonie, bo jak Cię eksmitują, to w mojej kawalerce zmieścisz się tylko na dywaniku obok miski Pianki!”",
                    null,
                    string.Empty,
                    "Znowu zarwałeś noc nad raportami i odpisujesz jednym słowem. Pamiętaj chociaż o swoim czynszu ($600). Dobranoc.",
                    new DialogueChoice(
                        "Dzięki za czujność! Już puszczam przelew za czynsz, a przy najbliższym wolnym wieczorze wpadam do Twojej kawiarni na najlepsze espresso w mieście.",
                        "Trzymam za słowo! Zostawię dla Ciebie świeżo palone ziarna z Kolumbii i pokażę Ci szkic trzeciego rozdziału książki ;)",
                        relationshipDelta: 7,
                        ethicsDelta: 2),
                    new DialogueChoice(
                        "Spokojnie, to moje mieszkanie i moje rachunki — nie musisz mnie pilnować jak księgowa.",
                        "Chciałam tylko pomóc po dziesięciu godzinach na nogach w kawiarni... Dobra, nie wtrącam się.",
                        relationshipDelta: -6,
                        ethicsDelta: -2)
                ),
                (
                    "Dialogue_03_SpadekRynkuIPianka.asset",
                    "dialogue_jessica_03",
                    2,
                    "Hej kochanie... Czytałam na portalach, że na rynku gier zrobił się dziś lekki zastój. Wiem, jak bardzo przeżywasz każdy spadek w swoim biurze, więc wysyłam Ci z mojego biurka wsparcie specjalnego kalibru — spójrz tylko na Piankę!",
                    false,
                    string.Empty,
                    string.Empty,
                    piankaPhoto,
                    "Pianka ułożyła się prosto na kartkach mojej książki obok kubka z kawiarni i przesyła mruczące wsparcie na trudniejszy dzień!",
                    "Widziałam o trzeciej w nocy status online na Twoim koncie firmowym. Nawet nie zapytałeś, jak minęła mi zmiana w kawiarni. Idę spać.",
                    new DialogueChoice(
                        "To zdjęcie od razu uratowało mi wieczór! Pianka wygląda jak mała chmurka — dzięki, że zawsze potrafisz wyciągnąć mnie z biurowego stresu.",
                        "Wiedziałam, że kocia terapia zadziała! Zamknij już u siebie służbowego laptopa, jutro odbijesz sobie ten spadek popytu <3",
                        relationshipDelta: 10,
                        ethicsDelta: 3),
                    new DialogueChoice(
                        "Słodki kot, ale zdjęciem nie załatam dziury w popycie. Muszę siedzieć dziś w nocy nad strategią cenową.",
                        "Rozumiem presję, ale mam tylko 23 lata i chciałabym mieć chłopaka, a nie tylko korespondenta z działu finansów...",
                        relationshipDelta: -8,
                        ethicsDelta: -3)
                ),
                (
                    "Dialogue_04_WyprzedazIMotocykl.asset",
                    "dialogue_jessica_04",
                    3,
                    "Walentynkowe szaleństwo w kawiarni oficjalnie przetrwane! Ledwo czuję nadgarstki od spieniania mleka, ale droga powrotna motocyklem przez wieczorne miasto postawiła mnie na nogi. U Ciebie też dziś wielka wyprzedaż sezonowa i termin drugiego czynszu ($600)?",
                    true,
                    "0:22",
                    "„Jeśli Twoje serwery wytrzymały dzisiejszą wyprzedaż tak dzielnie jak mój ekspres ciśnieniowy, to należy nam się wspólna kawa i nocna przejażdżka!”",
                    piankaPhoto,
                    "Pianka pilnuje w domu mojego kasku i sprawdza, czy opłaciłeś dzisiejszy czynsz ($600)!",
                    "Całe popołudnie cisza, zero wiadomości, za to pełno plotek o Twojej firmie. Opłać chociaż czynsz u siebie. Cześć.",
                    new DialogueChoice(
                        "Serwery parowały jak Twój ekspres! Zaraz opłacam czynsz i zabieram Cię na zasłużoną kawę albo wieczorną rundkę za miasto.",
                        "Jesteś najlepszy! Szykuję drugi kask przy drzwiach i obiecuję dać Ci przeczytać mój ulubiony rozdział przed snem <3",
                        relationshipDelta: 9,
                        ethicsDelta: 2),
                    new DialogueChoice(
                        "Nie ma szans na spotkanie, wyprzedaż to żniwa dla wydawcy — liczę każdy dolar do rana.",
                        "Jasne. Zawsze jest kolejny wykres ważniejszy ode mnie. Uważaj, żebyś na mecie tego kwartału nie został sam.",
                        relationshipDelta: -8,
                        ethicsDelta: -2)
                ),
                (
                    "Dialogue_05_FinalKwartalu.asset",
                    "dialogue_jessica_05",
                    4,
                    "To już ostatni wieczór Twojego pierwszego kwartału jako wydawcy! Siedzę u siebie z kubkiem herbaty, Pianka goni papierową kulkę z mojego brudnopisu powieści, a ja czekam z biciem serca — udało się dopiąć cele firmy bez zatracenia siebie?",
                    true,
                    "0:20",
                    "„Niezależnie od tego, co pokaże jutrzejsza ocena zarządu, jestem dumna, że odważyłeś się wystartować z własnym wydawnictwem!”",
                    null,
                    string.Empty,
                    "Dobiegł końca Twój wielki kwartał. Szkoda tylko, że po drodze prawie zupełnie o mnie zapomniałeś.",
                    new DialogueChoice(
                        "Dziękuję, że byłaś ze mną przez te wszystkie dni! Jutro po podsumowaniu przyjeżdżam prosto pod Twoją kawiarnię świętować razem!",
                        "Już nie mogę się doczekać! Pianka ma dla Ciebie przygotowaną swoją ulubioną zabawkę, a ja — gorące cynamonki prosto z pieca <3",
                        relationshipDelta: 9,
                        ethicsDelta: 3),
                    new DialogueChoice(
                        "Zobaczymy po końcowym audycie. Na razie analizuję jeszcze tabelki przed zamknięciem rozdziału.",
                        "Nawet w ostatni wieczór nie odpuszczasz... Trzymaj się, Panie Wydawco.",
                        relationshipDelta: -5,
                        ethicsDelta: -1)
                )
            };

            var results = new DialogueNodeSO[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                var s = specs[i];
                string path = $"{EditorPaths.DataDialogues}/{s.fileName}";
                var asset = EditorAssetUtility.CreateOrLoadAsset<DialogueNodeSO>(path);
                var so = new SerializedObject(asset);

                FindRequired(so, "id").stringValue = s.id;
                FindRequired(so, "milestoneIndex").intValue = s.milestoneIndex;
                FindRequired(so, "senderName").stringValue = "Jessica";
                FindRequired(so, "senderAvatar").objectReferenceValue = jessicaAvatar;
                FindRequired(so, "messageText").stringValue = s.message;
                FindRequired(so, "hasVoiceMessage").boolValue = s.hasVoice;
                FindRequired(so, "voiceDurationLabel").stringValue = s.voiceDuration;
                FindRequired(so, "voiceTranscript").stringValue = s.voiceTranscript;
                FindRequired(so, "attachmentPhoto").objectReferenceValue = s.photo;
                FindRequired(so, "attachmentCaption").stringValue = s.photoCaption;
                FindRequired(so, "coldMessageOverride").stringValue = s.coldOverride;

                SerializedProperty choicesProp = FindRequired(so, "choices");
                choicesProp.arraySize = 2;
                WriteChoice(choicesProp.GetArrayElementAtIndex(0), s.choiceA);
                WriteChoice(choicesProp.GetArrayElementAtIndex(1), s.choiceB);

                ApplyAndMarkDirty(so, asset);
                results[i] = asset;
            }

            return results;
        }

        private static EmailTemplateSO[] GenerateEmailTemplates()
        {
            var specs = new (string fileName, string id, EmailCategory cat, string sender, string subject, string relatedOfferId, string body)[]
            {
                (
                    "Email_00_PowitanieAnalityka.asset",
                    "email_template_welcome",
                    EmailCategory.WelcomeStrategy,
                    "Marek Kowalski — Analityk Rynku",
                    "Plan na 1. kwartał ($25,000 i 2 gry) — rekomendacja startowa",
                    string.Empty,
                    "Cześć Szefie! Witaj przy sterach naszego wydawnictwa gier indie.\n\n" +
                    "Warunki zaliczenia 1. kwartału (do końca Dnia 5):\n" +
                    "• Budżet firmy: minimum $25,000 na koncie wydawnictwa,\n" +
                    "• Portfolio: minimum 2 rentowne gry (dodatni bilans przychodów względem ceny licencji i serwerów),\n" +
                    "• Finanse prywatne: opłacaj czynsz ($600 w Dniu 2 oraz $600 w Dniu 4) z konta osobistego, aby uniknąć eksmisji i utraty punktów Wyniku Wydawcy (ranga A / B / C / D).\n\n" +
                    "Od jakiej gry najlepiej zacząć w Dniu 1?\n" +
                    "• Rekomendacja #1: „Krypta Żaru” ($3,800) — wysoki bazowy popyt (500) i świetna ocena (79/100). W cenie $19–$21 zwróci koszt licencji błyskawicznie!\n" +
                    "• Rekomendacja #2: „Kocia Kawiarnia: Pixel Brew” ($2,200) — bezpieczny, tani tytuł cozy ($14–$16). Dysponując $10,000 na starcie, możesz bezpiecznie kupić nawet OBIE licencje od razu!\n\n" +
                    "UWAGA NA KONKURENCJĘ: Jeśli oferta wisi na rynku niekupiona przez 2 dni z rzędu, wielka korporacja wykupuje licencję i gra przepada!\n\n" +
                    "— Marek Kowalski, Główny Analityk"
                ),
                (
                    "Email_01_Analiza_KociaKawiarnia.asset",
                    "email_template_kocia_kawiarnia",
                    EmailCategory.GameAnalysis,
                    "Marek Kowalski — Analityk Rynku",
                    "Raport po zakupie: „Kocia Kawiarnia: Pixel Brew”",
                    "offer_kocia_kawiarnia",
                    "Świetny ruch na rozgrzewkę! Przeanalizowałem grupę docelową gry „Kocia Kawiarnia: Pixel Brew” (Mruczek Studio):\n\n" +
                    "• Optymalny przedział ceny: $14 – $16 (sugerowane $15). Fani gier cozy chętnie kupują w tej cenie; powyżej $19 sprzedaż gwałtownie spadnie.\n" +
                    "• Wymagany budżet serwerów: $0 (gra Singleplayer — brak ryzyka awarii sieciowej).\n" +
                    "• Prognoza zwrotu ($2,200): szacowany przychód ok. $1,350–$1,650 na zmianę — gra wyjdzie na czysty plus już w Dniu 2!\n" +
                    "• Rozwój: „Patch i optymalizacja” (-$800) podbije ocenę powyżej 80%, co przełoży się na długą sprzedaż katalogową."
                ),
                (
                    "Email_02_Analiza_KryptaZaru.asset",
                    "email_template_krypta_zaru",
                    EmailCategory.GameAnalysis,
                    "Marek Kowalski — Analityk Rynku",
                    "Raport po zakupie: „Krypta Żaru” — motor napędowy portfela",
                    "offer_krypta_zaru",
                    "Znakomity kontrakt! „Krypta Żaru” (Kuźnia Pikseli) ma potencjał na nasz pierwszy duży hit:\n\n" +
                    "• Optymalny przedział ceny: $18 – $22 (sugerowane $20). Przy cenie $19–$20 zmaksymalizujesz łączny przychód i utrzymasz wysokie oceny.\n" +
                    "• Wymagany budżet serwerów: $0 (gra Singleplayer).\n" +
                    "• Prognoza zwrotu ($3,800): ok. $2,600–$3,100 przychodu w pierwszej zmianie — pełny zwrot licencji w mniej niż 2 zmiany!\n" +
                    "• Taktyka: Uruchom „Kampanię marketingową” (-$1,000) w Dniu 4 (Sezonowa Wyprzedaż), aby wygenerować rekordowy zysk bez psucia reputacji mikropłatnościami."
                ),
                (
                    "Email_03_Analiza_StacjaOrbita.asset",
                    "email_template_stacja_orbita",
                    EmailCategory.GameAnalysis,
                    "Marek Kowalski — Analityk Rynku",
                    "Raport po zakupie: „Stacja Orbita: Co-op” (UWAGA: Serwery!)",
                    "offer_stacja_orbita",
                    "Wchodzimy w segment gier sieciowych! „Stacja Orbita: Co-op” wymaga czujnego zarządzania infrastrukturą:\n\n" +
                    "• Optymalny przedział ceny: $23 – $27 (sugerowane $25).\n" +
                    "• Wymagany budżet serwerów (Multiplayer): ustaw suwak na min. $420–$540 w standardowy dzień oraz $650–$800 podczas Sezonowej Wyprzedaży (Dzień 4)! Zbyt niski budżet wywoła AWARIĘ SERWERÓW.\n" +
                    "• Wskazówka techniczna: kliknij „Patch i optymalizacja” (-$800) w karcie gry — zmniejszy to obciążenie serwerów aż o 30% i pozwoli sporo zaoszczędzić co zmianę!\n" +
                    "• Prognoza zwrotu ($5,200): 2 pełne zmiany przy stabilnych serwerach."
                ),
                (
                    "Email_04_Analiza_ZelazneTory.asset",
                    "email_template_zelazne_tory",
                    EmailCategory.GameAnalysis,
                    "Marek Kowalski — Analityk Rynku",
                    "Raport po zakupie: „Żelazne Tory: Europa”",
                    "offer_zelazne_tory",
                    "Solidna strategia ekonomiczna w naszym katalogu! Gracze tego gatunku cenią jakość i dopracowanie:\n\n" +
                    "• Optymalny przedział ceny: $28 – $33 (sugerowane $30). Podczas spadku zainteresowania w Dniu 3 warto tymczasowo zejść do $26–$27.\n" +
                    "• Wymagany budżet serwerów: $0 (Singleplayer).\n" +
                    "• Prognoza zwrotu ($6,500): wysoka jakość (85/100) zapewni ok. $4,500–$6,800 na wyprzedaży sezonowej — pewny filar drogi po $25,000 kapitału!"
                ),
                (
                    "Email_05_Analiza_NeonowiKurierzy.asset",
                    "email_template_neonowi_kurierzy",
                    EmailCategory.GameAnalysis,
                    "Marek Kowalski — Analityk Rynku",
                    "Raport po zakupie: „Neonowi Kurierzy Arena” (Wysoki ruch online!)",
                    "offer_neonowi_kurierzy",
                    "Mamy w rękach potencjalny megahit wyprzedaży! „Neonowi Kurierzy Arena” generuje ogromny ruch sieciowy:\n\n" +
                    "• Optymalny przedział ceny: $26 – $30 (sugerowane $28).\n" +
                    "• Wymagany budżet serwerów (Multiplayer): gra przyciąga tłumy! Bez optymalizacji ustaw $800–$1,050 na wyprzedaży; po wdrożeniu „Patch i optymalizacja” (-$800) wystarczy ok. $600–$740.\n" +
                    "• Prognoza zwrotu ($8,000): w połączeniu z „Kampanią marketingową” w Dniu 4 gra potrafi zwrócić niemal cały koszt licencji w jedną zmianę!"
                ),
                (
                    "Email_06_KonkurencjaPrzejecie.asset",
                    "email_template_competitor_poach",
                    EmailCategory.CompetitorAlert,
                    "Marek Kowalski — Alert Konkurencji",
                    "ALERT RYNKOWY: Konkurencja wykupiła licencję sprzed nosa!",
                    string.Empty,
                    "Szefie, mam pilny meldunek z giełdy wydawniczej.\n\n" +
                    "Gra „{GAME_TITLE}” od studia {DEV_NAME} (wycena licencji: {LICENSE_COST}) czekała na naszą decyzję przez 2 pełne dni z rzędu.\n\n" +
                    "Dziś rano gigant {RIVAL_CORP} wyłożył gotówkę na stół i przejął pełne prawa wydawnicze. Oferta została bezpowrotnie zamknięta i zniknęła z rynku.\n\n" +
                    "Pamiętajmy o złotych zasadach rynku indie: atrakcyjne projekty trzeba kontraktować najpóźniej w drugim dniu ich obecności w ofercie!\n\n" +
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
                FindRequired(so, "senderName").stringValue = s.sender;
                FindRequired(so, "subject").stringValue = s.subject;
                FindRequired(so, "relatedOfferId").stringValue = s.relatedOfferId;
                FindRequired(so, "bodyText").stringValue = s.body;

                ApplyAndMarkDirty(so, asset);
                results[i] = asset;
            }

            return results;
        }

        private static void WriteChoice(SerializedProperty choiceElement, DialogueChoice choice)
        {
            SerializedProperty replyProp = choiceElement.FindPropertyRelative("replyText");
            SerializedProperty followProp = choiceElement.FindPropertyRelative("followUpText");
            SerializedProperty relProp = choiceElement.FindPropertyRelative("relationshipDelta");
            SerializedProperty ethProp = choiceElement.FindPropertyRelative("ethicsDelta");

            if (replyProp != null) replyProp.stringValue = choice.ReplyText;
            if (followProp != null) followProp.stringValue = choice.FollowUpText;
            if (relProp != null) relProp.intValue = choice.RelationshipDelta;
            if (ethProp != null) ethProp.intValue = choice.EthicsDelta;
        }

        // ------------------------------------------------------------------ 2. Non-Destructive Scene Wiring

        private static void WireMainScene(GameDatabaseSO database)
        {
            string absoluteScenePath = EditorAssetUtility.ToAbsolutePath(EditorPaths.MainGameScene);
            if (!File.Exists(absoluteScenePath))
            {
                Debug.LogError(
                    $"[GameplayPolishSetupTool] Scene '{EditorPaths.MainGameScene}' was not found. " +
                    "Run 'Tools/Game Market Simulator/1. Generate Placeholders & Setup Scene' first.");
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != EditorPaths.MainGameScene)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    Debug.LogWarning("[GameplayPolishSetupTool] Scene open cancelled by user.");
                    return;
                }

                activeScene = EditorSceneManager.OpenScene(EditorPaths.MainGameScene, OpenSceneMode.Single);
            }

            GameBootstrap bootstrap = Object.FindFirstObjectByType<GameBootstrap>();
            if (bootstrap == null)
            {
                Debug.LogError(
                    $"[GameplayPolishSetupTool] GameBootstrap not found in '{EditorPaths.MainGameScene}'. " +
                    "Run Step 1 setup tool first.");
                return;
            }

            if (bootstrap.GameDatabase == null && database != null)
            {
                EditorAssetUtility.SetObjectReference(bootstrap, "gameDatabase", database);
            }

            PanelSettings sharedPanelSettings = ResolveExistingPanelSettings();

            // 1. Expand desk decoration slots under OfficeRoot to 5 SpriteRenderers
            RoomEnvironmentView roomView = EnsureFiveDeskSlots(bootstrap);

            // 2. Refresh existing UI documents non-destructively (preserving PanelSettings & serialized templates)
            RefreshExistingUiDocuments(sharedPanelSettings);

            // 3. Wire TransitionUI (Not For Broadcast title card)
            var transitionViewAsset = EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.TransitionViewUxml);
            TransitionPresenter transitionPresenter = ResolveOrCreateTransitionObject(sharedPanelSettings, transitionViewAsset);
            EditorAssetUtility.SetObjectReference(bootstrap, "transitionPresenter", transitionPresenter);

            // 4. Wire AudioManager + generated procedural WAV clips
            AudioManager audioManager = ResolveOrCreateAudioManagerObject();
            EditorAssetUtility.SetObjectReference(bootstrap, "audioManager", audioManager);

            if (roomView != null)
            {
                EditorUtility.SetDirty(roomView);
                EditorUtility.SetDirty(roomView.gameObject);
            }

            EditorUtility.SetDirty(transitionPresenter);
            EditorUtility.SetDirty(transitionPresenter.gameObject);
            EditorUtility.SetDirty(audioManager);
            EditorUtility.SetDirty(audioManager.gameObject);
            EditorUtility.SetDirty(bootstrap);

            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
        }

        private static RoomEnvironmentView EnsureFiveDeskSlots(GameBootstrap bootstrap)
        {
            var bootstrapSo = new SerializedObject(bootstrap);
            RoomEnvironmentView roomView = bootstrapSo.FindProperty("roomEnvironmentView")?.objectReferenceValue as RoomEnvironmentView;
            if (roomView == null)
            {
                roomView = Object.FindFirstObjectByType<RoomEnvironmentView>();
                if (roomView != null)
                {
                    EditorAssetUtility.SetObjectReference(bootstrap, "roomEnvironmentView", roomView);
                }
            }

            if (roomView == null)
            {
                return null;
            }

            var roomSo = new SerializedObject(roomView);
            GameObject officeRoot = roomSo.FindProperty("officeRoot")?.objectReferenceValue as GameObject;
            if (officeRoot == null)
            {
                Transform found = roomView.transform.Find("OfficeRoot");
                if (found != null)
                {
                    officeRoot = found.gameObject;
                    EditorAssetUtility.SetObjectReference(roomView, "officeRoot", officeRoot);
                }
            }

            if (officeRoot == null)
            {
                return roomView;
            }

            Transform slotsContainer = officeRoot.transform.Find("DeskDecorationSlots");
            if (slotsContainer == null)
            {
                var slotsGo = new GameObject("DeskDecorationSlots");
                slotsGo.transform.SetParent(officeRoot.transform, false);
                slotsContainer = slotsGo.transform;
            }

            var slotObjects = new Object[RoomEnvironmentView.DeskDecorationSlotCount];
            SerializedProperty existingSlotsProp = roomSo.FindProperty("deskDecorationSlots");

            for (int i = 0; i < RoomEnvironmentView.DeskDecorationSlotCount; i++)
            {
                SpriteRenderer renderer = null;
                if (existingSlotsProp != null && i < existingSlotsProp.arraySize)
                {
                    renderer = existingSlotsProp.GetArrayElementAtIndex(i).objectReferenceValue as SpriteRenderer;
                }

                string slotName = $"DeskDecorationSlot_{i}";
                if (renderer == null)
                {
                    Transform existingChild = slotsContainer.Find(slotName);
                    if (existingChild != null)
                    {
                        renderer = existingChild.GetComponent<SpriteRenderer>();
                        if (renderer == null)
                        {
                            renderer = existingChild.gameObject.AddComponent<SpriteRenderer>();
                        }
                    }
                }

                if (renderer == null)
                {
                    var slotGo = new GameObject(slotName);
                    slotGo.transform.SetParent(slotsContainer, false);
                    renderer = slotGo.AddComponent<SpriteRenderer>();
                }

                renderer.transform.localPosition = PixelToWorld(FiveDeskSlotPixelPositions[i]);
                renderer.sortingOrder = DecorationSortingOrder;
                renderer.sprite = null;
                renderer.enabled = false;
                renderer.gameObject.SetActive(false);

                EditorUtility.SetDirty(renderer);
                EditorUtility.SetDirty(renderer.gameObject);
                slotObjects[i] = renderer;
            }

            EditorAssetUtility.SetObjectReferenceArray(roomView, "deskDecorationSlots", slotObjects);
            return roomView;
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

                Sprite piankaSprite = AssetDatabase.LoadAssetAtPath<Sprite>(EditorPaths.PhotoPianka);
                if (piankaSprite != null)
                {
                    EditorAssetUtility.SetObjectReference(apartment, "fallbackKittenPhoto", piankaSprite);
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
                if (doc != null)
                {
                    PanelSettings panel = doc.panelSettings != null ? doc.panelSettings : sharedPanelSettings;
                    var asset = EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.ChapterEndViewUxml);
                    ConfigureRootUiDocument(doc, panel, asset, ChapterEndSortingOrder);
                }

                EditorUtility.SetDirty(chapterEnd);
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

        private static AudioManager ResolveOrCreateAudioManagerObject()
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
            while (sources.Length < 3)
            {
                audioObject.AddComponent<AudioSource>();
                sources = audioObject.GetComponents<AudioSource>();
            }

            ConfigureAudioSource(sources[0], loop: true);
            ConfigureAudioSource(sources[1], loop: true);
            ConfigureAudioSource(sources[2], loop: false);

            EditorAssetUtility.SetObjectReference(manager, "ambientSourceA", sources[0]);
            EditorAssetUtility.SetObjectReference(manager, "ambientSourceB", sources[1]);
            EditorAssetUtility.SetObjectReference(manager, "sfxSource", sources[2]);

            EditorAssetUtility.SetObjectReference(
                manager,
                "officeAmbientClip",
                EditorAssetUtility.LoadRequiredAsset<AudioClip>(EditorPaths.AudioAmbientOffice));
            EditorAssetUtility.SetObjectReference(
                manager,
                "apartmentNightAmbientClip",
                EditorAssetUtility.LoadRequiredAsset<AudioClip>(EditorPaths.AudioAmbientApartment));
            EditorAssetUtility.SetObjectReference(
                manager,
                "uiClickClip",
                EditorAssetUtility.LoadRequiredAsset<AudioClip>(EditorPaths.AudioSfxClick));
            EditorAssetUtility.SetObjectReference(
                manager,
                "emailNotifyClip",
                EditorAssetUtility.LoadRequiredAsset<AudioClip>(EditorPaths.AudioSfxEmail));
            EditorAssetUtility.SetObjectReference(
                manager,
                "phoneMessageClip",
                EditorAssetUtility.LoadRequiredAsset<AudioClip>(EditorPaths.AudioSfxPhone));
            EditorAssetUtility.SetObjectReference(
                manager,
                "paymentClip",
                EditorAssetUtility.LoadRequiredAsset<AudioClip>(EditorPaths.AudioSfxPayment));
            EditorAssetUtility.SetObjectReference(
                manager,
                "serverAlarmClip",
                EditorAssetUtility.LoadRequiredAsset<AudioClip>(EditorPaths.AudioSfxServerAlarm));
            EditorAssetUtility.SetObjectReference(
                manager,
                "transitionStampClip",
                EditorAssetUtility.LoadRequiredAsset<AudioClip>(EditorPaths.AudioSfxTransitionStamp));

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

        private static Vector3 PixelToWorld(Vector2 pixel)
        {
            float ppu = PlaceholderArtGenerator.PixelsPerUnit;
            return new Vector3(
                (pixel.x - PlaceholderArtGenerator.BackgroundWidth * 0.5f) / ppu,
                (pixel.y - PlaceholderArtGenerator.BackgroundHeight * 0.5f) / ppu,
                0f);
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
