using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ProjectBootstrap
{
    // The app icon, from square 1024 px PNGs in Assets/_Project/Branding. AppIcon.png is the main one,
    // opaque: App Store Connect refuses an iOS build without an opaque 1024 px icon. On Android it
    // becomes an adaptive icon, which launchers crop to their own shape; with only a plain icon they
    // shrink it onto a white circle. On iOS the Xcode project's icon set is replaced after the
    // export with Apple's single-size set, which Xcode scales to every size itself, plus the optional
    // AppIcon-Dark.png (transparent background, for dark mode) and AppIcon-Tinted.png (grayscale on
    // black, for tinted home screens), which iPhones from iOS 18 show. Unity has no setting for those
    // two. Every build runs this, so a new icon only needs saving over the old file. The folder is
    // ignored by git: the icon belongs to whoever builds the app, and the release scripts in Tools
    // copy it into the clone they build from.
    public class AppIcon : IPostprocessBuildWithReport
    {
        const string Folder = "Assets/_Project/Branding";
        public const string IconPath = Folder + "/AppIcon.png";
        const string DarkPath = Folder + "/AppIcon-Dark.png";
        const string TintedPath = Folder + "/AppIcon-Tinted.png";
        // Made from AppIcon.png by each Android build.
        const string AndroidForegroundPath = Folder + "/Android-Foreground.png";
        const string AndroidBackgroundPath = Folder + "/Android-Background.png";

        public int callbackOrder => 0;

        public static void Apply(BuildTarget target)
        {
            if (!File.Exists(IconPath))
            {
                Debug.LogWarning($"[Build] No app icon at {IconPath}: the app keeps Unity's default icon, " +
                                 "and App Store Connect will refuse the iOS build.");
                return;
            }

            var texture = Import(IconPath);
            if (texture.width != 1024 || texture.height != 1024)
                Debug.LogWarning($"[Build] The app icon is {texture.width}x{texture.height}; App Store Connect wants 1024x1024.");
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { texture }, IconKind.Any);
            Debug.Log($"[Build] App icon from {IconPath}");
            if (target == BuildTarget.Android)
                ApplyAdaptive();
        }

        // Full size and uncompressed, so the scaled icons come from the original pixels.
        static Texture2D Import(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.mipmapEnabled || importer.npotScale != TextureImporterNPOTScale.None ||
                importer.alphaSource != TextureImporterAlphaSource.None ||
                importer.textureCompression != TextureImporterCompression.Uncompressed || importer.maxTextureSize < 2048)
            {
                importer.textureType = TextureImporterType.Default;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.alphaSource = TextureImporterAlphaSource.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = Mathf.Max(importer.maxTextureSize, 2048);
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // An adaptive icon's layers are 108 dp, of which the launcher's shape shows the middle 72 dp;
        // the rest only appears as the layers move. So the foreground is the icon with a border half
        // its width again in total, its edge pixels carried outward, and a launcher shows as much of it
        // as an iPhone does. A circle cuts the corners, so an icon's subject should stay within the
        // middle 66 dp, 92% of its width. The foreground is opaque; the background only has to exist.
        static void ApplyAdaptive()
        {
            var icon = new Texture2D(2, 2);
            icon.LoadImage(File.ReadAllBytes(IconPath));
            int width = icon.width, height = icon.height, padX = width / 4, padY = height / 4;
            var source = icon.GetPixels32();
            var padded = new Color32[(width + 2 * padX) * (height + 2 * padY)];
            for (int y = 0, i = 0; y < height + 2 * padY; y++)
            {
                var row = Mathf.Clamp(y - padY, 0, height - 1) * width;
                for (var x = 0; x < width + 2 * padX; x++)
                    padded[i++] = source[row + Mathf.Clamp(x - padX, 0, width - 1)];
            }
            var flat = new Color32[432 * 432];
            System.Array.Fill(flat, source[0]);
            var background = Save(AndroidBackgroundPath, 432, 432, flat);
            var foreground = Save(AndroidForegroundPath, width + 2 * padX, height + 2 * padY, padded);
            Object.DestroyImmediate(icon);

            // Found by its layers rather than by AndroidPlatformIconKind, which needs Unity's Android
            // module to compile.
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android))
            {
                var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                if (icons.Length == 0 || icons[0].minLayerCount < 2)
                    continue;
                foreach (var size in icons)
                    size.SetTextures(background, foreground);
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
                Debug.Log($"[Build] Android adaptive icon, {icons.Length} sizes");
                return;
            }
            Debug.LogWarning("[Build] Unity offers no adaptive icon for Android; launchers will frame the plain one.");
        }

        static Texture2D Save(string path, int width, int height, Color32[] pixels)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            texture.SetPixels32(pixels);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return Import(path);
        }

        // Replaces the PNGs Unity wrote, one per size, with the single-size set. The files are copied
        // as they are on disk: the dark icon's transparency is what lets the system's dark background
        // show through.
        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS || !File.Exists(IconPath))
                return;
            var set = Path.Combine(report.summary.outputPath, "Unity-iPhone/Images.xcassets/AppIcon.appiconset");
            if (!Directory.Exists(set))
            {
                Debug.LogWarning($"[Build] No icon set at {set}; the iPhone gets Unity's icons.");
                return;
            }
            foreach (var file in Directory.GetFiles(set))
                File.Delete(file);

            var images = new System.Collections.Generic.List<string> { Entry("AppIcon-Default-1024.png", null) };
            File.Copy(IconPath, Path.Combine(set, "AppIcon-Default-1024.png"));
            if (File.Exists(DarkPath))
            {
                File.Copy(DarkPath, Path.Combine(set, "AppIcon-Dark-1024.png"));
                images.Add(Entry("AppIcon-Dark-1024.png", "dark"));
            }
            if (File.Exists(TintedPath))
            {
                File.Copy(TintedPath, Path.Combine(set, "AppIcon-Tinted-1024.png"));
                images.Add(Entry("AppIcon-Tinted-1024.png", "tinted"));
            }
            File.WriteAllText(Path.Combine(set, "Contents.json"),
                "{\n  \"images\" : [\n" + string.Join(",\n", images) + "\n  ],\n" +
                "  \"info\" : {\n    \"author\" : \"xcode\",\n    \"version\" : 1\n  }\n}\n");
            Debug.Log($"[Build] iOS icon set: {images.Count} appearance(s), single size");
        }

        static string Entry(string file, string luminosity)
        {
            var appearance = luminosity == null ? "" :
                "      \"appearances\" : [ { \"appearance\" : \"luminosity\", \"value\" : \"" + luminosity + "\" } ],\n";
            return "    {\n" + appearance +
                   "      \"filename\" : \"" + file + "\",\n" +
                   "      \"idiom\" : \"universal\",\n" +
                   "      \"platform\" : \"ios\",\n" +
                   "      \"size\" : \"1024x1024\"\n    }";
        }
    }
}
