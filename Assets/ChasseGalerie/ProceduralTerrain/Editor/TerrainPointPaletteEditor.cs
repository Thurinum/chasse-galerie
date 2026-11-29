using UnityEditor;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain.Editor
{
    [CustomEditor(typeof(TerrainPointPalette))]
    public sealed class TerrainPointPaletteEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var palette = (TerrainPointPalette)target;
            var total = 0f;
            for (var i = 0; i < palette.TypeRules.Count; i++)
                total += palette.TypeRules[i].baseProbability;

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField($"Base probability sum: {total:0.###}", EditorStyles.boldLabel);

            if (Mathf.Abs(total - 1f) > 0.001f)
                EditorGUILayout.HelpBox("Base probabilities should sum to 1. They are normalized when the palette is used.", MessageType.Warning);

            if (GUILayout.Button("Normalize Probabilities"))
            {
                Undo.RecordObject(palette, "Normalize Terrain Point Probabilities");
                palette.NormalizeProbabilities();
                EditorUtility.SetDirty(palette);
            }

            if (GUILayout.Button("Ensure All Point Types"))
            {
                Undo.RecordObject(palette, "Ensure Terrain Point Types");
                palette.EnsureAllTypes();
                EditorUtility.SetDirty(palette);
            }
        }
    }
}
