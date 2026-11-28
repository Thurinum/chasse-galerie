using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SolarHarmony.Config.Editor
{
    public static class ConfigMenuItems
    {
        [MenuItem("Solar Harmony/Config Registry/Rebuild Config Assets")]
        public static void Rebuild()
        {
            int created = 0;
            foreach (var registry in ConfigRegistrySync.FindAllRegistries())
            {
                int before = registry.Configs.Count;
                ConfigRegistrySync.EnsureSynced(registry, createMissingAssets: true);
                created += registry.Configs.Count - before;
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[ConfigRegistrySync] Rebuild done. Registry references updated, {created} new reference(s).");
        }

        [MenuItem("Solar Harmony/Config Registry/Prune Orphaned Config Assets")]
        public static void PruneOrphaned()
        {
            var configTypes = TypeCache.GetTypesWithAttribute<RegisterConfig>()
                .Where(t => typeof(ScriptableObject).IsAssignableFrom(t))
                .ToList();

            var orphanPaths = ConfigRegistrySync.FindAllRegistries()
                .Select(r => r.ConfigsFolder)
                .Distinct()
                .SelectMany(folder => AssetDatabase.FindAssets("t:ScriptableObject", new[] { folder }))
                .Select(guid => AssetDatabase.GUIDToAssetPath(guid))
                .Where(path => path.EndsWith(".asset"))
                .Where(path =>
                {
                    var obj = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
                    return obj == null || !configTypes.Contains(obj.GetType());
                })
                .ToList();

            if (orphanPaths.Count == 0)
            {
                Debug.Log("[ConfigRegistrySync] No orphaned config assets found.");
                return;
            }

            if (!EditorUtility.DisplayDialog("Prune orphaned config assets",
                $"Delete {orphanPaths.Count} config asset(s) whose class no longer has [RegisterConfig]?\n\n" +
                string.Join("\n", orphanPaths.Select(p => "  - " + p)),
                "Delete", "Cancel"))
            {
                return;
            }

            foreach (var path in orphanPaths)
            {
                AssetDatabase.DeleteAsset(path);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[ConfigRegistrySync] Deleted {orphanPaths.Count} orphaned config asset(s).");
        }
    }
}
