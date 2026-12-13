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

namespace GameMarketSim.Editor
{
    /// <summary>
    /// Step 5 setup tool: non-destructively adds/updates the root-level <c>ApartmentUI</c> GameObject
    /// (<see cref="UIDocument"/> + <see cref="ApartmentPresenter"/>) and verifies/wires the 3 office desk
    /// decoration <see cref="SpriteRenderer"/> slots in <c>MainGame.unity</c>, while strictly preserving
    /// existing <see cref="PanelSettings"/>, <see cref="GameDatabaseSO"/>, <c>OfficeMonitorUI</c>, and <c>DailyReportUI</c>.
    /// </summary>
    public static class EveningApartmentSetupTool
    {
        private const string MenuPath = "Tools/Game Market Simulator/5. Setup Evening Apartment UI";
        private const string ApartmentObjectName = "ApartmentUI";
        private const float ApartmentSortingOrder = 20f;
        private const int DecorationSortingOrder = 10;

        // Desk decoration slot positions in background pixel space (bottom-left origin, bottom-center pivot),
        // positioned cleanly on the office desk to the left and right of the monitor bezel (5 slots).
        private static readonly Vector2[] DeskSlotPixelPositions =
        {
            new Vector2(110f, 192f),
            new Vector2(1695f, 192f),
            new Vector2(1835f, 192f),
            new Vector2(238f, 180f),
            new Vector2(1460f, 168f)
        };

        [MenuItem(MenuPath, false, 5)]
        public static void SetupEveningApartmentUi()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog(
                    "Game Market Simulator",
                    "Exit Play Mode before running '5. Setup Evening Apartment UI'.",
                    "OK");
                return;
            }

            EditorAssetUtility.EnsureFolders(EditorPaths.RequiredFolders);
            AssetDatabase.Refresh();

