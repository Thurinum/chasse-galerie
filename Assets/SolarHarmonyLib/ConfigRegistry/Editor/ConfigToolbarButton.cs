using UnityEditor;
using UnityEditor.Toolbars;

namespace SolarHarmony.Config.Editor
{
    public static class GameConfigToolbarButton
    {
        [MainToolbarElement("Solar Harmony/Config Registry", defaultDockPosition = MainToolbarDockPosition.Left)]
        private static MainToolbarElement CreateAnalysisWindowsBar()
        {
            var entry = new MainToolbarContent("⚙ Config Editor", "Open the game config installer asset");
            return new MainToolbarButton(entry, OpenGameSettings);
        }
        
        private static void OpenGameSettings()
        {
            var registry = ConfigRegistrySync.FindRegistry();
            if (registry != null)
            {
                Selection.activeObject = registry;
                EditorGUIUtility.PingObject(registry);
            }
            else
            {
                UnityEngine.Debug.LogWarning("No ConfigRegistry asset found in the project.");
            }
        }
    }
}
