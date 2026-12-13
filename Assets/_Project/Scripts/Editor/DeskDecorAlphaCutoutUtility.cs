using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GameMarketSim.Editor
{
    /// <summary>
    /// Step 9A / 9B art import &amp; 4-corner flood-fill alpha cutout utility:
    /// 1) Configures all textures in <c>Assets/_Project/Art/GeneratedPlaceholders</c> as <c>Sprite (2D and UI)</c>
    ///    with <c>Generate Mip Maps = false</c>, <c>Max Size = 2048</c>, <c>Compression = High Quality</c>,
    ///    <c>alphaIsTransparency = true</c> (and <c>Filter Mode = Point</c> on <c>cover_kocia_kawiarnia.png</c>),
    /// 2) Repairs stale Unity 6 <c>m_SpriteSheet.m_Sprites[0].m_Rect</c> entries so full-resolution art is never cropped,
    /// 3) Removes solid black or white backgrounds on all 5 desk decoration PNGs via 4-corner BFS flood-fill
    ///    by corner pixel color (<c>tolerance ~ 0.22</c>) + soft edge feathering &amp; fringe cleanup.
    /// </summary>
    public static class DeskDecorAlphaCutoutUtility
    {
        public const float DefaultCornerFloodTolerance = 0.22f;
        private const float CameraWorldHeight = 10.8f; // Main Camera orthographicSize = 5.4 -> 10.8 world units tall
        private const int TargetMaxTextureSize = 2048;

        // Calibrated world heights so all 5 desk items look natural and never overlap each other or the monitor bezel.
        private static readonly (string Path, float TargetWorldHeight)[] DecorSpecs =
        {
            (EditorPaths.DecorCactus, 1.25f),
            (EditorPaths.DecorMug, 1.24f),
            (EditorPaths.DecorFigurine, 1.28f),
            (EditorPaths.DecorJessicaMug, 1.04f),
            (EditorPaths.DecorMotorcycle, 1.12f)
        };

        private static readonly string[] FullscreenBackgroundPaths =
        {
            EditorPaths.BgOffice,
            EditorPaths.BgApartment,
            EditorPaths.BgTransitionMorning,
            EditorPaths.BgTransitionEvening,
            EditorPaths.BgEveningCoffee,
            EditorPaths.BgEveningWork,
            EditorPaths.BgEveningRest
        };

        private static readonly string[] UiSpritePaths =
        {
            EditorPaths.AvatarDorota,
            EditorPaths.AvatarJessica,
            EditorPaths.AvatarMarek,
            EditorPaths.PhotoPianka,
            EditorPaths.CoverKociaKawiarnia,
            EditorPaths.CoverSzeptyPuszczy,
            EditorPaths.CoverKryptaZaru,
            EditorPaths.CoverGildiaAlchemikow,
            EditorPaths.CoverStacjaOrbita,
            EditorPaths.CoverZelazneTory,
            EditorPaths.CoverTurboDrift,
            EditorPaths.CoverNeonowiKurierzy
        };

        [MenuItem("Tools/Game Market Simulator/Cutout Desk Decor Backgrounds", false, 90)]
        public static void ForceCutoutDeskDecorMenu()
        {
            ProcessAllStep9BArtAssets(forceRecutDecor: true);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        public static void ProcessAllStep9AArtAssets(bool forceRecutDecor = false)
        {
            ProcessAllStep9BArtAssets(forceRecutDecor);
        }

        public static void ProcessAllStep9BArtAssets(bool forceRecutDecor = false)
        {
            RepairTruncatedPngExtensions();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 1. Configure fullscreen 2D/UI background sprites (Max Size 2048, MipMaps off, HQ compression, exact 10.8 world units height)
            for (int i = 0; i < FullscreenBackgroundPaths.Length; i++)
            {
                string path = FullscreenBackgroundPaths[i];
                if (!File.Exists(EditorAssetUtility.ToAbsolutePath(path)))
                {
                    Debug.LogWarning($"[DeskDecorAlphaCutoutUtility] Missing background file: {path}");
                    continue;
                }

                ReadPngDimensions(path, out int srcW, out int srcH);
                float initialPpu = srcH > 0 ? srcH / CameraWorldHeight : 100f;

                ConfigureSpriteImporter(
                    path,
                    sourceWidth: srcW,
                    sourceHeight: srcH,
                    pixelsPerUnit: initialPpu,
                    maxTextureSize: TargetMaxTextureSize,
                    alignment: SpriteAlignment.Center,
                    customPivot: new Vector2(0.5f, 0.5f),
                    filterMode: FilterMode.Bilinear);

                CalibrateImportedSpriteWorldHeight(path, CameraWorldHeight, srcW, srcH, SpriteAlignment.Center, new Vector2(0.5f, 0.5f));
            }

            // 2. Configure avatars, photos, and all 8 game cover sprites as Sprite (2D and UI)
            for (int i = 0; i < UiSpritePaths.Length; i++)
            {
                string path = UiSpritePaths[i];
                if (!File.Exists(EditorAssetUtility.ToAbsolutePath(path)))
                {
                    Debug.LogWarning($"[DeskDecorAlphaCutoutUtility] Missing UI sprite file: {path}");
                    continue;
                }

                ReadPngDimensions(path, out int srcW, out int srcH);
                FilterMode filter = string.Equals(path, EditorPaths.CoverKociaKawiarnia, StringComparison.OrdinalIgnoreCase)
                    ? FilterMode.Point
                    : FilterMode.Bilinear;

                ConfigureSpriteImporter(
                    path,
                    sourceWidth: srcW,
                    sourceHeight: srcH,
                    pixelsPerUnit: 100f,
                    maxTextureSize: TargetMaxTextureSize,
                    alignment: SpriteAlignment.Center,
                    customPivot: new Vector2(0.5f, 0.5f),
                    filterMode: filter);
            }

            // 3. Ensure any additional .png inside GeneratedPlaceholders also obeys Max Size 2048, MipMaps Off, HQ Compression
            string absFolder = EditorAssetUtility.ToAbsolutePath(EditorPaths.GeneratedPlaceholders);
            if (Directory.Exists(absFolder))
            {
                string[] allPngs = Directory.GetFiles(absFolder, "*.png", SearchOption.TopDirectoryOnly);
                for (int i = 0; i < allPngs.Length; i++)
                {
                    string fileName = Path.GetFileName(allPngs[i]);
                    string assetPath = $"{EditorPaths.GeneratedPlaceholders}/{fileName}";
                    if (IsDecorPath(assetPath) || IsInArray(FullscreenBackgroundPaths, assetPath) || IsInArray(UiSpritePaths, assetPath))
                    {
                        continue;
                    }

                    ReadPngDimensions(assetPath, out int srcW, out int srcH);
                    ConfigureSpriteImporter(
                        assetPath,
                        sourceWidth: srcW,
                        sourceHeight: srcH,
                        pixelsPerUnit: 100f,
                        maxTextureSize: TargetMaxTextureSize,
                        alignment: SpriteAlignment.Center,
                        customPivot: new Vector2(0.5f, 0.5f),
                        filterMode: FilterMode.Bilinear);
                }
            }

            // 4. Flood-fill background removal from all 4 corners (tolerance ~ 0.22) on all 5 desk decor PNGs
            for (int i = 0; i < DecorSpecs.Length; i++)
            {
                (string path, float targetWorldHeight) = DecorSpecs[i];
                CutoutAndConfigureDecorSprite(path, targetWorldHeight, forceRecutDecor);
            }
        }

        private static void RepairTruncatedPngExtensions()
        {
            string absFolder = EditorAssetUtility.ToAbsolutePath(EditorPaths.GeneratedPlaceholders);
            if (!Directory.Exists(absFolder))
            {
                return;
            }

            string[] truncatedFiles = Directory.GetFiles(absFolder, "*.pn", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < truncatedFiles.Length; i++)
            {
                string oldPath = truncatedFiles[i];
                if (!string.Equals(Path.GetExtension(oldPath), ".pn", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string fixedPath = oldPath + "g";
                string oldMeta = oldPath + ".meta";

                if (!File.Exists(fixedPath))
                {
                    File.Move(oldPath, fixedPath);
                    Debug.Log($"[DeskDecorAlphaCutoutUtility] Renamed '{Path.GetFileName(oldPath)}' -> '{Path.GetFileName(fixedPath)}'.");
                }

                if (File.Exists(oldMeta))
                {
                    File.Delete(oldMeta);
                }
            }
        }

        private static void ReadPngDimensions(string assetPath, out int width, out int height)
        {
            width = 0;
            height = 0;
            string absPath = EditorAssetUtility.ToAbsolutePath(assetPath);
            if (!File.Exists(absPath))
            {
                return;
            }

            byte[] bytes = File.ReadAllBytes(absPath);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (tex.LoadImage(bytes, markNonReadable: false))
                {
                    width = tex.width;
                    height = tex.height;
                }
            }
            finally
            {
                Object.DestroyImmediate(tex);
            }
        }

        private static void CalibrateImportedSpriteWorldHeight(
            string assetPath,
            float desiredWorldHeight,
            int sourceWidth,
            int sourceHeight,
            SpriteAlignment alignment,
            Vector2 customPivot)
        {
            Sprite imported = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (imported == null || imported.bounds.size.y <= 0.01f)
            {
                return;
            }

            float currentWorldHeight = imported.bounds.size.y;
            if (Mathf.Abs(currentWorldHeight - desiredWorldHeight) <= 0.02f)
            {
                return;
            }

            if (AssetImporter.GetAtPath(assetPath) is TextureImporter importer)
            {
                float calibratedPpu = importer.spritePixelsPerUnit * (currentWorldHeight / desiredWorldHeight);
                ConfigureSpriteImporter(
                    assetPath,
                    sourceWidth,
                    sourceHeight,
                    calibratedPpu,
                    TargetMaxTextureSize,
                    alignment,
                    customPivot,
                    importer.filterMode);
            }
        }

        private static void CutoutAndConfigureDecorSprite(string assetPath, float targetWorldHeight, bool forceRecut)
        {
            string absPath = EditorAssetUtility.ToAbsolutePath(assetPath);
            if (!File.Exists(absPath))
            {
                Debug.LogWarning($"[DeskDecorAlphaCutoutUtility] Missing decor file: {assetPath}");
                return;
            }

            byte[] rawBytes = File.ReadAllBytes(absPath);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            int width = 0;
            int height = 0;
            float opaqueHeightRatio = 0.7f;
            Vector2 customPivot = new Vector2(0.5f, 0f);
            float computedPpu = 1000f;
            bool modifiedPixels = false;

            try
            {
                if (!tex.LoadImage(rawBytes, markNonReadable: false))
                {
                    Debug.LogError($"[DeskDecorAlphaCutoutUtility] Failed to decode image '{assetPath}'.");
                    return;
                }

                width = tex.width;
                height = tex.height;
                Color32[] pixels = tex.GetPixels32();

                bool hasOpaqueCorner = HasAnyOpaqueCorner(pixels, width, height);
                if (hasOpaqueCorner || forceRecut)
                {
                    Color32[] processed = FloodFillRemoveCornersAndCleanFringe(
                        pixels,
                        width,
                        height,
                        DefaultCornerFloodTolerance,
                        out bool changedAnyPixel);

                    if (changedAnyPixel || hasOpaqueCorner)
                    {
                        tex.SetPixels32(processed);
                        tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);

                        byte[] pngBytes = tex.EncodeToPNG();
                        File.WriteAllBytes(absPath, pngBytes);
                        pixels = processed;
                        modifiedPixels = true;
                    }
                }

                ComputeOpaqueBounds(pixels, width, height, out int minX, out int maxX, out int minY, out int maxY);
                int opaqueHeight = Mathf.Max(32, maxY - minY + 1);
                opaqueHeightRatio = (float)opaqueHeight / Mathf.Max(1, height);
                float centerX = (minX + maxX + 1) * 0.5f / Mathf.Max(1, width);
                float bottomY = (float)minY / Mathf.Max(1, height);

                customPivot = new Vector2(Mathf.Clamp01(centerX), Mathf.Clamp01(bottomY));
                computedPpu = Mathf.Max(64f, opaqueHeight / Mathf.Max(0.4f, targetWorldHeight));
            }
            finally
            {
                Object.DestroyImmediate(tex);
            }

            if (modifiedPixels)
            {
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            }

            ConfigureSpriteImporter(
                assetPath,
                sourceWidth: width,
                sourceHeight: height,
                pixelsPerUnit: computedPpu,
                maxTextureSize: TargetMaxTextureSize,
                alignment: SpriteAlignment.Custom,
                customPivot: customPivot,
                filterMode: FilterMode.Bilinear);

            // Verify actual imported world height so opaque object height matches targetWorldHeight regardless of MaxSize scaling
            float desiredFullRectWorldHeight = targetWorldHeight / Mathf.Max(0.15f, opaqueHeightRatio);
            CalibrateImportedSpriteWorldHeight(
                assetPath,
                desiredFullRectWorldHeight,
                width,
                height,
                SpriteAlignment.Custom,
                customPivot);

            Debug.Log(
                $"[DeskDecorAlphaCutoutUtility] Configured decor '{Path.GetFileName(assetPath)}' | " +
                $"CutoutUpdated={modifiedPixels} | BottomPivot=({customPivot.x:F3}, {customPivot.y:F3}).");
        }

        private static bool HasAnyOpaqueCorner(Color32[] pixels, int w, int h)
        {
            if (pixels == null || pixels.Length < w * h || w < 4 || h < 4)
            {
                return false;
            }

            return pixels[0].a > 10 ||
                   pixels[w - 1].a > 10 ||
                   pixels[(h - 1) * w].a > 10 ||
                   pixels[h * w - 1].a > 10;
        }

        /// <summary>
        /// Flood-fills background starting from all 4 corners using each opaque corner's pixel color
        /// with <paramref name="tolerance"/> (~0.22 in normalized RGB space), guaranteeing both black and white
        /// background squares disappear cleanly, and removes residual 1px bright white halo fringes on cutouts.
        /// </summary>
        private static Color32[] FloodFillRemoveCornersAndCleanFringe(
            Color32[] src,
            int w,
            int h,
            float tolerance,
            out bool changedAnyPixel)
        {
            int total = w * h;
            changedAnyPixel = false;

            var isBg = new bool[total];
            var seedCornerColors = new List<Color32>(4);

            int[] cornerIndices =
            {
                0,
                w - 1,
                (h - 1) * w,
                h * w - 1
            };

            for (int i = 0; i < cornerIndices.Length; i++)
            {
                Color32 cc = src[cornerIndices[i]];
                if (cc.a > 10)
                {
                    bool duplicate = false;
                    for (int k = 0; k < seedCornerColors.Count; k++)
                    {
                        if (NormalizedRgbDistance(cc, seedCornerColors[k]) < 0.03f)
                        {
                            duplicate = true;
                            break;
                        }
                    }

                    if (!duplicate)
                    {
                        seedCornerColors.Add(cc);
                    }
                }
            }

            var queue = new int[total];
            int qHead = 0;
            int qTail = 0;

            // Mark already-transparent pixels as background
            for (int i = 0; i < total; i++)
            {
                if (src[i].a <= 10)
                {
                    isBg[i] = true;
                }
            }

            // If any of the 4 corners was opaque (black, white, or solid color), run 4-corner BFS flood-fill
            if (seedCornerColors.Count > 0)
            {
                float tolRms = Mathf.Clamp(tolerance, 0.05f, 0.45f);
                const float maxNeighborStep = 0.085f;

                bool MatchesAnyCornerColor(Color32 c, float maxDist)
                {
                    for (int k = 0; k < seedCornerColors.Count; k++)
                    {
                        if (NormalizedRgbDistance(c, seedCornerColors[k]) <= maxDist)
                        {
                            return true;
                        }
                    }

                    return false;
                }

                void TrySeedPixel(int idx)
                {
                    if (isBg[idx])
                    {
                        return;
                    }

                    if (MatchesAnyCornerColor(src[idx], tolRms))
                    {
                        isBg[idx] = true;
                        queue[qTail++] = idx;
                    }
                }

                // Seed all 4 corners explicitly + matching border pixels
                for (int i = 0; i < cornerIndices.Length; i++)
                {
                    TrySeedPixel(cornerIndices[i]);
                }

                for (int x = 0; x < w; x++)
                {
                    TrySeedPixel(x);
                    TrySeedPixel((h - 1) * w + x);
                }

                for (int y = 0; y < h; y++)
                {
                    TrySeedPixel(y * w);
                    TrySeedPixel(y * w + (w - 1));
                }

                while (qHead < qTail)
                {
                    int cur = queue[qHead++];
                    int cx = cur % w;
                    int cy = cur / w;
                    Color32 curColor = src[cur];

                    if (cx > 0) TryVisit(cur - 1, curColor);
                    if (cx + 1 < w) TryVisit(cur + 1, curColor);
                    if (cy > 0) TryVisit(cur - w, curColor);
                    if (cy + 1 < h) TryVisit(cur + w, curColor);
                }

                void TryVisit(int nIdx, Color32 fromColor)
                {
                    if (isBg[nIdx])
                    {
                        return;
                    }

                    Color32 nc = src[nIdx];
                    if (MatchesAnyCornerColor(nc, tolRms * 0.45f))
                    {
                        isBg[nIdx] = true;
                        queue[qTail++] = nIdx;
                        return;
                    }

                    if (MatchesAnyCornerColor(nc, tolRms) &&
                        NormalizedRgbDistance(nc, fromColor) <= maxNeighborStep)
                    {
                        isBg[nIdx] = true;
                        queue[qTail++] = nIdx;
                    }
                }

                // Cut out enclosed interior holes (mug handle, gamepad cutouts, wheel spokes) matching corner background tightly
                int minHolePixels = Mathf.Max(48, total / 11000);
                var visitedHole = new bool[total];
                var component = new List<int>(1024);

                for (int i = 0; i < total; i++)
                {
                    if (isBg[i] || visitedHole[i] || !MatchesAnyCornerColor(src[i], 0.06f) || Chroma(src[i]) > 14)
                    {
                        continue;
                    }

                    component.Clear();
                    visitedHole[i] = true;
                    component.Add(i);

                    int readIdx = 0;
                    while (readIdx < component.Count)
                    {
                        int cur = component[readIdx++];
                        int cx = cur % w;
                        int cy = cur / w;

                        if (cx > 0) TryAddHole(cur - 1);
                        if (cx + 1 < w) TryAddHole(cur + 1);
                        if (cy > 0) TryAddHole(cur - w);
                        if (cy + 1 < h) TryAddHole(cur + w);
                    }

                    if (component.Count >= minHolePixels)
                    {
                        for (int k = 0; k < component.Count; k++)
                        {
                            isBg[component[k]] = true;
                        }
                    }
                }

                void TryAddHole(int idx)
                {
                    if (isBg[idx] || visitedHole[idx] || !MatchesAnyCornerColor(src[idx], 0.06f) || Chroma(src[idx]) > 14)
                    {
                        return;
                    }

                    visitedHole[idx] = true;
                    component.Add(idx);
                }
            }

            // Clean residual 1px bright white matte rim pixels directly bordering transparent background
            for (int y = 1; y + 1 < h; y++)
            {
                int row = y * w;
                for (int x = 1; x + 1 < w; x++)
                {
                    int idx = row + x;
                    if (isBg[idx])
                    {
                        continue;
                    }

                    Color32 c = src[idx];
                    int minCh = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                    if (minCh >= 232 && Chroma(c) <= 16 && CountBgNeighbors8(isBg, w, h, x, y) >= 3)
                    {
                        isBg[idx] = true;
                    }
                }
            }

            // Build output with clean zeroed transparent pixels and soft 2px silhouette feathering when flood-fill ran
            Color32 primaryBg = seedCornerColors.Count > 0 ? seedCornerColors[0] : new Color32(0, 0, 0, 0);
            bool applyEdgeFeather = seedCornerColors.Count > 0;

            var fgDist = new byte[total];
            if (applyEdgeFeather)
            {
                qHead = 0;
                qTail = 0;
                for (int i = 0; i < total; i++)
                {
                    if (isBg[i])
                    {
                        fgDist[i] = 0;
                        queue[qTail++] = i;
                    }
                    else
                    {
                        fgDist[i] = 255;
                    }
                }

                while (qHead < qTail)
                {
                    int cur = queue[qHead++];
                    byte nextDist = (byte)(fgDist[cur] + 1);
                    if (nextDist > 2)
                    {
                        continue;
                    }

                    int cx = cur % w;
                    int cy = cur / w;
                    if (cx > 0 && fgDist[cur - 1] == 255) { fgDist[cur - 1] = nextDist; queue[qTail++] = cur - 1; }
                    if (cx + 1 < w && fgDist[cur + 1] == 255) { fgDist[cur + 1] = nextDist; queue[qTail++] = cur + 1; }
                    if (cy > 0 && fgDist[cur - w] == 255) { fgDist[cur - w] = nextDist; queue[qTail++] = cur - w; }
                    if (cy + 1 < h && fgDist[cur + w] == 255) { fgDist[cur + w] = nextDist; queue[qTail++] = cur + w; }
                }
            }

            var result = new Color32[total];
            float bgR01 = primaryBg.r / 255f;
            float bgG01 = primaryBg.g / 255f;
            float bgB01 = primaryBg.b / 255f;

            for (int i = 0; i < total; i++)
            {
                Color32 c = src[i];
                if (isBg[i])
                {
                    result[i] = new Color32(0, 0, 0, 0);
                    if (c.a != 0 || c.r != 0 || c.g != 0 || c.b != 0)
                    {
                        changedAnyPixel = true;
                    }

                    continue;
                }

                if (!applyEdgeFeather || fgDist[i] > 2)
                {
                    result[i] = c;
                    continue;
                }

                float dNorm = NormalizedRgbDistance(c, primaryBg);
                float alpha = fgDist[i] == 1
                    ? Mathf.Clamp(Mathf.Lerp(Mathf.Clamp01((dNorm - 0.04f) / 0.24f), 0.90f, 0.35f), 0.15f, 0.92f)
                    : Mathf.Clamp(Mathf.Lerp(Mathf.Clamp01((dNorm - 0.04f) / 0.24f), 1.0f, 0.72f), 0.55f, 1.0f);

                float r01 = c.r / 255f;
                float g01 = c.g / 255f;
                float b01 = c.b / 255f;
                if (alpha < 0.98f)
                {
                    float denom = Mathf.Max(alpha, 0.25f);
                    float invA = 1f - alpha;
                    r01 = Mathf.Clamp01((r01 - invA * bgR01) / denom);
                    g01 = Mathf.Clamp01((g01 - invA * bgG01) / denom);
                    b01 = Mathf.Clamp01((b01 - invA * bgB01) / denom);
                }

                byte outA = (byte)Mathf.RoundToInt(alpha * 255f);
                result[i] = new Color32(
                    (byte)Mathf.RoundToInt(r01 * 255f),
                    (byte)Mathf.RoundToInt(g01 * 255f),
                    (byte)Mathf.RoundToInt(b01 * 255f),
                    outA);
                if (outA != c.a)
                {
                    changedAnyPixel = true;
                }
            }

            return result;
        }

        private static float NormalizedRgbDistance(Color32 a, Color32 b)
        {
            float dr = (a.r - b.r) / 255f;
            float dg = (a.g - b.g) / 255f;
            float db = (a.b - b.b) / 255f;
            return Mathf.Sqrt((dr * dr + dg * dg + db * db) / 3f);
        }

        private static int Chroma(Color32 c)
        {
            int max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            int min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            return max - min;
        }

        private static int CountBgNeighbors8(bool[] isBg, int w, int h, int x, int y)
        {
            int count = 0;
            for (int dy = -1; dy <= 1; dy++)
            {
                int ny = y + dy;
                if (ny < 0 || ny >= h) continue;
                int row = ny * w;
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int nx = x + dx;
                    if (nx >= 0 && nx < w && isBg[row + nx])
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        private static void ComputeOpaqueBounds(
            Color32[] pixels,
            int w,
            int h,
            out int minX,
            out int maxX,
            out int minY,
            out int maxY)
        {
            minX = w;
            maxX = 0;
            minY = h;
            maxY = 0;

            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    if (pixels[row + x].a > 20)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }

            if (minX > maxX || minY > maxY)
            {
                minX = 0;
                maxX = w - 1;
                minY = 0;
                maxY = h - 1;
            }
        }

        private static void ConfigureSpriteImporter(
            string assetPath,
            int sourceWidth,
            int sourceHeight,
            float pixelsPerUnit,
            int maxTextureSize,
            SpriteAlignment alignment,
            Vector2 customPivot,
            FilterMode filterMode)
        {
            AssetImporter rawImporter = AssetImporter.GetAtPath(assetPath);
            if (!(rawImporter is TextureImporter importer))
            {
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer == null)
                {
                    Debug.LogError($"[DeskDecorAlphaCutoutUtility] TextureImporter not available for '{assetPath}'.");
                    return;
                }
            }

            bool needsReimport = false;

            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                needsReimport = true;
            }

            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                needsReimport = true;
            }

            if (Mathf.Abs(importer.spritePixelsPerUnit - pixelsPerUnit) > 0.05f)
            {
                importer.spritePixelsPerUnit = pixelsPerUnit;
                needsReimport = true;
            }

            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                needsReimport = true;
            }

            if (!importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = true;
                needsReimport = true;
            }

            if (importer.alphaSource != TextureImporterAlphaSource.FromInput)
            {
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                needsReimport = true;
            }

            if (!importer.sRGBTexture)
            {
                importer.sRGBTexture = true;
                needsReimport = true;
            }

            if (importer.wrapMode != TextureWrapMode.Clamp)
            {
                importer.wrapMode = TextureWrapMode.Clamp;
                needsReimport = true;
            }

            if (importer.filterMode != filterMode)
            {
                importer.filterMode = filterMode;
                needsReimport = true;
            }

            if (importer.npotScale != TextureImporterNPOTScale.None)
            {
                importer.npotScale = TextureImporterNPOTScale.None;
                needsReimport = true;
            }

            if (importer.maxTextureSize != maxTextureSize)
            {
                importer.maxTextureSize = maxTextureSize;
                needsReimport = true;
            }

            if (importer.textureCompression != TextureImporterCompression.CompressedHQ)
            {
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                needsReimport = true;
            }

            // Ensure Default & Standalone platform texture settings also use Max Size 2048 & High Quality Compression
            TextureImporterPlatformSettings defaultPlatform = importer.GetDefaultPlatformTextureSettings();
            if (defaultPlatform.maxTextureSize != maxTextureSize ||
                defaultPlatform.textureCompression != TextureImporterCompression.CompressedHQ)
            {
                defaultPlatform.maxTextureSize = maxTextureSize;
                defaultPlatform.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SetPlatformTextureSettings(defaultPlatform);
                needsReimport = true;
            }

            TextureImporterPlatformSettings standalonePlatform = importer.GetPlatformTextureSettings("Standalone");
            if (standalonePlatform != null &&
                (standalonePlatform.overridden ||
                 standalonePlatform.maxTextureSize != maxTextureSize ||
                 standalonePlatform.textureCompression != TextureImporterCompression.CompressedHQ))
            {
                standalonePlatform.overridden = false;
                standalonePlatform.maxTextureSize = maxTextureSize;
                standalonePlatform.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SetPlatformTextureSettings(standalonePlatform);
                needsReimport = true;
            }

            Vector2 effectivePivot = alignment == SpriteAlignment.Custom ? customPivot : new Vector2(0.5f, 0.5f);

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            if (settings.spriteAlignment != (int)alignment ||
                Vector2.Distance(settings.spritePivot, effectivePivot) > 0.002f ||
                settings.spriteMeshType != SpriteMeshType.FullRect)
            {
                settings.spriteAlignment = (int)alignment;
                settings.spritePivot = effectivePivot;
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spriteGenerateFallbackPhysicsShape = false;
                importer.SetTextureSettings(settings);
                needsReimport = true;
            }

            // Repair stale Unity 6 spriteSheet.sprites[0] sub-rects left over from 128x128 Step 1 placeholders
            if (sourceWidth > 0 && sourceHeight > 0 &&
                RepairUnity6SingleSpriteRect(importer, sourceWidth, sourceHeight, alignment, effectivePivot))
            {
                needsReimport = true;
            }

            if (needsReimport)
            {
                EditorUtility.SetDirty(importer);
                importer.SaveAndReimport();
            }
        }

        private static bool RepairUnity6SingleSpriteRect(
            TextureImporter importer,
            int sourceWidth,
            int sourceHeight,
            SpriteAlignment alignment,
            Vector2 effectivePivot)
        {
            var so = new SerializedObject(importer);
            SerializedProperty sheetProp = so.FindProperty("m_SpriteSheet") ?? so.FindProperty("spriteSheet");
            SerializedProperty spritesProp = sheetProp != null
                ? (sheetProp.FindPropertyRelative("m_Sprites") ?? sheetProp.FindPropertyRelative("sprites"))
                : null;

            if (spritesProp == null || !spritesProp.isArray || spritesProp.arraySize == 0)
            {
                return false;
            }

            SerializedProperty elem = spritesProp.GetArrayElementAtIndex(0);
            SerializedProperty rectProp = elem.FindPropertyRelative("m_Rect") ?? elem.FindPropertyRelative("rect");
            SerializedProperty alignProp = elem.FindPropertyRelative("m_Alignment") ?? elem.FindPropertyRelative("alignment");
            SerializedProperty pivotProp = elem.FindPropertyRelative("m_Pivot") ?? elem.FindPropertyRelative("pivot");

            var targetRect = new Rect(0f, 0f, sourceWidth, sourceHeight);
            bool modified = false;

            if (rectProp != null)
            {
                Rect cur = rectProp.rectValue;
                if (Mathf.Abs(cur.x) > 0.5f ||
                    Mathf.Abs(cur.y) > 0.5f ||
                    Mathf.Abs(cur.width - sourceWidth) > 0.5f ||
                    Mathf.Abs(cur.height - sourceHeight) > 0.5f)
                {
                    rectProp.rectValue = targetRect;
                    modified = true;
                }
            }

            if (alignProp != null && alignProp.intValue != (int)alignment)
            {
                alignProp.intValue = (int)alignment;
                modified = true;
            }

            if (pivotProp != null && Vector2.Distance(pivotProp.vector2Value, effectivePivot) > 0.002f)
            {
                pivotProp.vector2Value = effectivePivot;
                modified = true;
            }

            if (modified)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            return modified;
        }

        private static bool IsDecorPath(string path)
        {
            for (int i = 0; i < DecorSpecs.Length; i++)
            {
                if (string.Equals(DecorSpecs[i].Path, path, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsInArray(string[] list, string path)
        {
            for (int i = 0; i < list.Length; i++)
            {
                if (string.Equals(list[i], path, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
