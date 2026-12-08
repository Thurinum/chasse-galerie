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
            EditorGUILayout.LabelField("Far LODs", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Generates decimated copies of the base mesh and assigns them as far LODs. Set the last LOD distance to 0 so the last mesh is used at any distance.",
                MessageType.None);

            using (new EditorGUI.DisabledScope(definition.BaseMesh == null))
            {
                if (GUILayout.Button("Generate Far LODs"))
                {
                    var meshes = TerrainMeshLodBaker.BakeAndAssign(
                        definition,
                        new[] { 0.5f, 0.2f },
                        new[] { 160f, 380f, 0f });
                    if (meshes != null)
                    {
                        serializedObject.Update();
                        EditorUtility.SetDirty(definition);
                        AssetDatabase.SaveAssets();
                    }
                }
            }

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
