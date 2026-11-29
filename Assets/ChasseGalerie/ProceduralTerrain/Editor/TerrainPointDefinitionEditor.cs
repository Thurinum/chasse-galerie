using UnityEditor;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain.Editor
{
    [CustomEditor(typeof(TerrainPointDefinition))]
    public sealed class TerrainPointDefinitionEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var definition = (TerrainPointDefinition)target;

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Impostor", EditorStyles.boldLabel);

            if (definition.ImpostorTexture != null)
            {
                var preview = AssetPreview.GetAssetPreview(definition.ImpostorTexture);
                if (preview != null)
                    GUILayout.Label(preview, GUILayout.Width(96f), GUILayout.Height(96f));
            }
            else
            {
                EditorGUILayout.HelpBox("No impostor baked yet. Distant points will render as meshes for this definition.", MessageType.Info);
            }

            using (new EditorGUI.DisabledScope(definition.Mesh == null))
            {
                if (GUILayout.Button("Generate Impostor"))
                {
                    var texture = TerrainImpostorBaker.BakeAndSave(definition);
                    if (texture != null)
                    {
                        serializedObject.Update();
                        EditorUtility.SetDirty(definition);
                        AssetDatabase.SaveAssets();
                        AssetDatabase.Refresh();
                    }
                }
            }

            if (definition.Mesh == null)
                EditorGUILayout.HelpBox("Assign a mesh before baking an impostor.", MessageType.Warning);
        }
    }
}
