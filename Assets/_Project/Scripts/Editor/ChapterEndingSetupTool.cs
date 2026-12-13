using System.IO;
using GameMarketSim.Core;
using GameMarketSim.Data;
using GameMarketSim.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace GameMarketSim.Editor
{
    /// <summary>
    /// Step 6 setup tool: non-destructively adds/updates the root-level <c>ChapterEndUI</c> GameObject
    /// (<see cref="UIDocument"/> + <see cref="ChapterEndPresenter"/>) in <c>MainGame.unity</c> and wires it
    /// into <see cref="GameBootstrap"/> while strictly preserving <see cref="PanelSettings"/>,
    /// <see cref="GameDatabaseSO"/>, <c>OfficeMonitorUI</c>, <c>DailyReportUI</c>, and <c>ApartmentUI</c>.
    /// </summary>
    public static class ChapterEndingSetupTool
    {
        private const string MenuPath = "Tools/Game Market Simulator/6. Setup Chapter Ending UI";
        private const string ChapterEndObjectName = "ChapterEndUI";
        private const float ChapterEndSortingOrder = 50f;
        private const float DebugSortingOrder = 100f;

        [MenuItem(MenuPath, false, 6)]
        public static void SetupChapterEndingUi()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog(
                    "Game Market Simulator",
                    "Exit Play Mode before running '6. Setup Chapter Ending UI'.",
                    "OK");
                return;
            }

            EditorAssetUtility.EnsureFolders(EditorPaths.RequiredFolders);
            AssetDatabase.Refresh();

            string absoluteScenePath = EditorAssetUtility.ToAbsolutePath(EditorPaths.MainGameScene);
            if (!File.Exists(absoluteScenePath))
            {
                Debug.LogError(
                    $"[ChapterEndingSetupTool] Scene '{EditorPaths.MainGameScene}' was not found. " +
                    "Run 'Tools/Game Market Simulator/1. Generate Placeholders & Setup Scene' first.");
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != EditorPaths.MainGameScene)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    Debug.LogWarning("[ChapterEndingSetupTool] Scene open cancelled by user.");
                    return;
                }

                activeScene = EditorSceneManager.OpenScene(EditorPaths.MainGameScene, OpenSceneMode.Single);
            }

            var chapterEndViewAsset = EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.ChapterEndViewUxml);
            var debugOverlayAsset = EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.DebugOverlayUxml);

            GameBootstrap bootstrap = Object.FindFirstObjectByType<GameBootstrap>();
            if (bootstrap == null)
            {
                Debug.LogError(
                    $"[ChapterEndingSetupTool] GameBootstrap not found in '{EditorPaths.MainGameScene}'. " +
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

            ChapterEndPresenter chapterEndPresenter = ResolveOrCreateRootChapterEndObject(
                sharedPanelSettings,
                chapterEndViewAsset);

            EditorAssetUtility.SetObjectReference(bootstrap, "chapterEndPresenter", chapterEndPresenter);

            // Refresh DebugOverlay UXML on UI while strictly preserving its existing PanelSettings.
            DebugRoomTogglePresenter debugPresenter = Object.FindFirstObjectByType<DebugRoomTogglePresenter>();
            if (debugPresenter != null)
            {
                UIDocument debugDoc = debugPresenter.GetComponent<UIDocument>();
                if (debugDoc != null)
                {
                    PanelSettings debugPanel = debugDoc.panelSettings != null
                        ? debugDoc.panelSettings
                        : sharedPanelSettings;
                    ConfigureRootUiDocument(debugDoc, debugPanel, debugOverlayAsset, DebugSortingOrder);
                }
            }

            EditorUtility.SetDirty(chapterEndPresenter);
            EditorUtility.SetDirty(chapterEndPresenter.gameObject);
            EditorUtility.SetDirty(bootstrap);

            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log(
                $"[ChapterEndingSetupTool] ChapterEndUI configured in '{EditorPaths.MainGameScene}' (sortingOrder={ChapterEndSortingOrder}). " +
                $"Preserved PanelSettings ('{sharedPanelSettings.name}'), OfficeMonitorUI, DailyReportUI, ApartmentUI, and GameDatabaseSO " +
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

            ApartmentPresenter apartmentPresenter = Object.FindFirstObjectByType<ApartmentPresenter>();
            if (apartmentPresenter != null)
            {
                UIDocument apartmentDoc = apartmentPresenter.GetComponent<UIDocument>();
                if (apartmentDoc != null && apartmentDoc.panelSettings != null)
                {
                    return apartmentDoc.panelSettings;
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

        private static ChapterEndPresenter ResolveOrCreateRootChapterEndObject(
            PanelSettings sharedPanelSettings,
            VisualTreeAsset chapterEndViewAsset)
        {
            ChapterEndPresenter existingPresenter = Object.FindFirstObjectByType<ChapterEndPresenter>();
            GameObject chapterEndObject = existingPresenter != null ? existingPresenter.gameObject : null;

            if (chapterEndObject == null)
            {
                Scene activeScene = SceneManager.GetActiveScene();
                GameObject[] roots = activeScene.GetRootGameObjects();
                for (int i = 0; i < roots.Length; i++)
                {
                    if (roots[i].name == ChapterEndObjectName)
                    {
                        chapterEndObject = roots[i];
                        break;
                    }
                }
            }

            if (chapterEndObject == null)
            {
                chapterEndObject = new GameObject(ChapterEndObjectName);
            }

            chapterEndObject.name = ChapterEndObjectName;
            chapterEndObject.SetActive(true);

            // Keep as a top-level scene GameObject so Unity's UIDocument never sets m_ParentUI.
            if (chapterEndObject.transform.parent != null)
            {
                chapterEndObject.transform.SetParent(null, false);
            }

            ApartmentPresenter apartmentPresenter = Object.FindFirstObjectByType<ApartmentPresenter>();
            DailyReportPresenter reportPresenter = Object.FindFirstObjectByType<DailyReportPresenter>();
            OfficeMonitorPresenter officePresenter = Object.FindFirstObjectByType<OfficeMonitorPresenter>();

            if (apartmentPresenter != null)
            {
                chapterEndObject.transform.SetSiblingIndex(apartmentPresenter.transform.GetSiblingIndex() + 1);
            }
            else if (reportPresenter != null)
            {
                chapterEndObject.transform.SetSiblingIndex(reportPresenter.transform.GetSiblingIndex() + 1);
            }
            else if (officePresenter != null)
            {
                chapterEndObject.transform.SetSiblingIndex(officePresenter.transform.GetSiblingIndex() + 1);
            }

            UIDocument chapterEndDocument = chapterEndObject.GetComponent<UIDocument>();
            if (chapterEndDocument == null)
            {
                chapterEndDocument = chapterEndObject.AddComponent<UIDocument>();
            }

            ConfigureRootUiDocument(
                chapterEndDocument,
                sharedPanelSettings,
                chapterEndViewAsset,
                ChapterEndSortingOrder);

            ChapterEndPresenter presenter = chapterEndObject.GetComponent<ChapterEndPresenter>();
            if (presenter == null)
            {
                presenter = chapterEndObject.AddComponent<ChapterEndPresenter>();
            }

            presenter.enabled = true;
            EditorAssetUtility.SetObjectReference(presenter, "uiDocument", chapterEndDocument);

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
    }
}
