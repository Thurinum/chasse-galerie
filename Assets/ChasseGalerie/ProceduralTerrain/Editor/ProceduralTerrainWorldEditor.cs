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
            EditorGUILayout.HelpBox(
                "Enable Stream In Editor to build the runtime ring, LOD and points live around the play mode camera. Streamed objects are editor-only and are cleared when the toggle is turned off.",
                MessageType.Info);
        }
    }
}
