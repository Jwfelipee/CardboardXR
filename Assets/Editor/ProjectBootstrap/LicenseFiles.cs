using System.IO;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    // Copies THIRD_PARTY_NOTICES.md and LICENSE from the repository's root into Resources, where the
    // app's Licenses page reads them (CardboardXR.UI.LicenseText), so every build carries the current
    // ones. The copies are git-ignored: the root files are the ones to edit. Runs before Core is built
    // (StereoBuilder.BuildScenes).
    public static class LicenseFiles
    {
        const string Folder = "Assets/_Project/UI/Resources/Licenses";

        public static void Ensure()
        {
            StereoBuilder.EnsureFolder(Folder);
            Copy("THIRD_PARTY_NOTICES.md", "THIRD_PARTY_NOTICES.md");
            // A TextAsset needs an extension Unity knows.
            Copy("LICENSE", "LICENSE.txt");
        }

        static void Copy(string source, string name)
        {
            var root = Path.GetDirectoryName(Application.dataPath);
            var from = Path.Combine(root, source);
            var to = $"{Folder}/{name}";
            if (!File.Exists(from))
            {
                Debug.LogWarning($"[Build] No {source} at the repository's root; the Licenses page won't show it.");
                return;
            }
            var text = File.ReadAllText(from);
            // Rewritten only when it changed, so an unchanged file isn't imported again.
            if (File.Exists(to) && File.ReadAllText(to) == text)
                return;
            File.WriteAllText(to, text);
            AssetDatabase.ImportAsset(to, ImportAssetOptions.ForceSynchronousImport);
            Debug.Log($"[Build] Bundled {source} for the Licenses page");
        }
    }
}
