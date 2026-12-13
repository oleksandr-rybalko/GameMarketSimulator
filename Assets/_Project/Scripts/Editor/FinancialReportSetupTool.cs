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
    /// Step 4 setup tool: non-destructively adds/updates the root-level <c>DailyReportUI</c> GameObject in
    /// <c>MainGame.unity</c> and links <see cref="DailyReportPresenter"/> into <see cref="GameBootstrap"/>
    /// while strictly preserving existing <see cref="PanelSettings"/>, <see cref="GameDatabaseSO"/>, and <c>OfficeMonitorUI</c>.
    /// </summary>
    public static class FinancialReportSetupTool
    {
        private const string MenuPath = "Tools/Game Market Simulator/4. Setup Financial Report UI";
        private const string DailyReportObjectName = "DailyReportUI";
        private const float DailyReportSortingOrder = 30f;

        [MenuItem(MenuPath, false, 4)]
        public static void SetupFinancialReportUi()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog(
                    "Game Market Simulator",
                    "Exit Play Mode before running '4. Setup Financial Report UI'.",
                    "OK");
                return;
            }

            EditorAssetUtility.EnsureFolders(EditorPaths.RequiredFolders);
            AssetDatabase.Refresh();

            string absoluteScenePath = EditorAssetUtility.ToAbsolutePath(EditorPaths.MainGameScene);
            if (!File.Exists(absoluteScenePath))
            {
                Debug.LogError(
                    $"[FinancialReportSetupTool] Scene '{EditorPaths.MainGameScene}' was not found. " +
                    "Run 'Tools/Game Market Simulator/1. Generate Placeholders & Setup Scene' first.");
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != EditorPaths.MainGameScene)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    Debug.LogWarning("[FinancialReportSetupTool] Scene open cancelled by user.");
                    return;
                }

                activeScene = EditorSceneManager.OpenScene(EditorPaths.MainGameScene, OpenSceneMode.Single);
            }

            var reportViewAsset = EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.DailyReportViewUxml);
            var reportRowTemplate = EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.DailyReportGameRowTemplateUxml);

            GameBootstrap bootstrap = Object.FindFirstObjectByType<GameBootstrap>();
            if (bootstrap == null)
            {
                Debug.LogError(
                    $"[FinancialReportSetupTool] GameBootstrap not found in '{EditorPaths.MainGameScene}'. " +
                    "Run 'Tools/Game Market Simulator/1. Generate Placeholders & Setup Scene' first.");
                return;
            }

            PanelSettings sharedPanelSettings = ResolveExistingPanelSettings();
            EnsureMilestoneDemandMultipliers(bootstrap.GameDatabase);

            DailyReportPresenter reportPresenter = ResolveOrCreateRootDailyReportObject(
                sharedPanelSettings,
                reportViewAsset,
                reportRowTemplate);

            EditorAssetUtility.SetObjectReference(bootstrap, "dailyReportPresenter", reportPresenter);

            EditorUtility.SetDirty(reportPresenter.gameObject);
            EditorUtility.SetDirty(bootstrap);

            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log(
                $"[FinancialReportSetupTool] DailyReportUI configured in '{EditorPaths.MainGameScene}' (sortingOrder={DailyReportSortingOrder}). " +
                $"Preserved PanelSettings ('{sharedPanelSettings.name}'), OfficeMonitorUI, and GameDatabaseSO " +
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

        private static DailyReportPresenter ResolveOrCreateRootDailyReportObject(
            PanelSettings sharedPanelSettings,
            VisualTreeAsset reportViewAsset,
            VisualTreeAsset reportRowTemplate)
        {
            DailyReportPresenter existingPresenter = Object.FindFirstObjectByType<DailyReportPresenter>();
            GameObject reportObject = existingPresenter != null ? existingPresenter.gameObject : null;

            if (reportObject == null)
            {
                Scene activeScene = SceneManager.GetActiveScene();
                GameObject[] roots = activeScene.GetRootGameObjects();
                for (int i = 0; i < roots.Length; i++)
                {
                    if (roots[i].name == DailyReportObjectName)
                    {
                        reportObject = roots[i];
                        break;
                    }
                }
            }

            if (reportObject == null)
            {
                reportObject = new GameObject(DailyReportObjectName);
            }

            reportObject.name = DailyReportObjectName;
            reportObject.SetActive(true);

            // Keep as a top-level scene GameObject so Unity's UIDocument never sets m_ParentUI.
            if (reportObject.transform.parent != null)
            {
                reportObject.transform.SetParent(null, false);
            }

            OfficeMonitorPresenter officePresenter = Object.FindFirstObjectByType<OfficeMonitorPresenter>();
            if (officePresenter != null)
            {
                reportObject.transform.SetSiblingIndex(officePresenter.transform.GetSiblingIndex() + 1);
            }

            UIDocument reportDocument = reportObject.GetComponent<UIDocument>();
            if (reportDocument == null)
            {
                reportDocument = reportObject.AddComponent<UIDocument>();
            }

            ConfigureRootUiDocument(reportDocument, sharedPanelSettings, reportViewAsset, DailyReportSortingOrder);

            DailyReportPresenter presenter = reportObject.GetComponent<DailyReportPresenter>();
            if (presenter == null)
            {
                presenter = reportObject.AddComponent<DailyReportPresenter>();
            }

            presenter.enabled = true;
            EditorAssetUtility.SetObjectReference(presenter, "uiDocument", reportDocument);
            EditorAssetUtility.SetObjectReference(presenter, "gameRowTemplate", reportRowTemplate);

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

        private static void EnsureMilestoneDemandMultipliers(GameDatabaseSO database)
        {
            if (database == null || database.Milestones == null)
            {
                return;
            }

            for (int i = 0; i < database.Milestones.Count; i++)
            {
                MilestoneSO milestone = database.Milestones[i];
                if (milestone == null)
                {
                    continue;
                }

                float targetMultiplier = milestone.Index == 2 ? 0.75f : 1.0f;
                var so = new SerializedObject(milestone);
                SerializedProperty multProp = so.FindProperty("demandMultiplier");
                if (multProp != null && Mathf.Abs(multProp.floatValue - targetMultiplier) > 0.001f)
                {
                    multProp.floatValue = targetMultiplier;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(milestone);
                }
            }
        }
    }
}