            string absoluteScenePath = EditorAssetUtility.ToAbsolutePath(EditorPaths.MainGameScene);
            if (!File.Exists(absoluteScenePath))
            {
                Debug.LogError(
                    $"[EveningApartmentSetupTool] Scene '{EditorPaths.MainGameScene}' was not found. " +
                    "Run 'Tools/Game Market Simulator/1. Generate Placeholders & Setup Scene' first.");
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != EditorPaths.MainGameScene)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    Debug.LogWarning("[EveningApartmentSetupTool] Scene open cancelled by user.");
                    return;
                }

                activeScene = EditorSceneManager.OpenScene(EditorPaths.MainGameScene, OpenSceneMode.Single);
            }

            var apartmentViewAsset = EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.ApartmentViewUxml);

            GameBootstrap bootstrap = Object.FindFirstObjectByType<GameBootstrap>();
            if (bootstrap == null)
            {
                Debug.LogError(
                    $"[EveningApartmentSetupTool] GameBootstrap not found in '{EditorPaths.MainGameScene}'. " +
                    "Run 'Tools/Game Market Simulator/1. Generate Placeholders & Setup Scene' first.");
                return;
            }

            // Preserve existing GameDatabaseSO reference; only repair from asset if currently unassigned.
            if (bootstrap.GameDatabase == null)
            {
                var fallbackDatabase = AssetDatabase.LoadAssetAtPath<GameDatabaseSO>(EditorPaths.GameDatabase);
                if (fallbackDatabase != null)
                {
                    EditorAssetUtility.SetObjectReference(bootstrap, "gameDatabase", fallbackDatabase);
                }
            }

            PanelSettings sharedPanelSettings = ResolveExistingPanelSettings();

            RoomEnvironmentView roomView = EnsureRoomEnvironmentAndDeskSlots(bootstrap);

            ApartmentPresenter apartmentPresenter = ResolveOrCreateRootApartmentObject(
                sharedPanelSettings,
                apartmentViewAsset);

            EditorAssetUtility.SetObjectReference(bootstrap, "apartmentPresenter", apartmentPresenter);

            // Refresh DebugOverlay sourceAsset on UI only if missing, preserving its PanelSettings.
            DebugRoomTogglePresenter debugPresenter = Object.FindFirstObjectByType<DebugRoomTogglePresenter>();
            if (debugPresenter != null)
            {
                UIDocument debugDoc = debugPresenter.GetComponent<UIDocument>();
                if (debugDoc != null && debugDoc.visualTreeAsset == null)
                {
                    var debugOverlayAsset = EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.DebugOverlayUxml);
                    ConfigureRootUiDocument(debugDoc, sharedPanelSettings, debugOverlayAsset, 100f);
                }
            }

            if (roomView != null)
            {
                EditorUtility.SetDirty(roomView);
                EditorUtility.SetDirty(roomView.gameObject);
            }

            EditorUtility.SetDirty(apartmentPresenter);
            EditorUtility.SetDirty(apartmentPresenter.gameObject);
            EditorUtility.SetDirty(bootstrap);

            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log(
                $"[EveningApartmentSetupTool] ApartmentUI configured in '{EditorPaths.MainGameScene}' (sortingOrder={ApartmentSortingOrder}) " +
                "and 3 desk decoration slots verified under OfficeRoot. " +
                $"Preserved PanelSettings ('{sharedPanelSettings.name}'), OfficeMonitorUI, DailyReportUI, and GameDatabaseSO " +
                $"('{(bootstrap.GameDatabase != null ? bootstrap.GameDatabase.name : "null")}').");
        }

        private static PanelSettings ResolveExistingPanelSettings()
        {
            OfficeMonitorPresenter officePresenter = Object.FindFirstObjectByType<OfficeMonitorPresenter>();
            if (officePresenter != null)
            {
                UIDocument officeDoc = officePresenter.GetComponent<UIDocument>();
                if (officeDoc != null && officeDoc.panelSettings != null)
                {
                    return officeDoc.panelSettings;
                }
            }

            DailyReportPresenter reportPresenter = Object.FindFirstObjectByType<DailyReportPresenter>();
            if (reportPresenter != null)
            {
                UIDocument reportDoc = reportPresenter.GetComponent<UIDocument>();
                if (reportDoc != null && reportDoc.panelSettings != null)
                {
                    return reportDoc.panelSettings;
                }
            }

            DebugRoomTogglePresenter debugPresenter = Object.FindFirstObjectByType<DebugRoomTogglePresenter>();
            if (debugPresenter != null)
            {
                UIDocument debugDoc = debugPresenter.GetComponent<UIDocument>();
                if (debugDoc != null && debugDoc.panelSettings != null)
                {
                    return debugDoc.panelSettings;
                }
            }

            return SceneBootstrapper.ResolveOrCreatePanelSettings();
        }

        private static RoomEnvironmentView EnsureRoomEnvironmentAndDeskSlots(GameBootstrap bootstrap)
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
                Debug.LogWarning("[EveningApartmentSetupTool] RoomEnvironmentView was not found in the scene.");
                return null;
            }

            var roomSo = new SerializedObject(roomView);
            GameObject officeRoot = roomSo.FindProperty("officeRoot")?.objectReferenceValue as GameObject;
            if (officeRoot == null)
            {
                Transform officeTransform = roomView.transform.Find("OfficeRoot");
                if (officeTransform != null)
                {
                    officeRoot = officeTransform.gameObject;
                    EditorAssetUtility.SetObjectReference(roomView, "officeRoot", officeRoot);
                }
            }

            if (officeRoot == null)
            {
                Debug.LogWarning("[EveningApartmentSetupTool] OfficeRoot was not found under RoomEnvironmentView.");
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
                    slotGo.transform.localPosition = PixelToWorld(DeskSlotPixelPositions[i]);
                    renderer = slotGo.AddComponent<SpriteRenderer>();
                }
                else
                {
                    // Ensure valid desk placement if position was uninitialized (0,0,0)
                    if (renderer.transform.localPosition == Vector3.zero)
                    {
                        renderer.transform.localPosition = PixelToWorld(DeskSlotPixelPositions[i]);
                    }
                }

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

        private static ApartmentPresenter ResolveOrCreateRootApartmentObject(
            PanelSettings sharedPanelSettings,
            VisualTreeAsset apartmentViewAsset)
        {
            ApartmentPresenter existingPresenter = Object.FindFirstObjectByType<ApartmentPresenter>();
            GameObject apartmentObject = existingPresenter != null ? existingPresenter.gameObject : null;

            if (apartmentObject == null)
            {
                Scene activeScene = SceneManager.GetActiveScene();
                GameObject[] roots = activeScene.GetRootGameObjects();
                for (int i = 0; i < roots.Length; i++)
                {
                    if (roots[i].name == ApartmentObjectName)
                    {
                        apartmentObject = roots[i];
                        break;
                    }
                }
            }

            if (apartmentObject == null)
            {
                apartmentObject = new GameObject(ApartmentObjectName);
            }

            apartmentObject.name = ApartmentObjectName;
            apartmentObject.SetActive(true);

            // Keep as a top-level scene GameObject so Unity's UIDocument never sets m_ParentUI.
            if (apartmentObject.transform.parent != null)
            {
                apartmentObject.transform.SetParent(null, false);
            }

            DailyReportPresenter reportPresenter = Object.FindFirstObjectByType<DailyReportPresenter>();
            OfficeMonitorPresenter officePresenter = Object.FindFirstObjectByType<OfficeMonitorPresenter>();
            if (reportPresenter != null)
            {
                apartmentObject.transform.SetSiblingIndex(reportPresenter.transform.GetSiblingIndex() + 1);
            }
            else if (officePresenter != null)
            {
                apartmentObject.transform.SetSiblingIndex(officePresenter.transform.GetSiblingIndex() + 1);
            }

            UIDocument apartmentDocument = apartmentObject.GetComponent<UIDocument>();
            if (apartmentDocument == null)
            {
                apartmentDocument = apartmentObject.AddComponent<UIDocument>();
            }

            ConfigureRootUiDocument(apartmentDocument, sharedPanelSettings, apartmentViewAsset, ApartmentSortingOrder);

            ApartmentPresenter presenter = apartmentObject.GetComponent<ApartmentPresenter>();
            if (presenter == null)
            {
                presenter = apartmentObject.AddComponent<ApartmentPresenter>();
            }

            presenter.enabled = true;
            EditorAssetUtility.SetObjectReference(presenter, "uiDocument", apartmentDocument);

            return presenter;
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
    }
}
