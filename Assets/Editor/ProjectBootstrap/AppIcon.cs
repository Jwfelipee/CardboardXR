using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ProjectBootstrap
{
    // The app icon, from square 1024 px PNGs in Assets/_Project/Branding. AppIcon.png is the main one,
    // opaque: App Store Connect refuses an iOS build without an opaque 1024 px icon. It's the default
    // icon, which Android's launcher uses. On iOS the Xcode project's icon set is replaced after the
    // export with Apple's single-size set, which Xcode scales to every size itself, plus the optional
    // AppIcon-Dark.png (transparent background, for dark mode) and AppIcon-Tinted.png (grayscale on
    // black, for tinted home screens), which iPhones from iOS 18 show. Unity has no setting for those
    // two. Every build runs this, so a new icon only needs saving over the old file. The folder is
    // ignored by git: the icon belongs to whoever builds the app, and Tools/release_ios.sh copies it
    // into the clone it builds from.
    public class AppIcon : IPostprocessBuildWithReport
    {
        const string Folder = "Assets/_Project/Branding";
        public const string IconPath = Folder + "/AppIcon.png";
        const string DarkPath = Folder + "/AppIcon-Dark.png";
        const string TintedPath = Folder + "/AppIcon-Tinted.png";

        public int callbackOrder => 0;

        public static void Apply()
        {
            if (!File.Exists(IconPath))
            {
                Debug.LogWarning($"[Build] No app icon at {IconPath}: the app keeps Unity's default icon, " +
                                 "and App Store Connect will refuse the iOS build.");
                return;
            }

            // Full size and uncompressed, so the scaled icons come from the original pixels.
            var importer = (TextureImporter)AssetImporter.GetAtPath(IconPath);
            if (importer.mipmapEnabled || importer.npotScale != TextureImporterNPOTScale.None ||
                importer.alphaSource != TextureImporterAlphaSource.None ||
                importer.textureCompression != TextureImporterCompression.Uncompressed || importer.maxTextureSize < 1024)
            {
                importer.textureType = TextureImporterType.Default;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.alphaSource = TextureImporterAlphaSource.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = Mathf.Max(importer.maxTextureSize, 1024);
                importer.SaveAndReimport();
            }

            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (texture.width != 1024 || texture.height != 1024)
                Debug.LogWarning($"[Build] The app icon is {texture.width}x{texture.height}; App Store Connect wants 1024x1024.");
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { texture }, IconKind.Any);
            Debug.Log($"[Build] App icon from {IconPath}");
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
