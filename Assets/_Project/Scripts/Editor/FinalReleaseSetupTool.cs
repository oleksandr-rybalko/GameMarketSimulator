using System;
using System.Collections.Generic;
using System.Globalization;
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
    /// Step 9B Final Release setup tool (<c>Tools/Game Market Simulator/9B. Setup Final Release (Step 9B)</c>):
    /// 1) Configures all textures in <c>Assets/_Project/Art/GeneratedPlaceholders</c> (MipMaps OFF, Max Size 2048,
    ///    High Quality compression, <c>Point</c> filter on <c>cover_kocia_kawiarnia.png</c>) and removes backgrounds on all
    ///    5 desk decor PNGs via 4-corner flood-fill (<c>tolerance ~ 0.22</c>),
    /// 2) Regenerates soft tactile UI audio clips,
    /// 3) Updates <see cref="GameBalanceConfigSO"/> (<c>Zespół i biuro: -$1,200</c>, balanced Day 4 sale multiplier)
    ///    and <see cref="GameDatabaseSO"/> (<c>avatar_dorota.png</c>, segment-based Marek analyses without cheat dollar ranges,
    ///    Day-1-only Jessica voice note, and rebalanced <c>Relacja</c> progression),
    /// 4) Configures all <see cref="CanvasScaler"/> and <see cref="PanelSettings"/> to <c>Scale With Screen Size (1920x1080, Match 0.5)</c>,
    /// 5) Spreads desk decoration slots cleanly on left/right desk edges, wires <see cref="ShellMenuPresenter"/>,
    ///    fullscreen evening sleep scene sprites, Hybrid C <c>ChapterEndUI</c>, and saves <c>MainGame.unity</c>.
    /// </summary>
    public static class FinalReleaseSetupTool
    {
        private const string MenuPath = "Tools/Game Market Simulator/9B. Setup Final Release (Step 9B)";
        private const string ConfirmModalObjectName = "ConfirmModalUI";
        private const string TransitionObjectName = "TransitionUI";
        private const string ShellMenuObjectName = "ShellMenuUI";
        private const string AudioManagerObjectName = "AudioManager";

        private const float OfficeSortingOrder = 10f;
        private const float ApartmentSortingOrder = 20f;
        private const float DailyReportSortingOrder = 30f;
        private const float ChapterEndSortingOrder = 50f;
        private const float ConfirmModalSortingOrder = 65f;
        private const float TransitionSortingOrder = 85f;
        private const float ShellMenuSortingOrder = 95f;
        private const float DebugSortingOrder = 100f;

        private const int BackgroundSortingOrder = 0;
        private const int DecorationSortingOrder = 10;

        // Spread cleanly across left (x < 300) and right (x > 1620) wooden desk edges in 1920x1080 space:
        // zero overlap between items, zero overlap with the centered 1320px monitor bezel (x = 300..1620, y >= 290).
        private static readonly Vector2[] CalibratedDeskSlotPositions =
        {
            new Vector2(86f, 228f),   // Slot 0: decor_cactus (left back desk)
            new Vector2(1692f, 236f), // Slot 1: decor_mug (right back-inner desk)
            new Vector2(1834f, 216f), // Slot 2: decor_figurine (far right back-outer desk)
            new Vector2(214f, 138f),  // Slot 3: decor_jessica_mug (left front desk)
            new Vector2(1756f, 96f)   // Slot 4: decor_motorcycle (right front desk, clear of monitor & mouse)
        };

        private static readonly (string OfferId, string CoverAssetPath)[] OfferCoverMappings =
        {
            ("offer_kocia_kawiarnia", EditorPaths.CoverKociaKawiarnia),
            ("offer_szepty_puszczy", EditorPaths.CoverSzeptyPuszczy),
            ("offer_krypta_zaru", EditorPaths.CoverKryptaZaru),
            ("offer_gildia_alchemikow", EditorPaths.CoverGildiaAlchemikow),
            ("offer_stacja_orbita", EditorPaths.CoverStacjaOrbita),
            ("offer_zelazne_tory", EditorPaths.CoverZelazneTory),
            ("offer_turbo_drift", EditorPaths.CoverTurboDrift),
            ("offer_neonowi_kurierzy", EditorPaths.CoverNeonowiKurierzy)
        };

        [MenuItem(MenuPath, false, 10)]
        public static void SetupFinalReleaseMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog(
                    "Game Market Simulator",
                    "Wyjdź z trybu Play przed uruchomieniem '9B. Setup Final Release (Step 9B)'.",
                    "OK");
                return;
            }

            RunSetupInternal(interactivePrompt: true);
        }

        /// <summary>
        /// Batchmode entry point (<c>-executeMethod GameMarketSim.Editor.FinalReleaseSetupTool.RunBatchSetup</c>).
        /// </summary>
        public static void RunBatchSetup()
        {
            RunSetupInternal(interactivePrompt: false);
        }

        private static void RunSetupInternal(bool interactivePrompt)
        {
            EditorAssetUtility.EnsureFolders(EditorPaths.RequiredFolders);

            // 1. Configure all GeneratedPlaceholders textures + 4-corner flood-fill (tolerance 0.22) on all 5 decor PNGs
            DeskDecorAlphaCutoutUtility.ProcessAllStep9BArtAssets(forceRecutDecor: true);

            // 2. Regenerate soft tactile UI SFX WAVs & ensure ambient/voice clips exist
            ProceduralAudioGenerator.GenerateMissingAudioAssets();
            ProceduralAudioGenerator.RegenerateSoftUiSfxAssets();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 3. Update GameBalanceConfig & GameDatabaseSO (Dorota, non-spoiler Marek analysis, Day-1-only voice, Relacja pacing)
            UpdateBalanceConfigAsset();
            GameDatabaseSO database = EditorAssetUtility.LoadRequiredAsset<GameDatabaseSO>(EditorPaths.GameDatabase);
            UpdateDatabaseForFinalRelease(database);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 4. Wire MainGame.unity (PanelSettings + CanvasScalers 1920x1080 Match 0.5, ShellMenuUI, sleep scene sprites, desk slots)
            WireMainScene(database, interactivePrompt);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            Debug.Log(
                "[FinalReleaseSetupTool] Step 9B Final Release setup completed successfully! " +
                "Main Menu & Esc Pause wired, Dorota & non-spoiler Marek emails configured, transparent -$1,200 overhead economy active, " +
                "5 desk decorations cut out with 4-corner flood-fill and spread cleanly, fullscreen sleep scenes & Hybrid C ChapterEndUI wired, " +
                "and MainGame.unity saved.");
        }

        private static void UpdateBalanceConfigAsset()
        {
            GameBalanceConfigSO balance = EditorAssetUtility.LoadRequiredAsset<GameBalanceConfigSO>(EditorPaths.GameBalanceConfig);
            var so = new SerializedObject(balance);

            so.FindProperty("startingCompanyCash").intValue = 10000;
            so.FindProperty("startingPersonalCash").intValue = 1200;
            so.FindProperty("personalSalaryPerMilestone").intValue = 800;
            so.FindProperty("operatingOverheadPerMilestone").intValue = 1200;
            so.FindProperty("targetCompanyCash").intValue = 25000;
            so.FindProperty("requiredProfitableGames").intValue = 2;
            so.FindProperty("startingReputation").intValue = 50;
            so.FindProperty("startingJessicaAffinity").intValue = 60;
            so.FindProperty("defaultGamePrice").intValue = 20;
            so.FindProperty("saleEventDemandMultiplier").floatValue = 1.25f;

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(balance);
        }

        private static void UpdateDatabaseForFinalRelease(GameDatabaseSO database)
        {
            // 1. Bind Marek & Dorota portraits
            Sprite marekSprite = EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.AvatarMarek);
            Sprite dorotaSprite = EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.AvatarDorota);
            EditorAssetUtility.SetObjectReference(database, "marekAvatar", marekSprite);
            EditorAssetUtility.SetObjectReference(database, "dorotaAvatar", dorotaSprite);

            // 2. Bind all 8 game offer covers
            var coverLookup = new Dictionary<string, Sprite>(StringComparer.Ordinal);
            for (int i = 0; i < OfferCoverMappings.Length; i++)
            {
                (string offerId, string coverPath) = OfferCoverMappings[i];
                coverLookup[offerId] = EditorAssetUtility.LoadRequiredAsset<Sprite>(coverPath);
            }

            if (database.GameOffers != null)
            {
                for (int i = 0; i < database.GameOffers.Count; i++)
                {
                    GameOfferSO offer = database.GameOffers[i];
                    if (offer != null && !string.IsNullOrEmpty(offer.Id) &&
                        coverLookup.TryGetValue(offer.Id, out Sprite coverSprite))
                    {
                        EditorAssetUtility.SetObjectReference(offer, "coverArt", coverSprite);
                    }
                }
            }

            // 3. Re-link transparent 5 desk decoration sprites
            var decorSpriteById = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["decor_cactus"] = EditorPaths.DecorCactus,
                ["decor_mug"] = EditorPaths.DecorMug,
                ["decor_figurine"] = EditorPaths.DecorFigurine,
                ["decor_jessica_mug"] = EditorPaths.DecorJessicaMug,
                ["decor_motorcycle"] = EditorPaths.DecorMotorcycle
            };

            if (database.Decorations != null)
            {
                for (int i = 0; i < database.Decorations.Count; i++)
                {
                    DecorationItemSO item = database.Decorations[i];
                    if (item != null && decorSpriteById.TryGetValue(item.Id, out string spritePath))
                    {
                        Sprite sprite = EditorAssetUtility.LoadRequiredAsset<Sprite>(spritePath);
                        EditorAssetUtility.SetObjectReference(item, "sprite", sprite);
                    }
                }
            }

            // 4. Deterministic 5-day Jessica dialogue list (voice note ONLY on Day 1, slower Relacja progression)
            ConfigureFiveCanonicalDialogues(database);

            // 5. Update Marek's Analiza gry emails to remove exact dollar cheat ranges while keeping segment & server/marketing tips
            UpdateMarekEmailTemplates(database);

            EditorUtility.SetDirty(database);
        }

        private static void ConfigureFiveCanonicalDialogues(GameDatabaseSO database)
        {
            Sprite jessicaSprite = EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.AvatarJessica);
            Sprite piankaSprite = EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.PhotoPianka);
            AudioClip defaultVoice = AssetDatabase.LoadAssetAtPath<AudioClip>(EditorPaths.AudioSfxJessicaVoiceDefault);

            (string Path, int MilestoneIndex, int PositiveRelDelta, bool HasPhoto)[] canonicalSpecs =
            {
                ($"{EditorPaths.DataDialogues}/Dialogue_01_PierwszyDzien.asset", 0, 4, false),
                ($"{EditorPaths.DataDialogues}/Dialogue_02_CzynszIKawa.asset", 1, 4, false),
                ($"{EditorPaths.DataDialogues}/Dialogue_03_SpadekRynkuIPianka.asset", 2, 5, true),
                ($"{EditorPaths.DataDialogues}/Dialogue_04_WyprzedazIMotocykl.asset", 3, 5, true),
                ($"{EditorPaths.DataDialogues}/Dialogue_05_FinalKwartalu.asset", 4, 5, false)
            };

            var canonicalNodes = new List<Object>(canonicalSpecs.Length);

            for (int i = 0; i < canonicalSpecs.Length; i++)
            {
                var spec = canonicalSpecs[i];
                DialogueNodeSO node = AssetDatabase.LoadAssetAtPath<DialogueNodeSO>(spec.Path)
                                      ?? database.GetDialogueForMilestone(spec.MilestoneIndex);
                if (node == null)
                {
                    continue;
                }

                var so = new SerializedObject(node);
                so.FindProperty("milestoneIndex").intValue = spec.MilestoneIndex;
                so.FindProperty("senderAvatar").objectReferenceValue = jessicaSprite;
                so.FindProperty("attachmentPhoto").objectReferenceValue = spec.HasPhoto ? piankaSprite : null;

                // Voice message (cat purring) strictly ONLY on Day 1 (milestoneIndex == 0)
                bool isDay1 = spec.MilestoneIndex == 0;
                so.FindProperty("hasVoiceMessage").boolValue = isDay1;
                if (isDay1)
                {
                    float len = defaultVoice != null ? defaultVoice.length : 3.6f;
                    so.FindProperty("voiceDurationLabel").stringValue = FormatSeconds(len);
                }
                else
                {
                    so.FindProperty("voiceDurationLabel").stringValue = string.Empty;
                    so.FindProperty("voiceTranscript").stringValue = string.Empty;
                    so.FindProperty("voiceMessageClip").objectReferenceValue = null;
                }

                SerializedProperty choicesProp = so.FindProperty("choices");
                if (choicesProp != null && choicesProp.isArray && choicesProp.arraySize > 0)
                {
                    SerializedProperty firstChoice = choicesProp.GetArrayElementAtIndex(0);
                    SerializedProperty relProp = firstChoice.FindPropertyRelative("relationshipDelta");
                    if (relProp != null && relProp.intValue > 0)
                    {
                        relProp.intValue = spec.PositiveRelDelta;
                    }
                }

                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(node);
                canonicalNodes.Add(node);
            }

            if (canonicalNodes.Count > 0)
            {
                EditorAssetUtility.SetObjectReferenceArray(database, "dialogues", canonicalNodes.ToArray());
            }
        }

        private static void UpdateMarekEmailTemplates(GameDatabaseSO database)
        {
            var nonSpoilerAnalyses = new Dictionary<string, (string Subject, string Body)>(StringComparer.Ordinal)
            {
                ["offer_kocia_kawiarnia"] = (
                    "Analiza gry: „Kocia Kawiarnia: Pixel Brew”",
                    "Dobry wybór na spokojne otwarcie katalogu! „Kocia Kawiarnia: Pixel Brew” (Mruczek Studio) trafia do wiernej widowni cozy:\n\n" +
                    "Rekomendacje dla tytułu:\n" +
                    "• Segment cenowy: gra budżetowa — społeczność oczekuje przystępnej wyceny bez zawyżania marży.\n" +
                    "• Serwery: Singleplayer — brak kosztów infrastruktury sieciowej.\n" +
                    "• Wskazówka: Wczesny „Patch i optymalizacja” podniesie ocenę graczy i utrzyma stabilną sprzedaż."),

                ["offer_szepty_puszczy"] = (
                    "Analiza gry: „Szepty Puszczy”",
                    "Ciekawy kontrakt narracyjny! „Szepty Puszczy” (Paprotka Kolektyw) przyciągają fanów kryminałów klimatem i scenariuszem:\n\n" +
                    "Rekomendacje dla tytułu:\n" +
                    "• Segment cenowy: gra budżetowa / przystępna średnia półka — uczciwa cena szybko zbuduje pozytywne recenzje.\n" +
                    "• Serwery: Singleplayer — brak kosztów utrzymania chmury.\n" +
                    "• Wskazówka: Lekka obniżka podczas wyprzedaży przyciągnie szerokie grono nowych odbiorców."),

                ["offer_krypta_zaru"] = (
                    "Analiza gry: „Krypta Żaru”",
                    "Solidny motor napędowy portfela! „Krypta Żaru” (Kuźnia Pikseli) ma wysoką regrywalność i mocny popyt organiczny:\n\n" +
                    "Rekomendacje dla tytułu:\n" +
                    "• Segment cenowy: średnia półka — dobrze znosi standardową wycenę indie.\n" +
                    "• Serwery: Singleplayer — brak ryzyka przeciążeń sieci.\n" +
                    "• Wskazówka: Świetny kandydat do „Kampanii marketingowej” w trakcie Sezonowej Wyprzedaży."),

                ["offer_gildia_alchemikow"] = (
                    "Analiza gry: „Gildia Alchemików Online”",
                    "Wchodzimy w gry sieciowe! „Gildia Alchemików Online” (Kociołek Works) gromadzi aktywne ekipy co-op:\n\n" +
                    "Rekomendacje dla tytułu:\n" +
                    "• Segment cenowy: średnia półka — pilnuj wskaźnika reakcji graczy przy suwaku ceny.\n" +
                    "• Serwery: Multiplayer — koniecznie ustaw budżet serwerów przed końcem zmiany (i zwiększ go w dniu wyprzedaży).\n" +
                    "• Wskazówka: „Patch i optymalizacja” trwale zmniejszy obciążenie serwerów."),

                ["offer_stacja_orbita"] = (
                    "Analiza gry: „Stacja Orbita: Co-op”",
                    "Mocny survival kooperacyjny w naszym portfolio! „Stacja Orbita: Co-op” generuje wyraźny ruch sieciowy:\n\n" +
                    "Rekomendacje dla tytułu:\n" +
                    "• Segment cenowy: średnia półka — unikaj agresywnego windowania ceny powyżej oczekiwań rynku.\n" +
                    "• Serwery: Multiplayer — utrzymuj bezpieczny zapas mocy serwerowej, szczególnie przy skokach popytu.\n" +
                    "• Wskazówka: Optymalizacja patchem szybko odciąży codzienne rachunki za serwery."),

                ["offer_zelazne_tory"] = (
                    "Analiza gry: „Żelazne Tory: Europa”",
                    "Dopracowana strategia ekonomiczna od Semafor Interactive podnosi prestiż naszego wydawnictwa:\n\n" +
                    "Rekomendacje dla tytułu:\n" +
                    "• Segment cenowy: tytuł premium — fani rozbudowanych strategii akceptują wyższy pułap cenowy za wysoką jakość.\n" +
                    "• Serwery: Singleplayer — zero kosztów i awarii sieciowych.\n" +
                    "• Wskazówka: Połączenie promocji cenowej z marketingiem w Dniu 4 wygeneruje świetny wolumen."),

                ["offer_turbo_drift"] = (
                    "Analiza gry: „Turbo Drift 1999”",
                    "Dynamiczne wyścigi arcade w sam raz na gorący okres zakupowy! „Turbo Drift 1999” (Kaseta Studio) szybko łapie rozgłos:\n\n" +
                    "Rekomendacje dla tytułu:\n" +
                    "• Segment cenowy: średnia półka — przystępna wycena napędza impulsywne zakupy.\n" +
                    "• Serwery: Singleplayer — brak kosztów serwerowych.\n" +
                    "• Wskazówka: Warto wesprzeć premierę „Kampanią marketingową”, aby szybko odzyskać koszt licencji."),

                ["offer_neonowi_kurierzy"] = (
                    "Analiza gry: „Neonowi Kurierzy Arena”",
                    "Flagowy hit sieciowy w naszym katalogu! „Neonowi Kurierzy Arena” przyciągają tłumy graczy jednocześnie:\n\n" +
                    "Rekomendacje dla tytułu:\n" +
                    "• Segment cenowy: tytuł premium — wysoka jakość pozwala na solidną wycenę, o ile serwery działają stabilnie.\n" +
                    "• Serwery: Multiplayer (wysokie obciążenie!) — zabezpiecz duży budżet chmury i rozważ „Patch i optymalizacja”.\n" +
                    "• Wskazówka: Nie zostawiaj gry bez budżetu serwerów — awaria w szczycie sezonu mocno uderzy w oceny.")
            };

            if (database.EmailTemplates == null)
            {
                return;
            }

            for (int i = 0; i < database.EmailTemplates.Count; i++)
            {
                EmailTemplateSO email = database.EmailTemplates[i];
                if (email == null)
                {
                    continue;
                }

                var so = new SerializedObject(email);
                bool modified = false;

                if (email.Category == EmailCategory.GameAnalysis &&
                    !string.IsNullOrEmpty(email.RelatedOfferId) &&
                    nonSpoilerAnalyses.TryGetValue(email.RelatedOfferId, out var updated))
                {
                    so.FindProperty("subject").stringValue = updated.Subject;
                    so.FindProperty("bodyText").stringValue = updated.Body;
                    modified = true;
                }
                else if (!string.IsNullOrEmpty(email.BodyText))
                {
                    string cleaned = email.BodyText
                        .Replace("• Prywatnie: pamiętaj o opłacaniu czynszu ($600 w Dniu 2 oraz $600 w Dniu 4) z Konta osobistego.\n", string.Empty)
                        .Replace("\n• Prywatnie: pamiętaj o opłacaniu czynszu ($600 w Dniu 2 oraz $600 w Dniu 4) z Konta osobistego.", string.Empty)
                        .Replace("UWAGA PRYWATNA: Dziś wieczorem mija termin pierwszego czynszu za mieszkanie ($600 z Konta prywatnego).\n\n", string.Empty)
                        .Replace(" (i rozważ czynsz $600 wieczorem)", string.Empty);

                    if (!string.Equals(cleaned, email.BodyText, StringComparison.Ordinal))
                    {
                        so.FindProperty("bodyText").stringValue = cleaned;
                        modified = true;
                    }
                }

                if (modified)
                {
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(email);
                }
            }
        }

        private static void WireMainScene(GameDatabaseSO database, bool interactivePrompt)
        {
            string absoluteScenePath = EditorAssetUtility.ToAbsolutePath(EditorPaths.MainGameScene);
            if (!File.Exists(absoluteScenePath))
            {
                throw new InvalidOperationException($"Scene '{EditorPaths.MainGameScene}' was not found.");
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != EditorPaths.MainGameScene)
            {
                if (interactivePrompt && !Application.isBatchMode)
                {
                    if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    {
                        return;
                    }
                }

                activeScene = EditorSceneManager.OpenScene(EditorPaths.MainGameScene, OpenSceneMode.Single);
            }

            GameBootstrap bootstrap = Object.FindFirstObjectByType<GameBootstrap>();
            if (bootstrap == null)
            {
                throw new InvalidOperationException($"GameBootstrap not found in '{EditorPaths.MainGameScene}'.");
            }

            EditorAssetUtility.SetObjectReference(bootstrap, "gameDatabase", database);

            // Set initialPhase = GamePhase.MainMenu on GameBootstrap
            var bootstrapSo = new SerializedObject(bootstrap);
            SerializedProperty initialPhaseProp = bootstrapSo.FindProperty("initialPhase");
            if (initialPhaseProp != null)
            {
                initialPhaseProp.intValue = (int)GamePhase.MainMenu;
                bootstrapSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // 1. Configure PanelSettings & all CanvasScalers to Scale With Screen Size (1920x1080, Match 0.5)
            PanelSettings sharedPanelSettings = ConfigurePanelSettingsAndCanvasScalers();

            // 2. Refresh World2D backgrounds + 5 spread-out desk decoration slots
            RefreshWorldEnvironmentAndDeskSlots(bootstrap);

            // 3. Refresh OfficeMonitorUI
            OfficeMonitorPresenter office = Object.FindFirstObjectByType<OfficeMonitorPresenter>();
            if (office != null)
            {
                UIDocument doc = office.GetComponent<UIDocument>();
                if (doc != null)
                {
                    ConfigureRootUiDocument(
                        doc,
                        sharedPanelSettings,
                        EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.OfficeViewUxml),
                        OfficeSortingOrder);
                }

                EditorAssetUtility.SetObjectReference(
                    office,
                    "offerCardTemplate",
                    EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.OfferCardTemplateUxml));
                EditorAssetUtility.SetObjectReference(
                    office,
                    "ownedGameCardTemplate",
                    EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.OwnedGameCardTemplateUxml));
                EditorAssetUtility.SetObjectReference(bootstrap, "officeMonitorPresenter", office);
                EditorUtility.SetDirty(office);
            }

            // 4. Refresh DailyReportUI
            DailyReportPresenter report = Object.FindFirstObjectByType<DailyReportPresenter>();
            if (report != null)
            {
                UIDocument doc = report.GetComponent<UIDocument>();
                if (doc != null)
                {
                    ConfigureRootUiDocument(
                        doc,
                        sharedPanelSettings,
                        EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.DailyReportViewUxml),
                        DailyReportSortingOrder);
                }

                EditorAssetUtility.SetObjectReference(
                    report,
                    "gameRowTemplate",
                    EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.DailyReportGameRowTemplateUxml));
                EditorAssetUtility.SetObjectReference(bootstrap, "dailyReportPresenter", report);
                EditorUtility.SetDirty(report);
            }

            // 5. Refresh ApartmentUI + Pianka photo + 3 fullscreen evening sleep scene sprites
            ApartmentPresenter apartment = Object.FindFirstObjectByType<ApartmentPresenter>();
            if (apartment != null)
            {
                UIDocument doc = apartment.GetComponent<UIDocument>();
                if (doc != null)
                {
                    ConfigureRootUiDocument(
                        doc,
                        sharedPanelSettings,
                        EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.ApartmentViewUxml),
                        ApartmentSortingOrder);
                }

                EditorAssetUtility.SetObjectReference(
                    apartment,
                    "fallbackKittenPhoto",
                    EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.PhotoPianka));
                EditorAssetUtility.SetObjectReference(
                    apartment,
                    "eveningCoffeeSprite",
                    EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.BgEveningCoffee));
                EditorAssetUtility.SetObjectReference(
                    apartment,
                    "eveningWorkSprite",
                    EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.BgEveningWork));
                EditorAssetUtility.SetObjectReference(
                    apartment,
                    "eveningRestSprite",
                    EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.BgEveningRest));
                EditorAssetUtility.SetObjectReference(bootstrap, "apartmentPresenter", apartment);
                EditorUtility.SetDirty(apartment);
            }

            // 6. Refresh ChapterEndUI (Hybrid C restyled ChapterEndView.uxml)
            ChapterEndPresenter chapterEnd = Object.FindFirstObjectByType<ChapterEndPresenter>();
            if (chapterEnd != null)
            {
                UIDocument doc = chapterEnd.GetComponent<UIDocument>();
                if (doc != null)
                {
                    ConfigureRootUiDocument(
                        doc,
                        sharedPanelSettings,
                        EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.ChapterEndViewUxml),
                        ChapterEndSortingOrder);
                }

                EditorAssetUtility.SetObjectReference(bootstrap, "chapterEndPresenter", chapterEnd);
                EditorUtility.SetDirty(chapterEnd);
            }

            // 7. Refresh DebugOverlay
            DebugRoomTogglePresenter debugPresenter = Object.FindFirstObjectByType<DebugRoomTogglePresenter>();
            if (debugPresenter != null)
            {
                UIDocument doc = debugPresenter.GetComponent<UIDocument>();
                if (doc != null)
                {
                    ConfigureRootUiDocument(
                        doc,
                        sharedPanelSettings,
                        EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.DebugOverlayUxml),
                        DebugSortingOrder);
                }

                EditorAssetUtility.SetObjectReference(bootstrap, "debugRoomTogglePresenter", debugPresenter);
                EditorUtility.SetDirty(debugPresenter);
            }

            // 8. Refresh ConfirmModalUI
            ConfirmModalPresenter confirmPresenter = ResolveOrCreateConfirmModal(
                sharedPanelSettings,
                EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.ConfirmModalUxml));
            EditorAssetUtility.SetObjectReference(bootstrap, "confirmModalPresenter", confirmPresenter);

            // 9. Refresh TransitionUI + morning & evening illustration sprites
            TransitionPresenter transitionPresenter = ResolveOrCreateTransition(
                sharedPanelSettings,
                EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.TransitionViewUxml),
                EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.BgTransitionMorning),
                EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.BgTransitionEvening));
            EditorAssetUtility.SetObjectReference(bootstrap, "transitionPresenter", transitionPresenter);

            // 10. Create / Refresh ShellMenuUI (Main Menu + Credits + Esc Pause)
            ShellMenuPresenter shellMenuPresenter = ResolveOrCreateShellMenu(
                sharedPanelSettings,
                EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.ShellMenuViewUxml));
            EditorAssetUtility.SetObjectReference(bootstrap, "shellMenuPresenter", shellMenuPresenter);

            // 11. Refresh AudioManager with softened volumes & updated clips
            AudioManager audioManager = ResolveOrUpdateAudioManager();
            EditorAssetUtility.SetObjectReference(bootstrap, "audioManager", audioManager);

            EditorUtility.SetDirty(bootstrap);
            EditorSceneManager.MarkSceneDirty(activeScene);
            if (!EditorSceneManager.SaveScene(activeScene))
            {
                throw new InvalidOperationException($"Failed to save scene '{EditorPaths.MainGameScene}'.");
            }
        }

        private static PanelSettings ConfigurePanelSettingsAndCanvasScalers()
        {
            PanelSettings sharedPanel = AssetDatabase.LoadAssetAtPath<PanelSettings>(EditorPaths.GamePanelSettings)
                                        ?? SceneBootstrapper.ResolveOrCreatePanelSettings();

            ApplyReferenceScalingToPanelSettings(sharedPanel);

            UIDocument[] allDocs = Object.FindObjectsByType<UIDocument>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allDocs.Length; i++)
            {
                if (allDocs[i] != null && allDocs[i].panelSettings != null && allDocs[i].panelSettings != sharedPanel)
                {
                    ApplyReferenceScalingToPanelSettings(allDocs[i].panelSettings);
                }
            }

            UnityEngine.UI.CanvasScaler[] scalers = Object.FindObjectsByType<UnityEngine.UI.CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < scalers.Length; i++)
            {
                UnityEngine.UI.CanvasScaler scaler = scalers[i];
                if (scaler == null)
                {
                    continue;
                }

                scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
                EditorUtility.SetDirty(scaler);
            }

            return sharedPanel;
        }

        private static void ApplyReferenceScalingToPanelSettings(PanelSettings panel)
        {
            if (panel == null)
            {
                return;
            }

            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0.5f;
            EditorUtility.SetDirty(panel);
        }

        private static void RefreshWorldEnvironmentAndDeskSlots(GameBootstrap bootstrap)
        {
            var bootstrapSo = new SerializedObject(bootstrap);
            RoomEnvironmentView roomView = bootstrapSo.FindProperty("roomEnvironmentView")?.objectReferenceValue as RoomEnvironmentView
                                           ?? Object.FindFirstObjectByType<RoomEnvironmentView>();
            if (roomView == null)
            {
                return;
            }

            EditorAssetUtility.SetObjectReference(bootstrap, "roomEnvironmentView", roomView);

            Sprite officeSprite = EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.BgOffice);
            Sprite apartmentSprite = EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.BgApartment);

            var roomSo = new SerializedObject(roomView);
            GameObject officeRoot = roomSo.FindProperty("officeRoot")?.objectReferenceValue as GameObject
                                    ?? roomView.transform.Find("OfficeRoot")?.gameObject;
            GameObject apartmentRoot = roomSo.FindProperty("apartmentRoot")?.objectReferenceValue as GameObject
                                       ?? roomView.transform.Find("ApartmentRoot")?.gameObject;

            if (officeRoot != null)
            {
                UpdateBackgroundRenderer(officeRoot.transform, officeSprite);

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
                            renderer = existingChild.GetComponent<SpriteRenderer>() ?? existingChild.gameObject.AddComponent<SpriteRenderer>();
                        }
                    }

                    if (renderer == null)
                    {
                        var slotGo = new GameObject(slotName);
                        slotGo.transform.SetParent(slotsContainer, false);
                        renderer = slotGo.AddComponent<SpriteRenderer>();
                    }

                    renderer.transform.localPosition = VirtualPixelToWorld(CalibratedDeskSlotPositions[i]);
                    renderer.transform.localScale = Vector3.one;
                    renderer.sortingOrder = DecorationSortingOrder;
                    renderer.sprite = null;
                    renderer.enabled = false;
                    renderer.gameObject.SetActive(false);

                    EditorUtility.SetDirty(renderer);
                    EditorUtility.SetDirty(renderer.gameObject);
                    slotObjects[i] = renderer;
                }

                EditorAssetUtility.SetObjectReferenceArray(roomView, "deskDecorationSlots", slotObjects);
            }

            if (apartmentRoot != null)
            {
                UpdateBackgroundRenderer(apartmentRoot.transform, apartmentSprite);
            }

            EditorUtility.SetDirty(roomView);
            EditorUtility.SetDirty(roomView.gameObject);
        }

        private static void UpdateBackgroundRenderer(Transform root, Sprite sprite)
        {
            Transform bgTransform = root.Find("Background");
            if (bgTransform == null)
            {
                return;
            }

            bgTransform.localPosition = Vector3.zero;
            float uniformScale = 1f;
            if (sprite != null && sprite.bounds.size.y > 0.01f)
            {
                // Ensure full camera coverage (19.2 x 10.8 world units) even if aspect ratio slightly differs from 16:9
                float scaleY = 10.8f / sprite.bounds.size.y;
                float scaleX = sprite.bounds.size.x > 0.01f ? 19.2f / sprite.bounds.size.x : scaleY;
                uniformScale = Mathf.Max(scaleX, scaleY);
            }

            bgTransform.localScale = new Vector3(uniformScale, uniformScale, 1f);

            SpriteRenderer sr = bgTransform.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                sr.sprite = sprite;
                sr.sortingOrder = BackgroundSortingOrder;
                EditorUtility.SetDirty(sr);
            }

            EditorUtility.SetDirty(bgTransform);
        }

        private static ConfirmModalPresenter ResolveOrCreateConfirmModal(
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

            UIDocument document = modalObject.GetComponent<UIDocument>() ?? modalObject.AddComponent<UIDocument>();
            ConfigureRootUiDocument(document, sharedPanelSettings, confirmModalAsset, ConfirmModalSortingOrder);

            ConfirmModalPresenter presenter = modalObject.GetComponent<ConfirmModalPresenter>() ?? modalObject.AddComponent<ConfirmModalPresenter>();
            presenter.enabled = true;
            EditorAssetUtility.SetObjectReference(presenter, "uiDocument", document);
            EditorUtility.SetDirty(presenter);
            EditorUtility.SetDirty(modalObject);
            return presenter;
        }

        private static TransitionPresenter ResolveOrCreateTransition(
            PanelSettings sharedPanelSettings,
            VisualTreeAsset transitionViewAsset,
            Sprite morningSprite,
            Sprite eveningSprite)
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

            UIDocument document = transitionObject.GetComponent<UIDocument>() ?? transitionObject.AddComponent<UIDocument>();
            ConfigureRootUiDocument(document, sharedPanelSettings, transitionViewAsset, TransitionSortingOrder);

            TransitionPresenter presenter = transitionObject.GetComponent<TransitionPresenter>() ?? transitionObject.AddComponent<TransitionPresenter>();
            presenter.enabled = true;
            EditorAssetUtility.SetObjectReference(presenter, "uiDocument", document);
            EditorAssetUtility.SetObjectReference(presenter, "morningBackgroundSprite", morningSprite);
            EditorAssetUtility.SetObjectReference(presenter, "eveningBackgroundSprite", eveningSprite);
            EditorUtility.SetDirty(presenter);
            EditorUtility.SetDirty(transitionObject);
            return presenter;
        }

        private static ShellMenuPresenter ResolveOrCreateShellMenu(
            PanelSettings sharedPanelSettings,
            VisualTreeAsset shellMenuAsset)
        {
            ShellMenuPresenter existing = Object.FindFirstObjectByType<ShellMenuPresenter>();
            GameObject shellObject = existing != null ? existing.gameObject : FindRootObjectByName(ShellMenuObjectName);
            if (shellObject == null)
            {
                shellObject = new GameObject(ShellMenuObjectName);
            }

            shellObject.name = ShellMenuObjectName;
            shellObject.SetActive(true);
            if (shellObject.transform.parent != null)
            {
                shellObject.transform.SetParent(null, false);
            }

            UIDocument document = shellObject.GetComponent<UIDocument>() ?? shellObject.AddComponent<UIDocument>();
            ConfigureRootUiDocument(document, sharedPanelSettings, shellMenuAsset, ShellMenuSortingOrder);

            ShellMenuPresenter presenter = shellObject.GetComponent<ShellMenuPresenter>() ?? shellObject.AddComponent<ShellMenuPresenter>();
            presenter.enabled = true;
            EditorAssetUtility.SetObjectReference(presenter, "uiDocument", document);
            EditorUtility.SetDirty(presenter);
            EditorUtility.SetDirty(shellObject);
            return presenter;
        }

        private static AudioManager ResolveOrUpdateAudioManager()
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

            AudioManager manager = audioObject.GetComponent<AudioManager>() ?? audioObject.AddComponent<AudioManager>();

            AudioSource[] sources = audioObject.GetComponents<AudioSource>();
            while (sources.Length < 4)
            {
                audioObject.AddComponent<AudioSource>();
                sources = audioObject.GetComponents<AudioSource>();
            }

            for (int i = 0; i < 4; i++)
            {
                bool loop = i < 2;
                sources[i].playOnAwake = false;
                sources[i].loop = loop;
                sources[i].spatialBlend = 0f;
                sources[i].volume = loop ? 0f : 1f;
                EditorUtility.SetDirty(sources[i]);
            }

            var so = new SerializedObject(manager);
            so.FindProperty("ambientSourceA").objectReferenceValue = sources[0];
            so.FindProperty("ambientSourceB").objectReferenceValue = sources[1];
            so.FindProperty("sfxSource").objectReferenceValue = sources[2];
            so.FindProperty("voiceSource").objectReferenceValue = sources[3];

            SerializedProperty menuVolProp = so.FindProperty("mainMenuAmbientVolume");
            if (menuVolProp != null) menuVolProp.floatValue = 0.28f;
            so.FindProperty("officeAmbientVolume").floatValue = 0.52f;
            so.FindProperty("dayReportAmbientVolume").floatValue = 0.34f;
            so.FindProperty("apartmentAmbientVolume").floatValue = 0.22f;
            so.FindProperty("endScreenAmbientVolume").floatValue = 0.16f;

            so.FindProperty("officeAmbientClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(EditorPaths.AudioAmbientOffice);
            so.FindProperty("apartmentNightAmbientClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(EditorPaths.AudioAmbientApartment);
            so.FindProperty("uiClickClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(EditorPaths.AudioSfxClick);
            so.FindProperty("emailNotifyClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(EditorPaths.AudioSfxEmail);
            so.FindProperty("phoneMessageClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(EditorPaths.AudioSfxPhone);
            so.FindProperty("paymentClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(EditorPaths.AudioSfxPayment);
            so.FindProperty("serverAlarmClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(EditorPaths.AudioSfxServerAlarm);
            so.FindProperty("transitionStampClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(EditorPaths.AudioSfxTransitionStamp);
            so.FindProperty("defaultJessicaVoiceClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(EditorPaths.AudioSfxJessicaVoiceDefault);

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(manager);
            EditorUtility.SetDirty(audioObject);
            return manager;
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

        private static Vector3 VirtualPixelToWorld(Vector2 virtualPixel1920x1080)
        {
            return new Vector3(
                (virtualPixel1920x1080.x - 960f) / 100f,
                (virtualPixel1920x1080.y - 540f) / 100f,
                0f);
        }

        private static string FormatSeconds(float lengthSeconds)
        {
            int secTotal = Mathf.Max(1, Mathf.RoundToInt(lengthSeconds));
            int mins = secTotal / 60;
            int secs = secTotal % 60;
            return $"{mins}:{secs.ToString("D2", CultureInfo.InvariantCulture)}";
        }
    }
}
