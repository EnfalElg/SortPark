using System;
using UnityEditor;

namespace BallSort.EditorTools
{
    /// <summary>
    /// Keeps the level catalog in step with Assets/Levels. The catalog refers to each level by its asset GUID, so
    /// replacing a level file together with a new .meta (as copying files in from outside Unity often does) breaks
    /// the reference even though the file name is the same. Whenever an sp_level file is added, replaced, moved or
    /// deleted, this runs the same Rebuild Level Catalog the menu does. It never touches the level files.
    /// </summary>
    internal sealed class LevelCatalogAutoRebuild : AssetPostprocessor
    {
        private static bool scheduled;

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (scheduled) return;
            if (!(AnyLevel(imported) || AnyLevel(deleted) || AnyLevel(moved) || AnyLevel(movedFrom))) return;
            // Only maintain an existing catalog; creating one is the setup tool's job.
            if (AssetDatabase.LoadAssetAtPath<LevelCatalog>(OnboardingSetup.CatalogPath) == null) return;

            scheduled = true;
            EditorApplication.delayCall += () =>
            {
                scheduled = false;
                LevelCatalog catalog = OnboardingSetup.RebuildCatalog();
                UnityEngine.Debug.Log($"[Level Catalog] Level files changed in {LevelCatalog.LevelsFolder}; catalog rebuilt ({catalog.Entries.Count} levels).");
            };
        }

        private static bool AnyLevel(string[] paths)
        {
            foreach (string path in paths)
            {
                if (!path.StartsWith(LevelCatalog.LevelsFolder + "/", StringComparison.OrdinalIgnoreCase)) continue;
                if (LevelCatalog.TryParseNumber(System.IO.Path.GetFileName(path), out _)) return true;
            }
            return false;
        }
    }
}
