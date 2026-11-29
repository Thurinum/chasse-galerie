using UnityEditor;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain.Editor
{
    [CustomEditor(typeof(ProceduralTerrainWorld))]
    public sealed class ProceduralTerrainWorldEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Editor Preview", EditorStyles.boldLabel);

            using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
            {
                if (GUILayout.Button("Generate Preview Around Viewer"))
                    TerrainEditorPreviewBuilder.Generate((ProceduralTerrainWorld)target);

                if (GUILayout.Button("Clear Preview"))
                    TerrainEditorPreviewBuilder.ClearAll();
            }

            EditorGUILayout.HelpBox(
                "Preview objects are generated as unsaved editor-only scene objects around the viewer or Main Camera. They are cleared automatically when entering Play Mode.",
                MessageType.Info);
        }
    }
}
