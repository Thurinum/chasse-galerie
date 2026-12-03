using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChasseGalerie.Rendering.Editor
{
    public sealed class ChasseGalerieLitShaderGUI : ShaderGUI
    {
        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            base.OnGUI(materialEditor, properties);

            bool missingNormalMap = false;

            foreach (Object target in materialEditor.targets)
            {
                if (target is not Material material)
                    continue;

                if (material.shader == null ||
                    material.shader.name != ChasseGalerieMaterialMigration.LitShaderName)
                    continue;

                ChasseGalerieMaterialMigration.SyncKeywords(material);

                if (material.GetFloat("_NormalMapToggle") > 0.5f && material.GetTexture("_BumpMap") == null)
                    missingNormalMap = true;
            }

            if (missingNormalMap)
            {
                EditorGUILayout.HelpBox(
                    "Use Normals is on but no normal map is assigned. Normal mapping is disabled until a texture is set.",
                    MessageType.Info);
            }
        }
    }
}
