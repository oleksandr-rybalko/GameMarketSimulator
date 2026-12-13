using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace GameMarketSim.Editor
{
    /// <summary>
    /// Generates all placeholder sprites (backgrounds, 5 desk decorations, Jessica avatar, and kitten Pianka photo)
    /// as PNG files into Assets/_Project/Art/GeneratedPlaceholders/ and configures them as Sprite (2D and UI).
    /// </summary>
    public static class PlaceholderArtGenerator
    {
        public const int PixelsPerUnit = 100;
        public const int BackgroundWidth = 1920;
        public const int BackgroundHeight = 1080;
        public const int IconSize = 128;

        public static void GenerateMissingSprites()
        {
            GenerateAll(overwriteExisting: false);
        }

        public static void GenerateAll(bool overwriteExisting = false)
        {
            EditorAssetUtility.EnsureFolder(EditorPaths.GeneratedPlaceholders);

            var jobs = new (string path, Func<PixelCanvas> draw, SpriteAlignment pivot)[]
            {
                (EditorPaths.BgOffice, DrawOfficeBackground, SpriteAlignment.Center),
                (EditorPaths.BgApartment, DrawApartmentBackground, SpriteAlignment.Center),
                (EditorPaths.DecorCactus, DrawCactus, SpriteAlignment.BottomCenter),
                (EditorPaths.DecorMug, DrawMug, SpriteAlignment.BottomCenter),
                (EditorPaths.DecorFigurine, DrawFigurine, SpriteAlignment.BottomCenter),
                (EditorPaths.DecorJessicaMug, DrawJessicaCafeMug, SpriteAlignment.BottomCenter),
                (EditorPaths.DecorMotorcycle, DrawMotorcycleModel, SpriteAlignment.BottomCenter),
                (EditorPaths.AvatarJessica, DrawJessicaAvatar, SpriteAlignment.Center),
                (EditorPaths.AvatarMarek, DrawMarekAvatar, SpriteAlignment.Center),
                (EditorPaths.PhotoPianka, DrawPiankaPhoto, SpriteAlignment.Center)
            };

            RunJobs(jobs, overwriteExisting);
        }

        /// <summary>
        /// Generates only the Step 7 extra sprites (Jessica's cafe cup, motorcycle model, and kitten Pianka photo),
        /// plus repairs any missing Step 1 sprites without overwriting customized art.
        /// </summary>
        public static void GenerateStep7Sprites(bool overwriteExisting = false)
        {
            EditorAssetUtility.EnsureFolder(EditorPaths.GeneratedPlaceholders);

            var step7Jobs = new (string path, Func<PixelCanvas> draw, SpriteAlignment pivot)[]
            {
                (EditorPaths.DecorJessicaMug, DrawJessicaCafeMug, SpriteAlignment.BottomCenter),
                (EditorPaths.DecorMotorcycle, DrawMotorcycleModel, SpriteAlignment.BottomCenter),
                (EditorPaths.PhotoPianka, DrawPiankaPhoto, SpriteAlignment.Center)
            };

            RunJobs(step7Jobs, overwriteExisting);

            if (AssetDatabase.LoadAssetAtPath<Sprite>(EditorPaths.DecorCactus) == null ||
                AssetDatabase.LoadAssetAtPath<Sprite>(EditorPaths.DecorMug) == null ||
                AssetDatabase.LoadAssetAtPath<Sprite>(EditorPaths.DecorFigurine) == null ||
                AssetDatabase.LoadAssetAtPath<Sprite>(EditorPaths.AvatarJessica) == null)
            {
                GenerateAll(overwriteExisting: false);
            }
        }

        private static void RunJobs((string path, Func<PixelCanvas> draw, SpriteAlignment pivot)[] jobs, bool overwriteExisting)
        {
            int generatedCount = 0;
            int skippedCount = 0;
            var generatedList = new System.Collections.Generic.List<(string path, SpriteAlignment pivot)>();

            try
            {
                for (int i = 0; i < jobs.Length; i++)
                {
                    string assetPath = jobs[i].path;
                    string absolutePath = EditorAssetUtility.ToAbsolutePath(assetPath);
                    bool alreadyExists = File.Exists(absolutePath) || AssetDatabase.LoadAssetAtPath<Sprite>(assetPath) != null;

                    if (!overwriteExisting && alreadyExists)
                    {
                        skippedCount++;
                        continue;
                    }

                    EditorUtility.DisplayProgressBar(
                        "Game Market Simulator",
                        $"Generating {Path.GetFileName(assetPath)}",
                        (float)i / jobs.Length);
                    WritePng(assetPath, jobs[i].draw());
                    generatedList.Add((assetPath, jobs[i].pivot));
                    generatedCount++;
                }

                for (int i = 0; i < generatedList.Count; i++)
                {
                    ConfigureSpriteImporter(generatedList[i].path, generatedList[i].pivot);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            if (generatedCount > 0)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }

            Debug.Log(
                $"[PlaceholderArtGenerator] Art check complete in '{EditorPaths.GeneratedPlaceholders}': " +
                $"generated {generatedCount} missing sprite(s), preserved {skippedCount} existing sprite(s).");
        }

        private static void WritePng(string assetPath, PixelCanvas canvas)
        {
            string absolutePath = EditorAssetUtility.ToAbsolutePath(assetPath);
            string directory = Path.GetDirectoryName(absolutePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllBytes(absolutePath, canvas.EncodeToPng());
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
        }

        private static void ConfigureSpriteImporter(string assetPath, SpriteAlignment pivot)
        {
            if (!(AssetImporter.GetAtPath(assetPath) is TextureImporter importer))
            {
                throw new InvalidOperationException($"No TextureImporter found for '{assetPath}'.");
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.sRGBTexture = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)pivot;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteGenerateFallbackPhysicsShape = false;
            importer.SetTextureSettings(settings);

            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
        }

        private static Color C(int r, int g, int b, float a = 1f)
        {
            return new Color(r / 255f, g / 255f, b / 255f, a);
        }

        private static Vector2 V(float x, float y)
        {
            return new Vector2(x, y);
        }

        // ------------------------------------------------------------------ backgrounds

        private static PixelCanvas DrawOfficeBackground()
        {
            var c = new PixelCanvas(BackgroundWidth, BackgroundHeight);

            c.FillVerticalGradient(C(170, 184, 201), C(214, 224, 234));
            for (int x = 120; x < BackgroundWidth; x += 240)
            {
                c.FillRect(x, 256, x + 2, BackgroundHeight, new Color(1f, 1f, 1f, 0.10f));
                c.FillRect(x + 2, 256, x + 3, BackgroundHeight, new Color(0f, 0f, 0f, 0.05f));
            }

            c.AddRadialGlow(960, 1080, 900, C(235, 244, 255), 0.35f);

            Color windowFrame = C(236, 241, 246);
            c.FillRoundedRect(36, 470, 264, 1004, 6, windowFrame);
            c.FillRoundedRectGradient(50, 484, 250, 990, 2, C(178, 214, 240), C(124, 176, 224));
            c.FillEllipse(110, 900, 50, 18, new Color(1f, 1f, 1f, 0.75f));
            c.FillEllipse(150, 912, 40, 22, new Color(1f, 1f, 1f, 0.75f));
            c.FillEllipse(205, 780, 34, 11, new Color(1f, 1f, 1f, 0.6f));
            c.FillRect(50, 484, 95, 600, C(140, 165, 190));
            c.FillRect(95, 484, 140, 650, C(150, 174, 198));
            c.FillRect(140, 484, 190, 570, C(136, 160, 186));
            c.FillRect(190, 484, 250, 630, C(146, 170, 194));
            c.FillPolygon(new[] { V(50, 870), V(170, 990), V(140, 990), V(50, 900) }, new Color(1f, 1f, 1f, 0.18f));
            c.FillRect(147, 484, 153, 990, windowFrame);
            c.FillRect(50, 734, 250, 740, windowFrame);

            c.FillRect(1652, 748, 1896, 756, new Color(0f, 0f, 0f, 0.10f));
            c.FillRect(1652, 756, 1896, 770, C(120, 132, 150));
            c.FillRect(1672, 770, 1694, 862, C(78, 112, 160));
            c.FillRect(1696, 770, 1714, 846, C(196, 140, 80));
            c.FillRect(1716, 770, 1740, 872, C(92, 140, 130));
            c.FillRect(1742, 770, 1758, 836, C(170, 90, 90));
            c.FillPolygon(new[] { V(1762, 770), V(1782, 770), V(1818, 850), V(1798, 856) }, C(110, 120, 170));
            c.FillEllipse(1850, 826, 10, 22, C(90, 160, 110));
            c.FillEllipse(1868, 830, 10, 24, C(80, 150, 100));
            c.FillEllipse(1859, 842, 9, 26, C(100, 172, 120));
            c.FillPolygon(new[] { V(1840, 770), V(1876, 770), V(1882, 806), V(1834, 806) }, C(225, 230, 236));

            c.FillCircle(1775, 965, 52, C(240, 244, 248));
            c.FillRing(1775, 965, 52, 46, C(90, 100, 115));
            c.FillLine(V(1775, 965), V(1775, 1002), 4, C(60, 66, 78));
            c.FillLine(V(1775, 965), V(1801, 953), 4, C(60, 66, 78));
            c.FillCircle(1775, 965, 5, C(60, 66, 78));

            c.AddRadialGlow(960, 670, 820, C(200, 225, 255), 0.28f);
            for (int i = 0; i < 4; i++)
            {
                float grow = i * 6f;
                c.FillRoundedRect(310 - grow, 282 - grow, 1630 + grow, 1042 + grow, 18 + grow, new Color(0f, 0f, 0f, 0.05f));
            }

            c.FillRoundedRectGradient(0, 150, BackgroundWidth, 256, 0, C(124, 138, 156), C(146, 160, 178));
            c.FillRect(0, 250, BackgroundWidth, 256, C(176, 188, 204));
            c.FillRoundedRectGradient(0, 0, BackgroundWidth, 150, 0, C(62, 72, 88), C(84, 96, 114));
            c.FillRect(0, 146, BackgroundWidth, 150, C(52, 60, 74));

            c.FillEllipse(960, 224, 150, 18, C(40, 44, 52));
            c.FillEllipse(960, 228, 140, 12, C(58, 63, 74));
            c.FillRoundedRectGradient(926, 228, 994, 300, 4, C(44, 48, 58), C(60, 65, 78));

            c.FillRoundedRectGradient(300, 290, 1620, 1050, 18, C(22, 24, 30), C(32, 35, 43));
            c.FillRoundedRectGradient(318, 308, 1602, 1032, 6, C(12, 15, 20), C(22, 27, 35));
            c.FillPolygon(new[] { V(318, 1032), V(700, 1032), V(318, 640) }, new Color(1f, 1f, 1f, 0.035f));
            c.FillCircle(1590, 299, 3.5f, C(80, 220, 120));

            c.FillRoundedRect(716, 162, 1124, 204, 8, C(48, 53, 63));
            c.FillRoundedRect(724, 170, 1116, 198, 5, C(70, 77, 90));
            for (int row = 0; row < 3; row++)
            {
                float keyY = 173 + row * 8;
                for (int key = 0; key < 24; key++)
                {
                    float keyX = 729 + key * 16;
                    c.FillRoundedRect(keyX, keyY, keyX + 13, keyY + 6, 1.5f, C(92, 100, 116));
                }
            }

            c.FillEllipse(1220, 182, 22, 15, C(52, 57, 68));
            c.FillEllipse(1220, 186, 18, 10, C(74, 81, 95));
            c.FillPolygon(new[] { V(380, 170), V(560, 162), V(566, 212), V(386, 220) }, C(236, 238, 230));
            c.FillLine(V(396, 200), V(548, 194), 2, C(150, 170, 200));
            c.FillLine(V(394, 188), V(546, 182), 2, C(150, 170, 200));
            c.FillLine(V(600, 168), V(660, 204), 5, C(40, 90, 170));

            c.ApplyVignette(0.18f, 0.75f);
            return c;
        }

        private static PixelCanvas DrawApartmentBackground()
        {
            var c = new PixelCanvas(BackgroundWidth, BackgroundHeight);
            var random = new System.Random(1337);

            c.FillVerticalGradient(C(56, 36, 32), C(30, 21, 24));
            for (int x = 0; x < BackgroundWidth; x += 64)
            {
                c.FillRect(x, 150, x + 28, BackgroundHeight, new Color(1f, 0.85f, 0.7f, 0.025f));
            }

            Color woodFrame = C(74, 50, 38);
            c.FillRoundedRect(206, 420, 674, 974, 6, woodFrame);
            c.FillRoundedRectGradient(224, 438, 656, 956, 2, C(26, 30, 58), C(8, 10, 26));
            for (int i = 0; i < 70; i++)
            {
                float starX = 230f + (float)random.NextDouble() * 420f;
                float starY = 620f + (float)random.NextDouble() * 330f;
                float radius = 0.8f + (float)random.NextDouble() * 1.4f;
                float alpha = 0.4f + (float)random.NextDouble() * 0.6f;
                c.FillCircle(starX, starY, radius, new Color(1f, 0.97f, 0.9f, alpha));
            }

            c.AddRadialGlow(570, 860, 120, C(200, 210, 255), 0.25f);
            c.FillCircle(570, 860, 34, C(244, 238, 214));
            c.FillCircle(560, 852, 6, new Color(0.8f, 0.78f, 0.7f, 0.6f));
            c.FillCircle(580, 870, 4, new Color(0.8f, 0.78f, 0.7f, 0.5f));

            float buildingX = 224f;
            while (buildingX < 656f)
            {
                float width = 30 + random.Next(40);
                float height = 60 + random.Next(150);
                float right = Mathf.Min(buildingX + width, 656f);
                c.FillRect(buildingX, 438, right, 438 + height, C(16, 16, 30));
                for (float wy = 448; wy < 438 + height - 10; wy += 16)
                {
                    for (float wx = buildingX + 6; wx < right - 8; wx += 12)
                    {
                        if (random.NextDouble() < 0.28)
                        {
                            c.FillRect(wx, wy, wx + 5, wy + 7, C(255, 204, 120, 0.85f));
                        }
                    }
                }

                buildingX = right + 2f;
            }

            c.FillRect(436, 438, 444, 956, woodFrame);
            c.FillRect(224, 693, 656, 701, woodFrame);
            c.FillRoundedRect(190, 404, 690, 424, 4, C(92, 64, 48));

            c.FillPolygon(new[] { V(150, 380), V(270, 380), V(240, 1000), V(150, 1000) }, C(120, 40, 38));
            c.FillPolygon(new[] { V(610, 380), V(730, 380), V(730, 1000), V(640, 1000) }, C(120, 40, 38));
            c.FillLine(V(190, 390), V(185, 995), 6, new Color(0f, 0f, 0f, 0.18f));
            c.FillLine(V(690, 390), V(695, 995), 6, new Color(0f, 0f, 0f, 0.18f));
            c.FillRect(130, 996, 750, 1008, C(60, 42, 32));

            c.FillRect(870, 610, 1110, 800, C(150, 110, 60));
            c.FillRect(884, 624, 1096, 786, C(60, 44, 52));
            c.FillCircle(990, 730, 36, C(230, 140, 90));
            c.FillPolygon(new[] { V(884, 624), V(960, 700), V(1020, 650), V(1096, 720), V(1096, 624) }, C(90, 70, 90));

            c.AddRadialGlow(1500, 660, 780, C(255, 170, 90), 0.45f);
            c.AddRadialGlow(1500, 660, 300, C(255, 200, 130), 0.35f);

            c.FillRoundedRectGradient(0, 0, BackgroundWidth, 150, 0, C(26, 18, 16), C(42, 29, 24));
            c.FillRect(0, 150, BackgroundWidth, 164, C(66, 44, 34));
            c.FillRect(0, 98, BackgroundWidth, 100, new Color(0f, 0f, 0f, 0.2f));
            c.FillRect(0, 48, BackgroundWidth, 50, new Color(0f, 0f, 0f, 0.2f));
            c.FillEllipse(960, 80, 560, 46, C(110, 44, 40));
            c.FillEllipse(960, 80, 520, 38, C(140, 62, 52));
            c.FillEllipse(960, 80, 480, 32, C(110, 44, 40));
            c.FillEllipse(960, 80, 460, 29, C(140, 62, 52));

            c.FillEllipse(960, 125, 360, 16, new Color(0f, 0f, 0f, 0.25f));
            c.FillRect(720, 150, 744, 318, C(44, 28, 20));
            c.FillRect(1176, 150, 1200, 318, C(44, 28, 20));
            c.FillRect(668, 120, 698, 318, C(58, 36, 26));
            c.FillRect(1222, 120, 1252, 318, C(58, 36, 26));
            c.FillRect(640, 300, 1280, 330, C(80, 50, 34));
            c.FillRoundedRectGradient(610, 328, 1310, 356, 6, C(98, 62, 42), C(124, 80, 54));
            c.FillRect(616, 352, 1304, 356, C(150, 100, 68));

            c.FillEllipse(730, 420, 10, 26, C(70, 120, 70));
            c.FillEllipse(748, 428, 10, 30, C(80, 134, 78));
            c.FillEllipse(762, 418, 9, 24, C(64, 112, 64));
            c.FillPolygon(new[] { V(720, 356), V(764, 356), V(770, 400), V(714, 400) }, C(170, 90, 60));
            c.FillRect(1140, 356, 1240, 372, C(60, 90, 120));
            c.FillRect(1146, 372, 1232, 386, C(150, 60, 50));
            c.FillRect(1150, 386, 1236, 398, C(190, 160, 90));

            c.FillEllipse(1500, 150, 90, 12, new Color(0f, 0f, 0f, 0.3f));
            c.FillPolygon(new[] { V(1400, 600), V(1600, 600), V(1700, 160), V(1300, 160) }, new Color(1f, 0.8f, 0.5f, 0.06f));
            c.FillEllipse(1500, 156, 64, 12, C(36, 26, 22));
            c.FillRect(1495, 156, 1505, 606, C(52, 38, 30));
            c.FillPolygon(new[] { V(1388, 600), V(1612, 600), V(1562, 740), V(1438, 740) }, C(250, 206, 140));
            c.FillRect(1390, 596, 1610, 604, C(255, 236, 190));
            c.AddRadialGlow(1500, 590, 140, C(255, 230, 170), 0.5f);

            c.ApplyVignette(0.6f, 0.45f);
            return c;
        }

        // ------------------------------------------------------------------ 5 desk decorations (bottom-center pivot)

        private static PixelCanvas DrawCactus()
        {
            var c = new PixelCanvas(IconSize, IconSize);
            Color armGreen = C(68, 158, 84);

            c.FillEllipse(64, 6, 34, 5, new Color(0f, 0f, 0f, 0.25f));
            c.FillPolygon(new[] { V(40, 4), V(88, 4), V(94, 44), V(34, 44) }, C(196, 104, 64));
            c.FillRoundedRect(30, 40, 98, 54, 3, C(220, 124, 80));
            c.FillEllipse(64, 53, 30, 4, C(70, 46, 32));

            c.FillRoundedRect(26, 70, 42, 100, 8, armGreen);
            c.FillRoundedRect(32, 70, 56, 84, 7, armGreen);
            c.FillRoundedRect(86, 78, 102, 108, 8, armGreen);
            c.FillRoundedRect(72, 78, 96, 92, 7, armGreen);

            c.FillRoundedRect(48, 52, 80, 118, 15, C(76, 170, 92));
            c.FillRoundedRect(57, 58, 59, 112, 1, C(56, 140, 72));
            c.FillRoundedRect(69, 58, 71, 112, 1, C(56, 140, 72));
            c.FillRoundedRect(51, 70, 54, 108, 1.5f, C(130, 210, 140, 0.8f));

            Vector2[] spines = { V(53, 96), V(75, 88), V(64, 104), V(53, 76), V(75, 70), V(33, 90), V(95, 98) };
            foreach (Vector2 spine in spines)
            {
                c.FillCircle(spine.x, spine.y, 1.3f, C(240, 250, 230));
            }

            c.FillCircle(64, 118, 7, C(255, 120, 170));
            c.FillCircle(64, 118, 3, C(255, 220, 120));
            return c;
        }

        private static PixelCanvas DrawMug()
        {
            var c = new PixelCanvas(IconSize, IconSize);
            Color mugBlue = C(42, 98, 170);
            Color heartRed = C(230, 70, 80);
            Color steam = new Color(1f, 1f, 1f, 0.55f);

            c.FillEllipse(58, 8, 34, 5, new Color(0f, 0f, 0f, 0.25f));
            c.FillRing(86, 48, 20, 12, mugBlue);
            c.FillRoundedRectGradient(30, 8, 86, 86, 9, mugBlue, C(62, 130, 210));
            c.FillRect(30, 30, 86, 40, C(240, 244, 250));

            c.FillCircle(53, 62, 6, heartRed);
            c.FillCircle(63, 62, 6, heartRed);
            c.FillPolygon(new[] { V(47.5f, 60), V(68.5f, 60), V(58, 48) }, heartRed);

            c.FillEllipse(58, 86, 28, 6, C(80, 150, 225));
            c.FillEllipse(58, 86, 24, 4.5f, C(92, 56, 34));

            c.FillLine(V(48, 96), V(44, 106), 3, steam);
            c.FillLine(V(44, 106), V(48, 116), 3, steam);
            c.FillLine(V(62, 96), V(58, 108), 3, steam);
            c.FillLine(V(58, 108), V(62, 120), 3, steam);
            c.FillLine(V(74, 96), V(70, 104), 3, steam);
            c.FillLine(V(70, 104), V(74, 112), 3, steam);
            return c;
        }

        private static PixelCanvas DrawFigurine()
        {
            var c = new PixelCanvas(IconSize, IconSize);
            Color gold = C(214, 170, 60);
            Color tunic = C(130, 80, 200);
            Color skin = C(248, 214, 188);
            Color dark = C(40, 30, 40);

            c.FillEllipse(64, 12, 34, 9, C(170, 130, 40));
            c.FillRoundedRect(30, 12, 98, 24, 5, gold);
            c.FillEllipse(64, 24, 34, 7, C(240, 200, 90));

            c.FillPolygon(new[] { V(48, 84), V(80, 84), V(90, 36), V(38, 36) }, C(200, 60, 70));
            c.FillRoundedRect(52, 24, 61, 46, 3, C(60, 50, 90));
            c.FillRoundedRect(67, 24, 76, 46, 3, C(60, 50, 90));
            c.FillPolygon(new[] { V(46, 44), V(82, 44), V(76, 84), V(52, 84) }, tunic);
            c.FillRect(49, 54, 79, 59, gold);

            c.FillRoundedRect(38, 58, 48, 82, 4, tunic);
            c.FillLine(V(86, 88), V(98, 118), 4, C(220, 226, 236));
            c.FillLine(V(80, 90), V(92, 85), 3, gold);
            c.FillRoundedRect(80, 66, 90, 90, 4, tunic);

            c.FillCircle(64, 96, 15, skin);
            c.FillEllipse(64, 105, 16, 8, C(230, 80, 70));
            c.FillCircle(59, 95, 2, dark);
            c.FillCircle(69, 95, 2, dark);
            c.FillEllipse(64, 88, 4, 1.6f, C(190, 90, 90));
            return c;
        }

        /// <summary>
        /// Specialty takeaway / ceramic tumbler from Jessica's cafe with kraft sleeve, paw-heart logo, and lid.
        /// </summary>
        private static PixelCanvas DrawJessicaCafeMug()
        {
            var c = new PixelCanvas(IconSize, IconSize);
            Color cream = C(248, 239, 224);
            Color kraft = C(194, 134, 84);
            Color lidDark = C(54, 38, 34);
            Color rose = C(236, 92, 122);

            c.FillEllipse(64, 6, 30, 5, new Color(0f, 0f, 0f, 0.25f));
            c.FillPolygon(new[] { V(42, 6), V(86, 6), V(94, 90), V(34, 90) }, cream);
            c.FillPolygon(new[] { V(38, 32), V(90, 32), V(92, 68), V(36, 68) }, kraft);
            c.FillRect(37, 32, 91, 35, C(156, 102, 58));
            c.FillRect(36, 65, 92, 68, C(156, 102, 58));

            // Cute paw / heart emblem on Jessica's cafe cup sleeve
            c.FillCircle(64, 48, 9, C(252, 244, 232));
            c.FillCircle(61, 50, 4.2f, rose);
            c.FillCircle(67, 50, 4.2f, rose);
            c.FillPolygon(new[] { V(57.2f, 49), V(70.8f, 49), V(64, 41) }, rose);

            // Barista lid
            c.FillRoundedRect(30, 88, 98, 97, 4, lidDark);
            c.FillRoundedRect(36, 96, 92, 104, 3, C(74, 52, 46));
            c.FillRoundedRect(72, 103, 84, 108, 2, lidDark);

            // Warm espresso aroma swirls
            Color aroma = new Color(1f, 0.94f, 0.86f, 0.55f);
            c.FillLine(V(54, 110), V(50, 120), 2.5f, aroma);
            c.FillLine(V(68, 112), V(64, 123), 2.5f, aroma);
            return c;
        }

        /// <summary>
        /// Sleek die-cast miniature cafe-racer motorcycle model on a display stand (height &lt;= 92px so it sits cleanly below monitor bezel).
        /// </summary>
        private static PixelCanvas DrawMotorcycleModel()
        {
            var c = new PixelCanvas(IconSize, IconSize);
            Color baseDark = C(36, 42, 52);
            Color tire = C(28, 30, 36);
            Color chrome = C(214, 224, 236);
            Color frameGrey = C(96, 108, 124);
            Color tankRed = C(218, 52, 68);
            Color tankHighlight = C(252, 130, 140);
            Color seatLeather = C(88, 52, 36);

            // Display stand base
            c.FillEllipse(64, 6, 52, 5, new Color(0f, 0f, 0f, 0.28f));
            c.FillRoundedRect(16, 6, 112, 14, 3, baseDark);
            c.FillRect(24, 12, 104, 14, C(251, 191, 36));
            c.FillLine(V(52, 14), V(58, 30), 3, frameGrey);
            c.FillLine(V(76, 14), V(70, 30), 3, frameGrey);

            // Rear & Front wheels
            c.FillCircle(34, 34, 18, tire);
            c.FillRing(34, 34, 12, 9, chrome);
            c.FillCircle(34, 34, 4, chrome);

            c.FillCircle(96, 34, 18, tire);
            c.FillRing(96, 34, 12, 9, chrome);
            c.FillCircle(96, 34, 4, chrome);

            // Exhaust pipe + engine block
            c.FillLine(V(22, 28), V(72, 28), 4.5f, chrome);
            c.FillRoundedRect(50, 28, 74, 48, 4, frameGrey);
            c.FillLine(V(53, 35), V(71, 35), 2, chrome);
            c.FillLine(V(53, 41), V(71, 41), 2, chrome);

            // Swingarm & front fork
            c.FillLine(V(34, 34), V(54, 42), 4, frameGrey);
            c.FillLine(V(96, 34), V(80, 68), 4.5f, chrome);

            // Cafe-racer leather seat + sculpted red fuel tank
            c.FillRoundedRect(28, 48, 58, 57, 4, seatLeather);
            c.FillRoundedRectGradient(55, 48, 86, 64, 7, tankRed, C(240, 74, 88));
            c.FillRoundedRect(60, 58, 80, 61, 1.5f, tankHighlight);

            // Handlebars, headlight & warm beam accent
            c.FillLine(V(76, 66), V(86, 72), 3.5f, baseDark);
            c.FillCircle(90, 62, 6, chrome);
            c.FillCircle(92, 62, 4, C(254, 240, 138));
            return c;
        }

        private static PixelCanvas DrawJessicaAvatar()
        {
            var c = new PixelCanvas(IconSize, IconSize);
            Color hairBack = C(92, 52, 36);
            Color hairFront = C(110, 62, 42);
            Color skin = C(248, 214, 188);
            Color eye = C(40, 30, 30);
            Color blush = new Color(1f, 0.5f, 0.55f, 0.45f);

            c.FillRoundedRectGradient(0, 0, IconSize, IconSize, 0, C(214, 120, 140), C(246, 178, 190));
            c.FillEllipse(64, 62, 42, 48, hairBack);
            c.FillRoundedRect(56, 26, 72, 50, 4, C(236, 196, 170));
            c.FillEllipse(64, 4, 52, 30, C(52, 150, 160));
            c.FillEllipse(64, 70, 25, 30, skin);
            c.FillEllipse(64, 96, 30, 14, hairFront);
            c.FillPolygon(new[] { V(36, 98), V(60, 104), V(42, 74) }, hairFront);
            c.FillPolygon(new[] { V(92, 98), V(68, 104), V(86, 74) }, hairFront);

            c.FillEllipse(54, 72, 3.2f, 4f, eye);
            c.FillEllipse(74, 72, 3.2f, 4f, eye);
            c.FillCircle(55, 73.5f, 1f, Color.white);
            c.FillCircle(75, 73.5f, 1f, Color.white);
            c.FillEllipse(49, 62, 5, 3, blush);
            c.FillEllipse(79, 62, 5, 3, blush);

            c.FillEllipse(64, 56, 7, 3, C(190, 80, 90));
            c.FillEllipse(64, 57.5f, 7, 2.2f, skin);

            c.ApplyCircleMask(64, 64, 62);
            return c;
        }

        /// <summary>
        /// Broadcast-room style portrait for analyst Marek Kowalski (glasses, tie, headset mic).
        /// </summary>
        private static PixelCanvas DrawMarekAvatar()
        {
            var c = new PixelCanvas(IconSize, IconSize);
            Color bgTop = C(24, 52, 86);
            Color bgBot = C(14, 28, 48);
            Color hair = C(54, 42, 36);
            Color skin = C(240, 204, 178);
            Color blazer = C(30, 41, 59);
            Color shirt = C(238, 244, 250);
            Color tie = C(16, 185, 129);
            Color frame = C(28, 34, 44);
            Color lens = new Color(0.72f, 0.90f, 1f, 0.35f);

            c.FillRoundedRectGradient(0, 0, IconSize, IconSize, 0, bgBot, bgTop);
            c.AddRadialGlow(64, 78, 56, C(56, 189, 248), 0.28f);

            // Shoulders, shirt & emerald tie
            c.FillEllipse(64, 6, 54, 32, blazer);
            c.FillPolygon(new[] { V(50, 34), V(78, 34), V(64, 10) }, shirt);
            c.FillPolygon(new[] { V(60, 32), V(68, 32), V(66, 12), V(62, 12) }, tie);
            c.FillRoundedRect(56, 30, 72, 52, 4, C(226, 188, 162));

            // Head & neat side-part hair
            c.FillEllipse(64, 72, 25, 30, skin);
            c.FillEllipse(64, 98, 27, 13, hair);
            c.FillPolygon(new[] { V(38, 84), V(46, 104), V(39, 98) }, hair);
            c.FillPolygon(new[] { V(90, 84), V(82, 104), V(89, 98) }, hair);

            // Studio headset band & mic boom (Not For Broadcast vibe)
            c.FillRing(64, 76, 31, 28, C(52, 211, 153));
            c.FillRoundedRect(33, 64, 40, 80, 3, frame);
            c.FillRoundedRect(88, 64, 95, 80, 3, frame);
            c.FillLine(V(37, 66), V(54, 52), 2.5f, C(148, 163, 184));
            c.FillCircle(56, 51, 3.2f, C(52, 211, 153));

            // Analyst glasses & friendly expression
            c.FillRoundedRect(45, 70, 61, 81, 3, frame);
            c.FillRoundedRect(67, 70, 83, 81, 3, frame);
            c.FillRect(61, 75, 67, 77, frame);
            c.FillRoundedRect(47, 72, 59, 79, 2, lens);
            c.FillRoundedRect(69, 72, 81, 79, 2, lens);

            c.FillCircle(53, 75, 2.2f, frame);
            c.FillCircle(75, 75, 2.2f, frame);
            c.FillLine(V(57, 58), V(71, 59), 2.2f, C(168, 92, 86));

            c.ApplyCircleMask(64, 64, 62);
            return c;
        }

        /// <summary>
        /// Cozy smartphone photo sent by Jessica showing her cream-white kitten Pianka sitting next to her book manuscript.
        /// </summary>
        private static PixelCanvas DrawPiankaPhoto()
        {
            var c = new PixelCanvas(280, 168);

            // Warm cozy desk & lamp backdrop in Jessica's apartment
            c.FillVerticalGradient(C(68, 42, 36), C(116, 74, 56));
            c.AddRadialGlow(220, 136, 140, C(255, 210, 150), 0.45f);
            c.FillRect(0, 0, 280, 44, C(88, 56, 40));

            // Jessica's novel manuscript pages on the desk
            c.FillPolygon(new[] { V(18, 12), V(116, 8), V(124, 42), V(26, 46) }, C(246, 240, 228));
            c.FillLine(V(32, 34), V(106, 31), 2, C(160, 148, 136));
            c.FillLine(V(30, 26), V(98, 23), 2, C(160, 148, 136));
            c.FillLine(V(28, 18), V(88, 16), 2, C(160, 148, 136));

            // Small espresso cup in corner
            c.FillRoundedRect(216, 20, 254, 54, 6, C(218, 92, 112));
            c.FillRing(256, 37, 9, 5, C(218, 92, 112));

            // Fluffy cream-white kitten "Pianka" (meaning "Milk Foam")
            Color furMain = C(252, 246, 236);
            Color furPatch = C(232, 196, 162);
            Color earPink = C(248, 164, 178);
            Color darkEye = C(42, 30, 32);

            // Tail curled on the right
            c.FillLine(V(172, 46), V(202, 68), 14, furPatch);
            c.FillCircle(204, 72, 8, furMain);

            // Body & paws
            c.FillEllipse(142, 54, 40, 30, furMain);
            c.FillEllipse(160, 62, 16, 12, furPatch);
            c.FillEllipse(122, 28, 11, 7, furMain);
            c.FillEllipse(156, 28, 11, 7, furMain);

            // Ears
            c.FillPolygon(new[] { V(106, 98), V(128, 108), V(110, 138) }, furMain);
            c.FillPolygon(new[] { V(111, 102), V(124, 108), V(113, 129) }, earPink);

            c.FillPolygon(new[] { V(174, 98), V(152, 108), V(170, 138) }, furPatch);
            c.FillPolygon(new[] { V(169, 102), V(156, 108), V(167, 129) }, earPink);

            // Head & caramel foam spot
            c.FillEllipse(140, 92, 34, 29, furMain);
            c.FillEllipse(156, 108, 16, 12, furPatch);

            // Big shiny kitten eyes + pink nose + whiskers
            c.FillCircle(127, 94, 5.2f, darkEye);
            c.FillCircle(153, 94, 5.2f, darkEye);
            c.FillCircle(125.5f, 96f, 1.8f, Color.white);
            c.FillCircle(151.5f, 96f, 1.8f, Color.white);

            c.FillEllipse(118, 84, 5.5f, 3f, new Color(1f, 0.55f, 0.62f, 0.45f));
            c.FillEllipse(162, 84, 5.5f, 3f, new Color(1f, 0.55f, 0.62f, 0.45f));

            c.FillPolygon(new[] { V(136, 86), V(144, 86), V(140, 81) }, C(240, 128, 146));
            c.FillLine(V(140, 81), V(134, 77), 1.8f, C(150, 100, 100));
            c.FillLine(V(140, 81), V(146, 77), 1.8f, C(150, 100, 100));

            Color whisker = C(210, 198, 188);
            c.FillLine(V(106, 86), V(86, 90), 1.4f, whisker);
            c.FillLine(V(106, 82), V(85, 81), 1.4f, whisker);
            c.FillLine(V(174, 86), V(194, 90), 1.4f, whisker);
            c.FillLine(V(174, 82), V(195, 81), 1.4f, whisker);

            // Cute floating heart above Pianka
            Color heart = C(251, 113, 133);
            c.FillCircle(74, 128, 5, heart);
            c.FillCircle(82, 128, 5, heart);
            c.FillPolygon(new[] { V(69.5f, 126.5f), V(86.5f, 126.5f), V(78, 116) }, heart);

            c.ApplyVignette(0.28f, 0.80f);
            return c;
        }
    }
}
