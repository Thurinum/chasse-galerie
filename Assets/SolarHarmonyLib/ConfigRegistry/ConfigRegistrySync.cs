#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SolarHarmony.Config
{
    /// <summary>
    /// Keeps [RegisterConfig] ScriptableObject assets and the ConfigRegistry asset in sync.
    ///
    /// Auto-discovery contract (see AGENTS.md): "DO NOT manually add configs to the asset."
    /// - New [RegisterConfig] classes get a ScriptableObject asset created automatically.
    /// - Renamed classes keep their data: after a class rename Unity still resolves the
    ///   asset's script by GUID, so the file keeps its old name but its type already matches.
    ///   The file is renamed to match the new type name instead of creating a fresh asset.
    /// - Assets whose class no longer has [RegisterConfig] are removed from the registry,
    ///   but their files are NEVER deleted - data is preserved for manual recovery.
    ///
    /// Trigger notes (Domain Reload is OFF in this project): [DidReloadScripts] and
    /// [InitializeOnLoad] do not re-fire after a compile, so sync is driven from
    /// AssetPostprocessor.OnPostprocessAllAssets (new .cs imported) + OnValidate on the
    /// registry + explicit menu items, never from a domain-reload callback.
    /// </summary>
    public static class ConfigRegistrySync
    {
        public const string DefaultConfigsFolder = "Assets/_ShapeTheStateAssets/Settings/Configs";

        private static bool _isSyncing;
        private static string _cachedRegistryPath;
        private static ConfigRegistry _cachedRegistry;

        /// <summary>The project's config registry asset. The reference is cached; the asset
        /// database is only re-scanned when the cached reference was destroyed (reimport /
        /// deletion), so repeated calls never re-scan.</summary>
        public static ConfigRegistry FindRegistry()
        {
            if (_cachedRegistry != null)
                return _cachedRegistry;

            if (!string.IsNullOrEmpty(_cachedRegistryPath))
            {
                var registry = AssetDatabase.LoadAssetAtPath<ConfigRegistry>(_cachedRegistryPath);
                if (registry != null)
                {
                    _cachedRegistry = registry;
                    return registry;
                }
            }

            foreach (var registry in FindAllRegistries())
            {
                _cachedRegistry = registry;
                _cachedRegistryPath = AssetDatabase.GetAssetPath(registry);
                return registry;
            }
            return null;
        }

        public static IEnumerable<ConfigRegistry> FindAllRegistries()
        {
            var guids = AssetDatabase.FindAssets("t:ConfigRegistry");
            foreach (var guid in guids)
            {
                var registry = AssetDatabase.LoadAssetAtPath<ConfigRegistry>(AssetDatabase.GUIDToAssetPath(guid));
                if (registry != null)
                    yield return registry;
            }
        }

        /// <summary>Editor shortcut: typed, cached access to a registered config asset.
        /// Renames of the config class never break this - the registry holds references.</summary>
        public static T GetConfig<T>() where T : ScriptableObject
        {
            return FindRegistry()?.Get<T>();
        }

        public static void EnsureSynced(ConfigRegistry registry, bool createMissingAssets)
        {
            if (_isSyncing || registry == null)
                return;

            var configTypes = TypeCache.GetTypesWithAttribute<RegisterConfig>()
                .Where(t => !t.IsAbstract && !t.IsGenericType && typeof(ScriptableObject).IsAssignableFrom(t))
                .ToList();

            _isSyncing = true;
            try
            {
                bool changed = false;

                foreach (var type in configTypes)
                {
                    var asset = FindOrCreateAsset(registry, type, createMissingAssets);
                    if (asset != null && !registry.Configs.Contains(asset))
                    {
                        registry.Configs.Add(asset);
                        changed = true;
                    }
                }

                for (int i = registry.Configs.Count - 1; i >= 0; i--)
                {
                    var config = registry.Configs[i];
                    if (config == null || !Attribute.IsDefined(config.GetType(), typeof(RegisterConfig)))
                    {
                        registry.Configs.RemoveAt(i);
                        changed = true;
                    }
                }

                if (changed)
                {
                    registry.ResetCache();
                    EditorUtility.SetDirty(registry);
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[ConfigRegistrySync] Failed to sync {registry.name}: {e.Message}");
            }
            finally
            {
                _isSyncing = false;
            }
        }

        private static ScriptableObject FindOrCreateAsset(ConfigRegistry registry, Type type, bool createMissingAssets)
        {
            string folder = registry != null && !string.IsNullOrEmpty(registry.ConfigsFolder)
                ? registry.ConfigsFolder
                : DefaultConfigsFolder;

            string assetPath = $"{folder}/{type.Name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<ScriptableObject>(assetPath);
            if (existing != null)
                return existing;

            // Rename migration: a class rename leaves the asset under its old file name while
            // its type (script GUID) now matches. Rename the file to the convention so the
            // path-based lookup stays valid and no data is lost.
            var stray = FindRegisteredAssetOfType(registry, type) ?? FindAssetOfTypeInFolder(folder, type);
            if (stray != null)
            {
                string result = AssetDatabase.RenameAsset(AssetDatabase.GetAssetPath(stray), type.Name);
                if (!string.IsNullOrEmpty(result))
                    return stray;
            }

            if (!createMissingAssets)
                return null;

            EnsureFolder(folder);

            ScriptableObject instance;
            try
            {
                instance = ScriptableObject.CreateInstance(type);
            }
            catch (Exception e)
            {
                Debug.LogError($"[ConfigRegistrySync] Failed to create instance of {type}: {e.Message}");
                return null;
            }

            AssetDatabase.CreateAsset(instance, assetPath);
            return instance;
        }

        private static ScriptableObject FindRegisteredAssetOfType(ConfigRegistry registry, Type type)
        {
            if (registry == null)
                return null;

            foreach (var config in registry.Configs)
            {
                if (config != null && config.GetType() == type)
                    return config;
            }
            return null;
        }

        private static ScriptableObject FindAssetOfTypeInFolder(string folder, Type type)
        {
            var guids = AssetDatabase.FindAssets("t:ScriptableObject", new[] { folder });
            foreach (var guid in guids)
            {
                var obj = AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (obj != null && obj.GetType() == type)
                    return obj;
            }
            return null;
        }

        internal static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
                return;

            int lastSlash = folderPath.LastIndexOf('/');
            string parent = folderPath.Substring(0, lastSlash);
            string leaf = folderPath.Substring(lastSlash + 1);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
#endif
