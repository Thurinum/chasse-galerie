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
                if (GUILayout.Button("Generate Preview Around Play Camera"))
                    TerrainEditorPreviewBuilder.Generate((ProceduralTerrainWorld)target);

                if (GUILayout.Button("Clear Preview"))
                    TerrainEditorPreviewBuilder.ClearAll();
            }

            EditorGUILayout.HelpBox(
                "Builds the runtime ring once around the play mode camera (world viewer), using the same height maps, LOD and points as play mode. Nothing is saved into the scene, and the preview clears when entering Play Mode.",
                MessageType.Info);
        }
    }
}
