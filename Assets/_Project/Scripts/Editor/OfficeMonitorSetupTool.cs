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
    /// Step 3 setup tool: non-destructively creates/updates the top-level OfficeMonitorUI object in MainGame.unity
    /// (sharing PanelSettings with UI without nesting UIDocuments) and links <see cref="OfficeMonitorPresenter"/>
    /// into <see cref="GameBootstrap"/> while preserving existing <see cref="PanelSettings"/> and <see cref="GameDatabaseSO"/>.
    /// </summary>
    public static class OfficeMonitorSetupTool
    {
        private const string MenuPath = "Tools/Game Market Simulator/3. Setup Office Monitor UI";
        private const string UiRootObjectName = "UI";
        private const string OfficeMonitorObjectName = "OfficeMonitorUI";
        private const float OfficeSortingOrder = 10f;
        private const float DebugSortingOrder = 100f;

        [MenuItem(MenuPath, false, 3)]
        public static void SetupOfficeMonitorUi()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog(
                    "Game Market Simulator",
                    "Exit Play Mode before running '3. Setup Office Monitor UI'.",
                    "OK");
                return;
            }

            EditorAssetUtility.EnsureFolders(EditorPaths.RequiredFolders);
            AssetDatabase.Refresh();

            string absoluteScenePath = EditorAssetUtility.ToAbsolutePath(EditorPaths.MainGameScene);
            if (!File.Exists(absoluteScenePath))
            {
                Debug.LogError(
                    $"[OfficeMonitorSetupTool] Scene '{EditorPaths.MainGameScene}' was not found. " +
                    "Run 'Tools/Game Market Simulator/1. Generate Placeholders & Setup Scene' first.");
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != EditorPaths.MainGameScene)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    Debug.LogWarning("[OfficeMonitorSetupTool] Scene open cancelled by user.");
                    return;
                }

                activeScene = EditorSceneManager.OpenScene(EditorPaths.MainGameScene, OpenSceneMode.Single);
            }

            var officeViewAsset = EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.OfficeViewUxml);
            var offerCardTemplate = EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.OfferCardTemplateUxml);
            var ownedGameCardTemplate = EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.OwnedGameCardTemplateUxml);
            var debugOverlayAsset = EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.DebugOverlayUxml);

            GameBootstrap bootstrap = Object.FindFirstObjectByType<GameBootstrap>();
            if (bootstrap == null)
            {
                Debug.LogError(
                    $"[OfficeMonitorSetupTool] GameBootstrap not found in '{EditorPaths.MainGameScene}'. " +
                    "Run 'Tools/Game Market Simulator/1. Generate Placeholders & Setup Scene' first.");
                return;
            }

            GameObject uiRootObject = ResolveUiRootObject();
            if (uiRootObject.transform.parent != null)
            {
                uiRootObject.transform.SetParent(null, false);
            }

            UIDocument debugDocument = uiRootObject.GetComponent<UIDocument>();
            if (debugDocument == null)
            {
                debugDocument = uiRootObject.AddComponent<UIDocument>();
            }

            // Preserve existing PanelSettings assigned on UI; only resolve fallback if missing.
            PanelSettings sharedPanelSettings = debugDocument.panelSettings;
            if (sharedPanelSettings == null)
            {
                sharedPanelSettings = SceneBootstrapper.ResolveOrCreatePanelSettings();
            }

            VisualTreeAsset debugSourceAsset = debugDocument.visualTreeAsset != null
                ? debugDocument.visualTreeAsset
                : debugOverlayAsset;
            ConfigureRootUiDocument(debugDocument, sharedPanelSettings, debugSourceAsset, DebugSortingOrder);

            DebugRoomTogglePresenter debugPresenter = uiRootObject.GetComponent<DebugRoomTogglePresenter>();
            if (debugPresenter == null)
            {
                debugPresenter = uiRootObject.AddComponent<DebugRoomTogglePresenter>();
            }

            EditorAssetUtility.SetObjectReference(debugPresenter, "uiDocument", debugDocument);

            // IMPORTANT: OfficeMonitorUI must be a scene-root GameObject (NOT a child of UI),
            // otherwise Unity's UIDocument auto-sets m_ParentUI to UI's UIDocument and mounts it
            // inside a 0-height child TemplateContainer instead of as a full-screen root UIDocument.
            OfficeMonitorPresenter officePresenter = ResolveOrCreateRootOfficeMonitorObject(
                uiRootObject.transform,
                sharedPanelSettings,
                officeViewAsset,
                offerCardTemplate,
                ownedGameCardTemplate);

            EditorAssetUtility.SetObjectReference(bootstrap, "officeMonitorPresenter", officePresenter);
            EditorAssetUtility.SetObjectReference(bootstrap, "debugRoomTogglePresenter", debugPresenter);

            if (bootstrap.GameDatabase == null)
            {
                var fallbackDatabase = AssetDatabase.LoadAssetAtPath<GameDatabaseSO>(EditorPaths.GameDatabase);
                if (fallbackDatabase != null)
                {
                    EditorAssetUtility.SetObjectReference(bootstrap, "gameDatabase", fallbackDatabase);
                }
            }

            var serializedBootstrap = new SerializedObject(bootstrap);
            if (serializedBootstrap.FindProperty("roomEnvironmentView")?.objectReferenceValue == null)
            {
                RoomEnvironmentView roomView = Object.FindFirstObjectByType<RoomEnvironmentView>();
                if (roomView != null)
                {
                    EditorAssetUtility.SetObjectReference(bootstrap, "roomEnvironmentView", roomView);
                }
            }

            EditorUtility.SetDirty(uiRootObject);
            EditorUtility.SetDirty(officePresenter.gameObject);
            EditorUtility.SetDirty(bootstrap);

            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log(
                $"[OfficeMonitorSetupTool] Office Monitor UI configured as independent root UIDocument in '{EditorPaths.MainGameScene}'. " +
                $"Preserved PanelSettings ('{sharedPanelSettings.name}') and GameDatabaseSO " +
                $"('{(bootstrap.GameDatabase != null ? bootstrap.GameDatabase.name : "null")}').");
        }

        private static GameObject ResolveUiRootObject()
        {
            DebugRoomTogglePresenter existingDebug = Object.FindFirstObjectByType<DebugRoomTogglePresenter>();
            if (existingDebug != null)
            {
                return existingDebug.gameObject;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            GameObject[] roots = activeScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == UiRootObjectName)
                {
                    return roots[i];
                }
            }

            return new GameObject(UiRootObjectName);
        }

        private static OfficeMonitorPresenter ResolveOrCreateRootOfficeMonitorObject(
            Transform debugUiTransform,
            PanelSettings sharedPanelSettings,
            VisualTreeAsset officeViewAsset,
            VisualTreeAsset offerCardTemplate,
            VisualTreeAsset ownedGameCardTemplate)
        {
            OfficeMonitorPresenter existingPresenter = Object.FindFirstObjectByType<OfficeMonitorPresenter>();
            GameObject officeObject = null;

            if (existingPresenter != null)
            {
                officeObject = existingPresenter.gameObject;
            }
            else
            {
                Transform nestedLegacyChild = debugUiTransform.Find(OfficeMonitorObjectName);
                if (nestedLegacyChild != null)
                {
                    officeObject = nestedLegacyChild.gameObject;
                }
                else
                {
                    Scene activeScene = SceneManager.GetActiveScene();
                    GameObject[] roots = activeScene.GetRootGameObjects();
                    for (int i = 0; i < roots.Length; i++)
                    {
                        if (roots[i].name == OfficeMonitorObjectName)
                        {
                            officeObject = roots[i];
                            break;
                        }
                    }
                }
            }

            if (officeObject == null)
            {
                officeObject = new GameObject(OfficeMonitorObjectName);
            }

            officeObject.name = OfficeMonitorObjectName;
            officeObject.SetActive(true);

            // Detach from any parent BEFORE configuring UIDocument so Unity clears m_ParentUI.
            if (officeObject.transform.parent != null)
            {
                officeObject.transform.SetParent(null, false);
            }

            officeObject.transform.SetSiblingIndex(debugUiTransform.GetSiblingIndex() + 1);

            UIDocument officeDocument = officeObject.GetComponent<UIDocument>();
            if (officeDocument == null)
            {
                officeDocument = officeObject.AddComponent<UIDocument>();
            }

            ConfigureRootUiDocument(officeDocument, sharedPanelSettings, officeViewAsset, OfficeSortingOrder);

            OfficeMonitorPresenter presenter = officeObject.GetComponent<OfficeMonitorPresenter>();
            if (presenter == null)
            {
                presenter = officeObject.AddComponent<OfficeMonitorPresenter>();
            }

            presenter.enabled = true;
            EditorAssetUtility.SetObjectReference(presenter, "uiDocument", officeDocument);
            EditorAssetUtility.SetObjectReference(presenter, "offerCardTemplate", offerCardTemplate);
            EditorAssetUtility.SetObjectReference(presenter, "ownedGameCardTemplate", ownedGameCardTemplate);

            return presenter;
        }

        private static void ConfigureRootUiDocument(
            UIDocument document,
            PanelSettings panelSettings,
            VisualTreeAsset visualTreeAsset,
            float sortingOrder)
        {
            // Toggle enabled around reassignment so Unity rebuilds the root visual tree cleanly in Edit Mode too.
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
