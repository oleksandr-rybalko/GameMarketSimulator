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
    /// Step 9A setup tool (<c>Tools/Game Market Simulator/9A. Setup Hybrid C Visual Redesign</c>):
    /// 1) Converts all new art files in <c>Assets/_Project/Art/GeneratedPlaceholders</c> to <c>Sprite (2D and UI)</c>
    ///    and runs soft-edge flood-fill background removal on the 5 desk decoration items,
    /// 2) Binds all 8 indie game cover sprites (<c>cover_*.png</c>) to <see cref="GameOfferSO"/> assets by ID,
    /// 3) Updates office emails &amp; voice duration metadata so office windows stay strictly firm-only,
    /// 4) Wires <c>bg_transition_morning.png</c>, <c>bg_transition_evening.png</c>, refreshed Hybrid C UI documents,
    ///    and 5 calibrated desk decoration slots into <c>MainGame.unity</c> and saves the scene.
    /// </summary>
    public static class OfficeVisualRedesignSetupTool
    {
        private const string MenuPath = "Tools/Game Market Simulator/9A. Setup Hybrid C Visual Redesign";
        private const string ConfirmModalObjectName = "ConfirmModalUI";
        private const string TransitionObjectName = "TransitionUI";

        private const float OfficeSortingOrder = 10f;
        private const float ApartmentSortingOrder = 20f;
        private const float DailyReportSortingOrder = 30f;
        private const float ChapterEndSortingOrder = 50f;
        private const float ConfirmModalSortingOrder = 65f;
        private const float TransitionSortingOrder = 85f;
        private const float DebugSortingOrder = 100f;
        private const int BackgroundSortingOrder = 0;
        private const int DecorationSortingOrder = 10;

        // 5 desk decoration positions in 1920x1080 virtual screen space (bottom-left origin),
        // framing the centered 1320px Hybrid C monitor cleanly on the wooden desk in bg_office.png.
        private static readonly Vector2[] CalibratedDeskSlotPositions =
        {
            new Vector2(112f, 205f),  // Slot 0: decor_cactus (left back desk)
            new Vector2(1695f, 210f), // Slot 1: decor_mug (right back desk)
            new Vector2(1825f, 192f), // Slot 2: decor_figurine (far right desk)
            new Vector2(234f, 170f),  // Slot 3: decor_jessica_mug (left front desk)
            new Vector2(1505f, 188f)  // Slot 4: decor_motorcycle (right-of-stand desk, clear of sticky notes & mouse)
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

        [MenuItem(MenuPath, false, 9)]
        public static void SetupHybridCVisualRedesignMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog(
                    "Game Market Simulator",
                    "Wyjdź z trybu Play przed uruchomieniem '9A. Setup Hybrid C Visual Redesign'.",
                    "OK");
                return;
            }

            RunSetupInternal(interactivePrompt: true);
        }

        /// <summary>
        /// Batchmode entry point (<c>-executeMethod GameMarketSim.Editor.OfficeVisualRedesignSetupTool.RunBatchSetup</c>).
        /// </summary>
        public static void RunBatchSetup()
        {
            RunSetupInternal(interactivePrompt: false);
        }

        private static void RunSetupInternal(bool interactivePrompt)
        {
            EditorAssetUtility.EnsureFolders(EditorPaths.RequiredFolders);

            // 1. Convert all new art assets to Sprite (2D and UI) + flood-fill alpha cutout on 5 desk decor items
            DeskDecorAlphaCutoutUtility.ProcessAllStep9AArtAssets(forceRecutDecor: false);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 2. Bind 8 game covers, updated avatars/decor sprites, real voice duration, and firm-only office emails
            GameDatabaseSO database = EditorAssetUtility.LoadRequiredAsset<GameDatabaseSO>(EditorPaths.GameDatabase);
            BindEightGameOfferCovers(database);
            RefreshDatabaseSpritesAndCleanOfficeTexts(database);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 3. Wire MainGame.unity (backgrounds, 5 desk slots, TransitionUI sprites, all Hybrid C UI documents)
            WireMainScene(database, interactivePrompt);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            Debug.Log(
                "[OfficeVisualRedesignSetupTool] Step 9A completed successfully! " +
                "All GeneratedPlaceholders converted to Sprite (2D and UI), 5 desk decorations cut out with soft alpha edges, " +
                "8 game covers bound to GameOfferSO, TransitionUI wired with morning/evening illustrations, and MainGame.unity saved.");
        }

        private static void BindEightGameOfferCovers(GameDatabaseSO database)
        {
            var coverLookup = new Dictionary<string, Sprite>(StringComparer.Ordinal);
            for (int i = 0; i < OfferCoverMappings.Length; i++)
            {
                (string offerId, string coverPath) = OfferCoverMappings[i];
                Sprite coverSprite = EditorAssetUtility.LoadRequiredAsset<Sprite>(coverPath);
                coverLookup[offerId] = coverSprite;
            }

            int boundCount = 0;
            IReadOnlyList<GameOfferSO> offers = database.GameOffers;
            for (int i = 0; i < offers.Count; i++)
            {
                GameOfferSO offer = offers[i];
                if (offer == null || string.IsNullOrEmpty(offer.Id))
                {
                    continue;
                }

                if (coverLookup.TryGetValue(offer.Id, out Sprite matchedCover) && matchedCover != null)
                {
                    EditorAssetUtility.SetObjectReference(offer, "coverArt", matchedCover);
                    boundCount++;
                }
                else
                {
                    Debug.LogWarning($"[OfficeVisualRedesignSetupTool] No cover mapping found for offer '{offer.Id}'.");
                }
            }

            Debug.Log($"[OfficeVisualRedesignSetupTool] Bound {boundCount}/{OfferCoverMappings.Length} cover sprites to GameOfferSO assets.");
        }

        private static void RefreshDatabaseSpritesAndCleanOfficeTexts(GameDatabaseSO database)
        {
            // 1. Update Marek portrait on GameDatabaseSO
            Sprite marekSprite = EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.AvatarMarek);
            EditorAssetUtility.SetObjectReference(database, "marekAvatar", marekSprite);

            // Verify future Step 9B sprites are imported and loadable as Sprite (2D and UI)
            EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.AvatarDorota);
            EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.BgEveningCoffee);
            EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.BgEveningWork);
            EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.BgEveningRest);

            // 2. Re-link transparent desk decoration sprites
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
                        Sprite s = EditorAssetUtility.LoadRequiredAsset<Sprite>(spritePath);
                        EditorAssetUtility.SetObjectReference(item, "sprite", s);
                    }
                }
            }

            // 3. Re-link Jessica avatar + Pianka photo + sync voiceDurationLabel to real AudioClip.length
            Sprite jessicaSprite = EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.AvatarJessica);
            Sprite piankaSprite = EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.PhotoPianka);
            AudioClip defaultVoice = AssetDatabase.LoadAssetAtPath<AudioClip>(EditorPaths.AudioSfxJessicaVoiceDefault);

            if (database.Dialogues != null)
            {
                for (int i = 0; i < database.Dialogues.Count; i++)
                {
                    DialogueNodeSO node = database.Dialogues[i];
                    if (node == null)
                    {
                        continue;
                    }

                    var nodeSo = new SerializedObject(node);
                    nodeSo.FindProperty("senderAvatar").objectReferenceValue = jessicaSprite;

                    SerializedProperty photoProp = nodeSo.FindProperty("attachmentPhoto");
                    if (photoProp != null && photoProp.objectReferenceValue != null)
                    {
                        photoProp.objectReferenceValue = piankaSprite;
                    }

                    AudioClip clipForDay = node.VoiceMessageClip != null
                        ? node.VoiceMessageClip
                        : database.GetJessicaVoiceClipForMilestone(node.MilestoneIndex);
                    if (clipForDay == null)
                    {
                        clipForDay = defaultVoice;
                    }

                    SerializedProperty durationProp = nodeSo.FindProperty("voiceDurationLabel");
                    if (durationProp != null)
                    {
                        durationProp.stringValue = node.HasVoiceMessage && clipForDay != null
                            ? FormatSeconds(clipForDay.length)
                            : string.Empty;
                    }

                    nodeSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(node);
                }
            }

            // 4. Strip private-finance / rent mentions from office emails so office stays strictly firm-only
            if (database.EmailTemplates != null)
            {
                for (int i = 0; i < database.EmailTemplates.Count; i++)
                {
                    EmailTemplateSO email = database.EmailTemplates[i];
                    if (email == null || string.IsNullOrEmpty(email.BodyText))
                    {
                        continue;
                    }

                    string cleaned = email.BodyText
                        .Replace("• Prywatnie: pamiętaj o opłacaniu czynszu ($600 w Dniu 2 oraz $600 w Dniu 4) z Konta osobistego.\n", string.Empty)
                        .Replace("\n• Prywatnie: pamiętaj o opłacaniu czynszu ($600 w Dniu 2 oraz $600 w Dniu 4) z Konta osobistego.", string.Empty)
                        .Replace("UWAGA PRYWATNA: Dziś wieczorem mija termin pierwszego czynszu za mieszkanie ($600 z Konta prywatnego).\n\n", string.Empty)
                        .Replace(" (i rozważ czynsz $600 wieczorem)", string.Empty);

                    if (!string.Equals(cleaned, email.BodyText, StringComparison.Ordinal))
                    {
                        var emailSo = new SerializedObject(email);
                        emailSo.FindProperty("bodyText").stringValue = cleaned;
                        emailSo.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(email);
                    }
                }
            }

            EditorUtility.SetDirty(database);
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

            PanelSettings sharedPanelSettings = ResolveExistingPanelSettings();

            // 1. Refresh World2D backgrounds + 5 calibrated desk decoration slots
            RefreshWorldEnvironmentAndDeskSlots(bootstrap);

            // 2. Refresh OfficeUI + templates
            OfficeMonitorPresenter office = Object.FindFirstObjectByType<OfficeMonitorPresenter>();
            if (office != null)
            {
                UIDocument doc = office.GetComponent<UIDocument>();
                if (doc != null)
                {
                    PanelSettings panel = doc.panelSettings != null ? doc.panelSettings : sharedPanelSettings;
                    ConfigureRootUiDocument(
                        doc,
                        panel,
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
                EditorUtility.SetDirty(office);
            }

            // 3. Refresh DailyReportUI + row template
            DailyReportPresenter report = Object.FindFirstObjectByType<DailyReportPresenter>();
            if (report != null)
            {
                UIDocument doc = report.GetComponent<UIDocument>();
                if (doc != null)
                {
                    PanelSettings panel = doc.panelSettings != null ? doc.panelSettings : sharedPanelSettings;
                    ConfigureRootUiDocument(
                        doc,
                        panel,
                        EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.DailyReportViewUxml),
                        DailyReportSortingOrder);
                }

                EditorAssetUtility.SetObjectReference(
                    report,
                    "gameRowTemplate",
                    EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.DailyReportGameRowTemplateUxml));
                EditorUtility.SetDirty(report);
            }

            // 4. Refresh ApartmentUI + Pianka photo
            ApartmentPresenter apartment = Object.FindFirstObjectByType<ApartmentPresenter>();
            if (apartment != null)
            {
                UIDocument doc = apartment.GetComponent<UIDocument>();
                if (doc != null)
                {
                    PanelSettings panel = doc.panelSettings != null ? doc.panelSettings : sharedPanelSettings;
                    ConfigureRootUiDocument(
                        doc,
                        panel,
                        EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.ApartmentViewUxml),
                        ApartmentSortingOrder);
                }

                EditorAssetUtility.SetObjectReference(
                    apartment,
                    "fallbackKittenPhoto",
                    EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.PhotoPianka));
                EditorUtility.SetDirty(apartment);
            }

            // 5. Refresh ConfirmModalUI
            ConfirmModalPresenter confirmPresenter = ResolveOrCreateConfirmModal(
                sharedPanelSettings,
                EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.ConfirmModalUxml));
            EditorAssetUtility.SetObjectReference(bootstrap, "confirmModalPresenter", confirmPresenter);

            // 6. Refresh TransitionUI + morning & evening illustration sprites
            TransitionPresenter transitionPresenter = ResolveOrCreateTransition(
                sharedPanelSettings,
                EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.TransitionViewUxml),
                EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.BgTransitionMorning),
                EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.BgTransitionEvening));
            EditorAssetUtility.SetObjectReference(bootstrap, "transitionPresenter", transitionPresenter);

            EditorUtility.SetDirty(bootstrap);
            EditorSceneManager.MarkSceneDirty(activeScene);
            if (!EditorSceneManager.SaveScene(activeScene))
            {
                throw new InvalidOperationException($"Failed to save scene '{EditorPaths.MainGameScene}'.");
            }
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
            bgTransform.localScale = Vector3.one;

            SpriteRenderer sr = bgTransform.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                sr.sprite = sprite;
                sr.sortingOrder = BackgroundSortingOrder;
                EditorUtility.SetDirty(sr);
            }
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
            PanelSettings panel = document.panelSettings != null ? document.panelSettings : sharedPanelSettings;
            ConfigureRootUiDocument(document, panel, confirmModalAsset, ConfirmModalSortingOrder);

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
            PanelSettings panel = document.panelSettings != null ? document.panelSettings : sharedPanelSettings;
            ConfigureRootUiDocument(document, panel, transitionViewAsset, TransitionSortingOrder);

            TransitionPresenter presenter = transitionObject.GetComponent<TransitionPresenter>() ?? transitionObject.AddComponent<TransitionPresenter>();
            presenter.enabled = true;
            EditorAssetUtility.SetObjectReference(presenter, "uiDocument", document);
            EditorAssetUtility.SetObjectReference(presenter, "morningBackgroundSprite", morningSprite);
            EditorAssetUtility.SetObjectReference(presenter, "eveningBackgroundSprite", eveningSprite);
            EditorUtility.SetDirty(presenter);
            EditorUtility.SetDirty(transitionObject);
            return presenter;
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
