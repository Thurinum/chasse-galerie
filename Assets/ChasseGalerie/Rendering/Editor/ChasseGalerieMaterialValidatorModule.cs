using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ArtificeToolkit.Editor;
using ArtificeToolkit.Editor.Resources;
using UnityEditor;
using UnityEngine;

namespace ChasseGalerie.Rendering.Editor
{
    public sealed class ChasseGalerieMaterialValidatorModule : Artifice_ValidatorModule
    {
        public override string DisplayName { get; protected set; } = "[Materials] ChasseGalerie Lit Policy";

        public override bool DisplayOnFiltersList { get; protected set; } = true;

        public override bool OnFullScanOnly { get; protected set; } = true;

        public override IEnumerator ValidateCoroutine(List<GameObject> rootGameObjects)
        {
            var seen = new HashSet<int>();

            foreach (GameObject root in rootGameObjects)
            {
                if (root == null)
                    continue;

                foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    foreach (Material material in renderer.sharedMaterials)
                    {
                        if (material == null || !seen.Add(material.GetInstanceID()))
                            continue;

                        ValidateMaterial(material, DescribeSceneMaterial(material));
                    }
                }
            }

            int iteration = 0;
            string[] materialPaths = ChasseGalerieMaterialMigration.EnumerateEnforcedMaterialPaths()
                .Where(path => path.EndsWith(".mat", System.StringComparison.OrdinalIgnoreCase))
                .Distinct()
                .ToArray();

            foreach (string path in materialPaths)
            {
                if (++iteration % 100 == 0)
                    yield return null;

                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null || !seen.Add(material.GetInstanceID()))
                    continue;

                ValidateMaterial(material, path);
            }
        }

        void ValidateMaterial(Material material, string origin)
        {
            if (material == null || material.shader == null)
                return;

            if (ChasseGalerieMaterialMigration.IsReplaceableShader(material.shader))
            {
                ValidateBannedShader(material, origin);
                return;
            }

            if (material.shader.name != ChasseGalerieMaterialMigration.LitShaderName)
                return;

            if (material.IsKeywordEnabled("_NORMALMAP") && material.GetTexture("_BumpMap") == null)
            {
                Material captured = material;
                Logs.Add(new Artifice_Validator.ValidatorLog(
                    Artifice_SCR_CommonResourcesHolder.instance.WarningIcon,
                    "Normal mapping is enabled but no normal map is assigned.",
                    LogType.Warning,
                    GetType(),
                    material,
                    origin,
                    true,
                    () =>
                    {
                        ChasseGalerieMaterialMigration.SyncKeywords(captured);
                        EditorUtility.SetDirty(captured);
                        AssetDatabase.SaveAssets();
                    }));
            }
        }

        void ValidateBannedShader(Material material, string origin)
        {
            string assetPath = AssetDatabase.GetAssetPath(material);
            bool embedded = ChasseGalerieMaterialMigration.IsEmbedded(material);
            bool persistent = !embedded &&
                !string.IsNullOrEmpty(assetPath) &&
                assetPath.EndsWith(".mat", System.StringComparison.OrdinalIgnoreCase);
            bool transparent = ChasseGalerieMaterialMigration.IsTransparent(material);
            bool fixable = persistent && !transparent;

            string reason = embedded
                ? $" The material is embedded in '{assetPath}'; extract it to a .mat asset and assign that instead."
                : transparent
                    ? $" The material is transparent, which '{ChasseGalerieMaterialMigration.LitShaderName}' does not support."
                    : persistent
                        ? " Replace it with the custom lit shader."
                        : " Assign a .mat asset using the custom lit shader.";

            Material captured = material;
            Logs.Add(new Artifice_Validator.ValidatorLog(
                fixable
                    ? Artifice_SCR_CommonResourcesHolder.instance.WarningIcon
                    : Artifice_SCR_CommonResourcesHolder.instance.ErrorIcon,
                $"Uses banned shader '{material.shader.name}'." + reason,
                fixable ? LogType.Warning : LogType.Error,
                GetType(),
                material,
                origin,
                fixable,
                fixable
                    ? () =>
                    {
                        ChasseGalerieMaterialMigration.Convert(captured);
                        AssetDatabase.SaveAssets();
                    }
                    : null));
        }

        static string DescribeSceneMaterial(Material material)
        {
            string assetPath = AssetDatabase.GetAssetPath(material);
            return string.IsNullOrEmpty(assetPath) ? "Scene" : assetPath;
        }
    }
}
