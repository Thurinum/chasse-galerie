using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ChasseGalerie.Rendering.Editor
{
    public static class ChasseGalerieMaterialMigration
    {
        public const string LitShaderName = "ChasseGalerie/Lit";
        const string LitShaderPath = "Assets/ChasseGalerie/Rendering/Runtime/Resources/ChasseGalerieLit.shader";
        public const string AutoConvertPref = "ChasseGalerie.Materials.AutoConvert";

        static readonly string[] ReplacedShaderNames =
        {
            "Universal Render Pipeline/Lit",
            "Universal Render Pipeline/Simple Lit",
            "Universal Render Pipeline/Autodesk Interactive/AutodeskInteractive",
            "Universal Render Pipeline/Autodesk Interactive/AutodeskInteractiveTransparent",
            "Universal Render Pipeline/Autodesk Interactive/AutodeskInteractiveMasked"
        };

        static readonly string[] EnforcedRoots =
        {
            "Assets/_ChasseGalerie",
            "Assets/AssetStore"
        };

        static readonly string[] IgnoredRoots =
        {
            "Assets/Samples",
            "Assets/VRTemplateAssets",
            "Assets/TextMesh Pro",
            "Packages",
            "Library"
        };

        static readonly string[] TransparentKeywords =
        {
            "_SURFACE_TYPE_TRANSPARENT",
            "_ALPHAPREMULTIPLY_ON",
            "_ALPHAMODULATE_ON"
        };

        static readonly string[] ModelExtensions =
        {
            ".fbx",
            ".obj",
            ".blend",
            ".gltf",
            ".glb",
            ".dae",
            ".3ds"
        };

        public static Shader CustomLitShader =>
            Shader.Find(LitShaderName) ?? AssetDatabase.LoadAssetAtPath<Shader>(LitShaderPath);

        public static bool IsReplaceableShader(Shader shader) =>
            shader != null && Array.IndexOf(ReplacedShaderNames, shader.name) >= 0;

        public static bool IsEnforcedPath(string path)
        {
            if (string.IsNullOrEmpty(path))
                return false;

            foreach (string ignored in IgnoredRoots)
            {
                if (path.StartsWith(ignored, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            foreach (string root in EnforcedRoots)
            {
                if (path.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        public static bool IsModelPath(string path)
        {
            if (string.IsNullOrEmpty(path))
                return false;

            string extension = System.IO.Path.GetExtension(path);
            return ModelExtensions.Any(e => string.Equals(e, extension, StringComparison.OrdinalIgnoreCase));
        }

        public static bool IsEmbedded(Material material) =>
            material != null && AssetDatabase.IsSubAsset(material);

        public static IEnumerable<string> EnumerateEnforcedMaterialPaths()
        {
            foreach (string root in EnforcedRoots)
            {
                if (!AssetDatabase.IsValidFolder(root))
                    continue;

                foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { root }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (IsEnforcedPath(path))
                        yield return path;
                }
            }
        }

        public static bool IsTransparent(Material material)
        {
            if (material.HasProperty("_Surface") && material.GetFloat("_Surface") > 0.5f)
                return true;

            foreach (string keyword in TransparentKeywords)
            {
                if (material.IsKeywordEnabled(keyword))
                    return true;
            }

            return false;
        }

        public static bool Convert(Material material)
        {
            if (material == null || !IsReplaceableShader(material.shader))
                return false;

            Shader target = CustomLitShader;
            if (target == null)
            {
                Debug.LogError($"Cannot convert '{material.name}': shader '{LitShaderName}' was not found.", material);
                return false;
            }

            if (IsTransparent(material))
            {
                Debug.LogWarning(
                    $"Skipped '{material.name}': '{material.shader.name}' is transparent, which '{LitShaderName}' does not support.",
                    material);
                return false;
            }

            string baseProperty = GetBaseTextureProperty(material);
            Texture baseMap = Textured(material, baseProperty) ? material.GetTexture(baseProperty) : null;
            Vector2 baseScale = baseProperty != null ? material.GetTextureScale(baseProperty) : Vector2.one;
            Vector2 baseOffset = baseProperty != null ? material.GetTextureOffset(baseProperty) : Vector2.zero;

            if (material.HasProperty("_UvTiling"))
            {
                Vector4 tiling = material.GetVector("_UvTiling");
                baseScale = new Vector2(tiling.x, tiling.y);
            }

            if (material.HasProperty("_UvOffset"))
            {
                Vector4 offset = material.GetVector("_UvOffset");
                baseOffset = new Vector2(offset.x, offset.y);
            }

            Color baseColor = ColorOf(material, "_BaseColor", ColorOf(material, "_Color", Color.white));
            float metallic = FloatOf(material, "_Metallic", 0f);
            float smoothness = material.HasProperty("_Smoothness")
                ? material.GetFloat("_Smoothness")
                : FloatOf(material, "_Glossiness", 0.5f);
            bool alphaClip = material.IsKeywordEnabled("_ALPHATEST_ON") || FloatOf(material, "_AlphaClip", 0f) > 0.5f;
            float cutoff = FloatOf(material, "_Cutoff", 0.5f);
            float cull = FloatOf(material, "_Cull", 2f);

            Texture bumpMap = TextureOf(material, "_BumpMap");
            bool normalsEnabled = bumpMap != null &&
                (material.HasProperty("_UseNormalMap") ? material.GetFloat("_UseNormalMap") > 0.5f : true);
            float bumpScale = FloatOf(material, "_BumpScale", 1f);

            bool emissive = material.IsKeywordEnabled("_EMISSION") ||
                (material.HasProperty("_UseEmissiveMap") && material.GetFloat("_UseEmissiveMap") > 0.5f);
            Color emissionColor = emissive ? ColorOf(material, "_EmissionColor", Color.black) : Color.black;
            Texture emissionMap = emissive ? TextureOf(material, "_EmissionMap") : null;

            material.shader = target;
            material.shaderKeywords = Array.Empty<string>();
            material.SetTexture("_BaseMap", baseMap);
            material.SetTextureScale("_BaseMap", baseScale);
            material.SetTextureOffset("_BaseMap", baseOffset);
            material.SetColor("_BaseColor", baseColor);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Cutoff", cutoff);
            material.SetFloat("_AlphaClip", alphaClip ? 1f : 0f);
            material.SetFloat("_Cull", cull);
            material.SetFloat("_BumpScale", bumpScale);
            material.SetTexture("_BumpMap", normalsEnabled ? bumpMap : null);
            material.SetFloat("_NormalMapToggle", normalsEnabled ? 1f : 0f);
            material.SetColor("_EmissionColor", emissionColor);
            material.SetTexture("_EmissionMap", emissionMap);
            material.renderQueue = alphaClip ? (int)RenderQueue.AlphaTest : -1;

            SetKeyword(material, "_ALPHATEST_ON", alphaClip);
            SetKeyword(material, "_NORMALMAP", normalsEnabled);
            EditorUtility.SetDirty(material);

            Debug.Log($"Converted '{material.name}' to {LitShaderName}.", material);
            return true;
        }

        public static bool SyncKeywords(Material material)
        {
            if (material == null || material.shader == null || material.shader.name != LitShaderName)
                return false;

            bool alphaClip = material.HasProperty("_AlphaClip") && material.GetFloat("_AlphaClip") > 0.5f;
            bool useNormals = material.HasProperty("_NormalMapToggle") &&
                material.GetFloat("_NormalMapToggle") > 0.5f &&
                material.HasProperty("_BumpMap") &&
                material.GetTexture("_BumpMap") != null;

            bool alphaChanged = SetKeyword(material, "_ALPHATEST_ON", alphaClip);
            bool normalChanged = SetKeyword(material, "_NORMALMAP", useNormals);
            return alphaChanged || normalChanged;
        }

        [MenuItem("Tools/Chasse Galerie/Materials/Convert Selection To ChasseGalerie Lit")]
        static void ConvertSelection()
        {
            Material[] materials = Selection.objects.OfType<Material>().Distinct().ToArray();
            if (materials.Length == 0)
            {
                Debug.LogWarning("Select one or more materials first.");
                return;
            }

            int converted = 0;
            int skipped = 0;

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (Material material in materials)
                {
                    if (Convert(material))
                        converted++;
                    else
                        skipped++;
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.SaveAssets();
            }

            Debug.Log($"Chasse Galerie material conversion: {converted} converted, {skipped} skipped.");
        }

        [MenuItem("Tools/Chasse Galerie/Materials/Convert All Game And AssetStore Materials")]
        static void ConvertAll()
        {
            string[] paths = EnumerateEnforcedMaterialPaths()
                .Where(path => path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase))
                .Distinct()
                .ToArray();

            int converted = 0;
            int skipped = 0;
            int untouched = 0;

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string path in paths)
                {
                    Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (material == null || !IsReplaceableShader(material.shader))
                    {
                        untouched++;
                        continue;
                    }

                    if (Convert(material))
                        converted++;
                    else
                        skipped++;
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.SaveAssets();
            }

            Debug.Log(
                $"Chasse Galerie material conversion: {converted} converted, {skipped} skipped, {untouched} already custom or unrelated.");
        }

        [MenuItem("Tools/Chasse Galerie/Materials/Sanitise Normal Map Keywords")]
        static void SanitiseAll()
        {
            int fixedMaterials = 0;

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string guid in AssetDatabase.FindAssets("t:Material"))
                {
                    Material material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                    if (material == null || material.shader == null || material.shader.name != LitShaderName)
                        continue;

                    if (SyncKeywords(material))
                        fixedMaterials++;
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.SaveAssets();
            }

            Debug.Log($"Sanitised {fixedMaterials} material(s) with stale keyword state.");
        }

        [MenuItem("Tools/Chasse Galerie/Materials/Open Artifice Material Validator")]
        static void OpenValidator()
        {
            ArtificeToolkit.Editor.Artifice_EditorWindow_Validator.OpenWindow();
            ArtificeToolkit.Editor.Artifice_Validator.Instance.RefreshLogs();
        }

        [MenuItem("Tools/Chasse Galerie/Materials/Auto-convert URP Lit On Import")]
        static void ToggleAutoConvert()
        {
            EditorPrefs.SetBool(AutoConvertPref, !EditorPrefs.GetBool(AutoConvertPref, true));
        }

        [MenuItem("Tools/Chasse Galerie/Materials/Auto-convert URP Lit On Import", true)]
        static bool ToggleAutoConvertValidate()
        {
            Menu.SetChecked("Tools/Chasse Galerie/Materials/Auto-convert URP Lit On Import",
                EditorPrefs.GetBool(AutoConvertPref, true));
            return true;
        }

        static bool SetKeyword(Material material, string keyword, bool state)
        {
            if (material.IsKeywordEnabled(keyword) == state)
                return false;

            if (state)
                material.EnableKeyword(keyword);
            else
                material.DisableKeyword(keyword);

            return true;
        }

        static string GetBaseTextureProperty(Material material)
        {
            if (material.HasProperty("_BaseMap"))
                return "_BaseMap";

            if (material.HasProperty("_MainTex"))
                return "_MainTex";

            return null;
        }

        static bool Textured(Material material, string property) =>
            property != null && material.HasProperty(property);

        static Texture TextureOf(Material material, string property) =>
            material.HasProperty(property) ? material.GetTexture(property) : null;

        static float FloatOf(Material material, string property, float fallback) =>
            material.HasProperty(property) ? material.GetFloat(property) : fallback;

        static Color ColorOf(Material material, string property, Color fallback) =>
            material.HasProperty(property) ? material.GetColor(property) : fallback;
    }

    public sealed class ChasseGalerieMaterialPolicy : AssetPostprocessor
    {
        static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths,
            bool didDomainReload)
        {
            if (didDomainReload)
                return;

            if (!EditorPrefs.GetBool(ChasseGalerieMaterialMigration.AutoConvertPref, true))
                return;

            bool changed = false;

            foreach (string path in importedAssets)
            {
                if (!path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (!ChasseGalerieMaterialMigration.IsEnforcedPath(path))
                    continue;

                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null || material.shader == null)
                    continue;

                if (material.shader.name == ChasseGalerieMaterialMigration.LitShaderName)
                {
                    if (ChasseGalerieMaterialMigration.SyncKeywords(material))
                        changed = true;

                    continue;
                }

                if (!ChasseGalerieMaterialMigration.IsReplaceableShader(material.shader))
                    continue;

                if (ChasseGalerieMaterialMigration.Convert(material))
                    changed = true;
            }

            if (changed)
                AssetDatabase.SaveAssets();
        }
    }
}
