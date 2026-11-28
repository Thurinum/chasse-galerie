using System.Linq;
using UnityEditor;

namespace SolarHarmony.Config.Editor
{
    /// <summary>
    /// Drives ConfigRegistrySync when script files change (the reliable trigger with
    /// Domain Reload OFF, since [DidReloadScripts] does not re-fire after compiles).
    /// </summary>
    public class ConfigAssetPostprocessor : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            bool anyScriptChanged =
                importedAssets.Any(p => p.EndsWith(".cs")) ||
                deletedAssets.Any(p => p.EndsWith(".cs")) ||
                movedAssets.Any(p => p.EndsWith(".cs"));

            if (!anyScriptChanged)
                return;

            foreach (var registry in ConfigRegistrySync.FindAllRegistries())
            {
                ConfigRegistrySync.EnsureSynced(registry, createMissingAssets: true);
            }
        }
    }
}
