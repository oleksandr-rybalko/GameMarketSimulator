using System.Collections.Generic;
using System.Linq;
using GameMarketSim.Core;
using GameMarketSim.Data;
using GameMarketSim.UI;
using GameMarketSim.World2D;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace GameMarketSim.Editor
{
    /// <summary>
    /// Step 1 setup tool: generates placeholder art, PanelSettings and (re)builds MainGame.unity
    /// with a 2D orthographic camera, Office/Apartment roots, UIDocument and GameBootstrap - fully wired.
    /// Preserves any existing PanelSettings assigned to UI and re-links GameDatabaseSO if already generated.
    /// </summary>
    public static class SceneBootstrapper
    {
        private const string MenuPath = "Tools/Game Market Simulator/1. Generate Placeholders & Setup Scene";

        // 1920x1080 at 100 PPU => half height of 5.4 world units.
        private const float CameraOrthographicSize = 5.4f;
        private const int BackgroundSortingOrder = 0;
        private const int DecorationSortingOrder = 10;

        // Desk decoration slot positions in background pixel space (bottom-left origin, bottom-center pivot).
        private static readonly Vector2[] DeskSlotPixelPositions =
        {
            new Vector2(110f, 192f),
            new Vector2(1695f, 192f),
            new Vector2(1835f, 192f),
            new Vector2(238f, 180f),
            new Vector2(1460f, 168f)
        };

        [MenuItem(MenuPath, false, 1)]
        public static void GeneratePlaceholdersAndSetupScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Game Market Simulator", "Exit Play Mode before running the setup tool.", "OK");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            EditorAssetUtility.EnsureFolders(EditorPaths.RequiredFolders);
            PlaceholderArtGenerator.GenerateAll();

            PanelSettings panelSettings = ResolveOrCreatePanelSettings();
            var debugOverlay = EditorAssetUtility.LoadRequiredAsset<VisualTreeAsset>(EditorPaths.DebugOverlayUxml);
            var officeSprite = EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.BgOffice);
            var apartmentSprite = EditorAssetUtility.LoadRequiredAsset<Sprite>(EditorPaths.BgApartment);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateCamera();
            CreateGlobalLight();
            RoomEnvironmentView roomView = CreateWorld(officeSprite, apartmentSprite);
            DebugRoomTogglePresenter debugPresenter = CreateUi(panelSettings, debugOverlay);
            CreateBootstrap(roomView, debugPresenter);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, EditorPaths.MainGameScene))
            {
                Debug.LogError($"[SceneBootstrapper] Failed to save scene to {EditorPaths.MainGameScene}.");
                return;
            }

            RegisterSceneInBuildSettings(EditorPaths.MainGameScene);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[SceneBootstrapper] MainGame scene is ready. Set the Game view to 16:9 (or 1920x1080) and press Play.");
        }

        // ------------------------------------------------------------------ assets

        internal static PanelSettings ResolveOrCreatePanelSettings()
        {
            // Keep any PanelSettings already assigned on the scene's UIDocument so user wiring is never reset.
            UIDocument existingDocument = Object.FindFirstObjectByType<UIDocument>();
            if (existingDocument != null && existingDocument.panelSettings != null)
            {
                return existingDocument.panelSettings;
            }

            var panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(EditorPaths.GamePanelSettings);
            if (panelSettings != null)
            {
                if (panelSettings.themeStyleSheet == null)
                {
                    var fallbackTheme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(EditorPaths.RuntimeTheme);
                    if (fallbackTheme != null)
                    {
                        panelSettings.themeStyleSheet = fallbackTheme;
                        EditorUtility.SetDirty(panelSettings);
                        AssetDatabase.SaveAssets();
                    }
                }

                return panelSettings;
            }

            var theme = EditorAssetUtility.LoadRequiredAsset<ThemeStyleSheet>(EditorPaths.RuntimeTheme);
            panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            AssetDatabase.CreateAsset(panelSettings, EditorPaths.GamePanelSettings);

            panelSettings.themeStyleSheet = theme;
            panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panelSettings.referenceResolution = new Vector2Int(1920, 1080);
            panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panelSettings.match = 0.5f;
            panelSettings.sortingOrder = 0;
            panelSettings.clearColor = false;

            EditorUtility.SetDirty(panelSettings);
            AssetDatabase.SaveAssets();
            return panelSettings;
        }

        // ------------------------------------------------------------------ scene objects

        private static void CreateCamera()
        {
            var cameraObject = new GameObject("Main Camera")
            {
                tag = "MainCamera"
            };
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);

            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = CameraOrthographicSize;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 100f;

            cameraObject.AddComponent<UniversalAdditionalCameraData>();
            cameraObject.AddComponent<AudioListener>();
        }

        private static void CreateGlobalLight()
        {
            var lightObject = new GameObject("Global Light 2D");
            var light = lightObject.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.color = Color.white;
            light.intensity = 1f;
            light.targetSortingLayers = SortingLayer.layers.Select(layer => layer.id).ToArray();
        }

        private static RoomEnvironmentView CreateWorld(Sprite officeSprite, Sprite apartmentSprite)
        {
            var worldRoot = new GameObject("World2D");
            var roomView = worldRoot.AddComponent<RoomEnvironmentView>();

            GameObject officeRoot = CreateChild("OfficeRoot", worldRoot.transform);
            CreateSprite("Background", officeRoot.transform, Vector3.zero, officeSprite, BackgroundSortingOrder);

            GameObject slotsRoot = CreateChild("DeskDecorationSlots", officeRoot.transform);
            var slots = new List<Object>();
            for (int i = 0; i < DeskSlotPixelPositions.Length; i++)
            {
                Vector3 position = PixelToWorld(DeskSlotPixelPositions[i]);
                SpriteRenderer slot = CreateSprite($"DeskDecorationSlot_{i}", slotsRoot.transform, position, null,
                    DecorationSortingOrder);
                slots.Add(slot);
            }

            GameObject apartmentRoot = CreateChild("ApartmentRoot", worldRoot.transform);
            CreateSprite("Background", apartmentRoot.transform, Vector3.zero, apartmentSprite, BackgroundSortingOrder);
            apartmentRoot.SetActive(false);

            EditorAssetUtility.SetObjectReference(roomView, "officeRoot", officeRoot);
            EditorAssetUtility.SetObjectReference(roomView, "apartmentRoot", apartmentRoot);
            EditorAssetUtility.SetObjectReferenceArray(roomView, "deskDecorationSlots", slots.ToArray());
            return roomView;
        }

        private static DebugRoomTogglePresenter CreateUi(PanelSettings panelSettings, VisualTreeAsset debugOverlay)
        {
            var uiObject = new GameObject("UI");
            var document = uiObject.AddComponent<UIDocument>();
            document.panelSettings = panelSettings;
            document.visualTreeAsset = debugOverlay;

            // Explicitly serialize m_PanelSettings and sourceAsset so Unity never drops them on scene save.
            EditorAssetUtility.SetObjectReference(document, "m_PanelSettings", panelSettings);
            EditorAssetUtility.SetObjectReference(document, "sourceAsset", debugOverlay);

            var presenter = uiObject.AddComponent<DebugRoomTogglePresenter>();
            EditorAssetUtility.SetObjectReference(presenter, "uiDocument", document);
            return presenter;
        }

        private static void CreateBootstrap(RoomEnvironmentView roomView, DebugRoomTogglePresenter debugPresenter)
        {
            var bootstrapObject = new GameObject("GameBootstrap");
            var bootstrap = bootstrapObject.AddComponent<GameBootstrap>();
            EditorAssetUtility.SetObjectReference(bootstrap, "roomEnvironmentView", roomView);
            EditorAssetUtility.SetObjectReference(bootstrap, "debugRoomTogglePresenter", debugPresenter);

            var existingDatabase = AssetDatabase.LoadAssetAtPath<GameDatabaseSO>(EditorPaths.GameDatabase);
            if (existingDatabase != null)
            {
                EditorAssetUtility.SetObjectReference(bootstrap, "gameDatabase", existingDatabase);
            }
        }

        // ------------------------------------------------------------------ helpers

        private static GameObject CreateChild(string name, Transform parent)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child;
        }

        private static SpriteRenderer CreateSprite(string name, Transform parent, Vector3 localPosition, Sprite sprite,
            int sortingOrder)
        {
            GameObject spriteObject = CreateChild(name, parent);
            spriteObject.transform.localPosition = localPosition;
            var renderer = spriteObject.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = sortingOrder;
            return renderer;
        }

        private static Vector3 PixelToWorld(Vector2 pixel)
        {
            float ppu = PlaceholderArtGenerator.PixelsPerUnit;
            return new Vector3(
                (pixel.x - PlaceholderArtGenerator.BackgroundWidth * 0.5f) / ppu,
                (pixel.y - PlaceholderArtGenerator.BackgroundHeight * 0.5f) / ppu,
                0f);
        }

        private static void RegisterSceneInBuildSettings(string scenePath)
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes
                .Where(existing => existing.path != scenePath)
                .ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
