using System;
using System.IO;
using GameMarketSim.Core;
using GameMarketSim.Data;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace GameMarketSim.Editor
{
    /// <summary>
    /// Step 2 setup tool: generates Chapter 1 MVP ScriptableObject assets (balance config, 5 milestones,
    /// 5 indie game offers, 3 desk decorations, 4 Jessica dialogues), links them into GameDatabase.asset,
    /// and wires GameDatabase into GameBootstrap in MainGame.unity without resetting scene objects or PanelSettings.
    /// </summary>
    public static class MvpAssetGenerator
    {
        private const string MenuPath = "Tools/Game Market Simulator/2. Generate MVP Data Assets";

        [MenuItem(MenuPath, false, 2)]
        public static void GenerateMvpDataAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Game Market Simulator", "Exit Play Mode before running the data generator.", "OK");
                return;
            }

            EditorAssetUtility.EnsureFolders(EditorPaths.RequiredFolders);
            EnsurePlaceholderSpritesExist();

            GameBalanceConfigSO balanceConfig = GenerateBalanceConfig();
            MilestoneSO[] milestones = GenerateMilestones();
            GameOfferSO[] offers = GenerateGameOffers();
            DecorationItemSO[] decorations = GenerateDecorations();
            DialogueNodeSO[] dialogues = GenerateDialogues();

            GameDatabaseSO database = GenerateDatabase(balanceConfig, milestones, offers, decorations, dialogues);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            WireDatabaseIntoMainScene(database);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log(
                $"[MvpAssetGenerator] Generated Chapter 1 MVP data in '{EditorPaths.DataRoot}': " +
                $"BalanceConfig ($10,000 company / $1,200 personal / $800 salary / $25,000 & 2 games target), " +
                $"{milestones.Length} milestones, {offers.Length} offers, {decorations.Length} decorations, " +
                $"{dialogues.Length} Jessica dialogues. Linked to GameDatabase.asset and GameBootstrap.");
        }

        // ------------------------------------------------------------------ balance

        private static GameBalanceConfigSO GenerateBalanceConfig()
        {
            var config = EditorAssetUtility.CreateOrLoadAsset<GameBalanceConfigSO>(EditorPaths.GameBalanceConfig);
            var so = new SerializedObject(config);

            FindRequired(so, "startingCompanyCash").intValue = 10000;
            FindRequired(so, "startingPersonalCash").intValue = 1200;
            FindRequired(so, "personalSalaryPerMilestone").intValue = 800;
            FindRequired(so, "targetCompanyCash").intValue = 25000;
            FindRequired(so, "requiredProfitableGames").intValue = 2;
            FindRequired(so, "startingReputation").intValue = 50;
            FindRequired(so, "startingJessicaAffinity").intValue = 60;
            FindRequired(so, "defaultGamePrice").intValue = 20;
            FindRequired(so, "saleEventDemandMultiplier").floatValue = 1.5f;

            ApplyAndMarkDirty(so, config);
            return config;
        }

        // ------------------------------------------------------------------ milestones (5 key days)

        private static MilestoneSO[] GenerateMilestones()
        {
            var specs = new (string fileName, int index, string dateLabel, string title, int daysSkipped, int rentDue, bool isSale, float demandMult, string desc)[]
            {
                (
                    "Milestone_01_Start.asset",
                    0,
                    "Dzień 1 — 5 Stycznia",
                    "Start",
                    0,
                    0,
                    false,
                    1.0f,
                    "Otwarcie własnego wydawnictwa gier indie. Czas podpisać pierwsze kontrakty wydawnicze."
                ),
                (
                    "Milestone_02_PierwszeZyski.asset",
                    1,
                    "Dzień 2 — 15 Stycznia",
                    "Pierwsze zyski",
                    10,
                    600,
                    false,
                    1.0f,
                    "Pierwsze raporty sprzedażowe trafiają na konto firmy. Wieczorem mija termin opłaty czynszu ($600)."
                ),
                (
                    "Milestone_03_SpadekZainteresowania.asset",
                    2,
                    "Dzień 3 — 28 Stycznia",
                    "Spadek zainteresowania",
                    13,
                    0,
                    false,
                    0.75f,
                    "Premierowy szum wokół starszych gier słabnie. Warto rozszerzyć katalog lub skorygować ceny."
                ),
                (
                    "Milestone_04_SezonowaWyprzedaz.asset",
                    3,
                    "Dzień 4 — 14 Lutego",
                    "Sezonowa wyprzedaż",
                    17,
                    600,
                    true,
                    1.0f,
                    "Wielka sezonowa wyprzedaż napędza ruch graczy! Zadbaj o serwery i pamiętaj o czynszu ($600)."
                ),
                (
                    "Milestone_05_PodsumowanieRozdzialu.asset",
                    4,
                    "Dzień 5 — 28 Lutego",
                    "Podsumowanie rozdziału",
                    14,
                    0,
                    false,
                    1.0f,
                    "Finał Rozdziału 1. Czas rozliczyć kapitał wydawnictwa oraz liczbę rentownych premier."
                )
            };

            var results = new MilestoneSO[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                var s = specs[i];
                string path = $"{EditorPaths.DataMilestones}/{s.fileName}";
                var asset = EditorAssetUtility.CreateOrLoadAsset<MilestoneSO>(path);
                var so = new SerializedObject(asset);

                FindRequired(so, "index").intValue = s.index;
                FindRequired(so, "dateLabel").stringValue = s.dateLabel;
                FindRequired(so, "title").stringValue = s.title;
                FindRequired(so, "daysSkipped").intValue = s.daysSkipped;
                FindRequired(so, "rentDueAmount").intValue = s.rentDue;
                FindRequired(so, "isSaleEvent").boolValue = s.isSale;
                FindRequired(so, "demandMultiplier").floatValue = s.demandMult;
                FindRequired(so, "description").stringValue = s.desc;

                ApplyAndMarkDirty(so, asset);
                results[i] = asset;
            }

            return results;
        }

        // ------------------------------------------------------------------ indie game offers (5 offers, $2,000-$8,000)

        private static GameOfferSO[] GenerateGameOffers()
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

        // ------------------------------------------------------------------ desk decorations (3 items)

        private static DecorationItemSO[] GenerateDecorations()
        {
            Sprite cactusSprite = EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.DecorCactus);
            Sprite mugSprite = EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.DecorMug);
            Sprite figurineSprite = EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.DecorFigurine);

            var specs = new (string fileName, string id, string displayName, string desc, int price, int slotIndex, Sprite sprite)[]
            {
                (
                    "Decor_01_Kaktus.asset",
                    "decor_cactus",
                    "Kaktus",
                    "Niewymagający sukulent w terakotowej doniczce. Przetrwa nawet najdłuższy nocny dyżur w biurze.",
                    180,
                    0,
                    cactusSprite
                ),
                (
                    "Decor_02_Kubek.asset",
                    "decor_mug",
                    "Kubek",
                    "Ceramiczny kubek z serduszkiem na mocne espresso zaparzone przez Jessicę.",
                    260,
                    1,
                    mugSprite
                ),
                (
                    "Decor_03_Figurka.asset",
                    "decor_figurine",
                    "Figurka",
                    "Kolekcjonerska figurka bohatera retro RPG — obowiązkowa ozdoba biurka każdego wydawcy indie.",
                    450,
                    2,
                    figurineSprite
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

        // ------------------------------------------------------------------ Jessica dialogues (4 nodes)

        private static DialogueNodeSO[] GenerateDialogues()
        {
            Sprite jessicaAvatar = EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.AvatarJessica);

            var specs = new (string fileName, string id, int milestoneIndex, string message, DialogueChoice choiceA, DialogueChoice choiceB)[]
            {
                (
                    "Dialogue_01_PierwszyDzien.asset",
                    "dialogue_jessica_01",
                    0,
                    "Hej Panie Prezesie! Jak tam pierwszy dzień we własnym wydawnictwie? Właśnie wróciłam ze zmiany w kawiarni, pachnę podwójnym espresso, a mała Pianka już poluje na moje sznurówki :) Żyjesz jeszcze po tym całym stresie?",
                    new DialogueChoice(
                        "Ledwo żyję, ale było warto! Wymiziaj Piankę za uchem, zamykam laptopa i robię nam kolację.",
                        "Ooo, kolacja od samego szefa wydawnictwa? To rozumiem! Pianka mruczy z aprobatą, czekamy na Ciebie <3",
                        relationshipDelta: 8,
                        ethicsDelta: 1),
                    new DialogueChoice(
                        "Daj mi jeszcze godzinkę, muszę przeklikać tabelki z licencjami. Zjedz coś dziś beze mnie.",
                        "Pierwszy dzień i już randkujesz z Excelem zamiast ze mną? Ech... tylko nie siedź nad tym do północy, pracusiu.",
                        relationshipDelta: -5,
                        ethicsDelta: 0)
                ),
                (
                    "Dialogue_02_CzynszIKawa.asset",
                    "dialogue_jessica_02",
                    1,
                    "Dzisiaj klient poprosił o bezkofeinowe latte bez mleka i bez kawy, czyli w sumie wrzątek za 22 zł... :D Słuchaj kochanie, zanim znów utoniesz w wykresach — pamiętasz, że dziś mija termin czynszu ($600)? Kliknij przelew w banku, bo Pianka nie zamierza mieszkać pod mostem!",
                    new DialogueChoice(
                        "Spokojna głowa, już wchodzę w bank i opłacam czynsz! Królewski parapet Pianki jest w pełni bezpieczny.",
                        "Uff, mój bohater! W nagrodę przemyciłam dla Ciebie ciepłą cynamonkę spod lady w kawiarni ;)",
                        relationshipDelta: 7,
                        ethicsDelta: 2),
                    new DialogueChoice(
                        "Tak, tak, pamiętam... Nie zawracaj mi teraz głowy rachunkami, liczę marżę z ostatniej premiery.",
                        "Serio? Ja tu pilnuję, żeby właściciel nie odciął Ci prądu od routera, a Ty swoje... Weź czasem głęboki oddech.",
                        relationshipDelta: -6,
                        ethicsDelta: -2)
                ),
                (
                    "Dialogue_03_Przepracowanie.asset",
                    "dialogue_jessica_03",
                    2,
                    "Hej... widziałam, że o trzeciej nad ranem znów świecił Ci się monitor. Pianka zwinęła się w kłębek na Twojej bluzie i pilnuje, żebyś wreszcie odpoczął :) Wiem, że rynek gier bywa kapryśny, ale zaczynam tęsknić za moim chłopakiem sprzed ery wielkiego biznesu. Odłożysz dziś pracę chociaż na wieczór?",
                    new DialogueChoice(
                        "Masz całkowitą rację, trochę mnie poniosło z pracą. Wyciszam powiadomienia — dzisiejszy wieczór należy tylko do Was dwóch.",
                        "No wreszcie mówisz jak człowiek, a nie jak raport giełdowy! Włączamy film, robię gorące kakao, a Pianka zajmuje środek kanapy <3",
                        relationshipDelta: 10,
                        ethicsDelta: 3),
                    new DialogueChoice(
                        "Jessica, samo się nie zarobi. Jak teraz odpuszczę przy spadku popytu, to cała firma pójdzie na dno.",
                        "Rozumiem presję, naprawdę... Tylko uważaj, żebyś w pogoni za tym sukcesem nie przegapił normalnego życia tuż obok.",
                        relationshipDelta: -8,
                        ethicsDelta: -3)
                ),
                (
                    "Dialogue_04_WyprzedazIRachunki.asset",
                    "dialogue_jessica_04",
                    3,
                    "W kawiarni dziś istne szaleństwo przez zimowe promocje, ledwo czuję nogi! U Ciebie na wyprzedaży serwery pewnie też parują jak mój ekspres? ;) Przy okazji przypominajka od Twojej ulubionej księgowej: wskoczył kolejny czynsz ($600), a Pianka właśnie podarła kopertę ze spółdzielni, bo uznała ją za mysz...",
                    new DialogueChoice(
                        "Haha, daj Piance chrupka za walkę z biurokracją! Zaraz opłacę czynsz w telefonie, a Tobie należy się masaż stóp po zmianie.",
                        "Robię screena jako dowód obietnicy! Jesteś kochany, ogarniaj tę wyprzedaż na spokojnie i wracaj do nas <3",
                        relationshipDelta: 9,
                        ethicsDelta: 2),
                    new DialogueChoice(
                        "Nie teraz, mam szczyt sezonu wyprzedażowego! Pogadamy jak zamknę rozdział i dobiję do celu finansowego.",
                        "Jasne, 'pogadamy później' — Twoje nowe firmowe hasło. Opłać chociaż ten czynsz przed snem, Panie Wielki Wydawco.",
                        relationshipDelta: -7,
                        ethicsDelta: -2)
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

                SerializedProperty choicesProp = FindRequired(so, "choices");
                choicesProp.arraySize = 2;
                WriteChoice(choicesProp.GetArrayElementAtIndex(0), s.choiceA);
                WriteChoice(choicesProp.GetArrayElementAtIndex(1), s.choiceB);

                ApplyAndMarkDirty(so, asset);
                results[i] = asset;
            }

            return results;
        }

        private static void WriteChoice(SerializedProperty choiceElement, DialogueChoice choice)
        {
            FindRequiredRelative(choiceElement, "replyText").stringValue = choice.ReplyText;
            FindRequiredRelative(choiceElement, "followUpText").stringValue = choice.FollowUpText;
            FindRequiredRelative(choiceElement, "relationshipDelta").intValue = choice.RelationshipDelta;
            FindRequiredRelative(choiceElement, "ethicsDelta").intValue = choice.EthicsDelta;
        }

        // ------------------------------------------------------------------ database & scene wiring

        private static GameDatabaseSO GenerateDatabase(
            GameBalanceConfigSO balanceConfig,
            MilestoneSO[] milestones,
            GameOfferSO[] offers,
            DecorationItemSO[] decorations,
            DialogueNodeSO[] dialogues)
        {
            var database = EditorAssetUtility.CreateOrLoadAsset<GameDatabaseSO>(EditorPaths.GameDatabase);

            EditorAssetUtility.SetObjectReference(database, "balanceConfig", balanceConfig);
            EditorAssetUtility.SetObjectReferenceArray(database, "milestones", milestones);
            EditorAssetUtility.SetObjectReferenceArray(database, "gameOffers", offers);
            EditorAssetUtility.SetObjectReferenceArray(database, "decorations", decorations);
            EditorAssetUtility.SetObjectReferenceArray(database, "dialogues", dialogues);

            EditorUtility.SetDirty(database);
            return database;
        }

        private static void WireDatabaseIntoMainScene(GameDatabaseSO database)
        {
            string absoluteScenePath = EditorAssetUtility.ToAbsolutePath(EditorPaths.MainGameScene);
            if (!File.Exists(absoluteScenePath))
            {
                Debug.LogWarning(
                    $"[MvpAssetGenerator] Scene '{EditorPaths.MainGameScene}' does not exist yet. " +
                    "Run 'Tools/Game Market Simulator/1. Generate Placeholders & Setup Scene' first.");
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != EditorPaths.MainGameScene)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    Debug.LogWarning("[MvpAssetGenerator] Scene switch cancelled by user; wire GameDatabase manually or re-run.");
                    return;
                }

                activeScene = EditorSceneManager.OpenScene(EditorPaths.MainGameScene, OpenSceneMode.Single);
            }

            GameBootstrap bootstrap = Object.FindFirstObjectByType<GameBootstrap>();
            if (bootstrap == null)
            {
                Debug.LogError(
                    $"[MvpAssetGenerator] GameBootstrap not found in '{EditorPaths.MainGameScene}'. " +
                    "Run 'Tools/Game Market Simulator/1. Generate Placeholders & Setup Scene'.");
                return;
            }

            EditorAssetUtility.SetObjectReference(bootstrap, "gameDatabase", database);

            // Safeguard UI PanelSettings: never overwrite an existing assignment, only repair if missing.
            UIDocument uiDocument = Object.FindFirstObjectByType<UIDocument>();
            if (uiDocument != null && uiDocument.panelSettings == null)
            {
                PanelSettings panelSettings = SceneBootstrapper.ResolveOrCreatePanelSettings();
                uiDocument.panelSettings = panelSettings;
                EditorAssetUtility.SetObjectReference(uiDocument, "m_PanelSettings", panelSettings);
                Debug.Log("[MvpAssetGenerator] Restored missing PanelSettings reference on UIDocument.");
            }

            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
        }

        // ------------------------------------------------------------------ internal helpers

        private static void EnsurePlaceholderSpritesExist()
        {
            string[] requiredSprites =
            {
                EditorPaths.DecorCactus,
                EditorPaths.DecorMug,
                EditorPaths.DecorFigurine,
                EditorPaths.AvatarJessica
            };

            foreach (string spritePath in requiredSprites)
            {
                if (AssetDatabase.LoadAssetAtPath<Sprite>(spritePath) == null)
                {
                    PlaceholderArtGenerator.GenerateAll();
                    break;
                }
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

        private static SerializedProperty FindRequiredRelative(SerializedProperty parentProperty, string relativeName)
        {
            SerializedProperty property = parentProperty.FindPropertyRelative(relativeName);
            if (property == null)
            {
                throw new InvalidOperationException(
                    $"Relative serialized property '{relativeName}' not found on '{parentProperty.propertyPath}'.");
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
