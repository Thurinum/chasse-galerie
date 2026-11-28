using System;
using System.Collections.Generic;
using UnityEngine;

namespace SolarHarmony.Config
{
    /// <summary>
    /// The single asset that references every registered [RegisterConfig] config asset.
    /// Plain data, NOT a Zenject installer: runtime binding happens through
    /// <see cref="ConfigService"/>, created and bound NonLazy by the main project installer.
    /// </summary>
    [CreateAssetMenu(fileName = "GameConfig", menuName = "Solar Harmony/Game Config")]
    public class ConfigRegistry : ScriptableObject
    {
        [Tooltip("References to one ScriptableObject asset per [RegisterConfig] class. Auto-synced by ConfigRegistrySync; do not edit manually.")]
        public List<ScriptableObject> Configs = new();

        [SerializeField]
        [Tooltip("Folder under Assets/ where per-config ScriptableObject assets are auto-created.")]
        private string _configsFolder = "Assets/_ShapeTheStateAssets/Settings/Configs";

        public string ConfigsFolder => _configsFolder;

        [NonSerialized]
        private Dictionary<Type, ScriptableObject> _byTypeCache;

        /// <summary>Typed, cached lookup. Never touches the asset database.</summary>
        public T Get<T>() where T : ScriptableObject => Get(typeof(T)) as T;

        public ScriptableObject Get(Type type)
        {
            EnsureCache();
            _byTypeCache.TryGetValue(type, out var config);
            return config;
        }

        private void EnsureCache()
        {
            if (_byTypeCache != null)
                return;

            _byTypeCache = new Dictionary<Type, ScriptableObject>();
            foreach (var config in Configs)
            {
                if (config != null)
                    _byTypeCache[config.GetType()] = config;
            }
        }

        internal void ResetCache() => _byTypeCache = null;

        private void OnValidate()
        {
#if UNITY_EDITOR
            ConfigRegistrySync.EnsureSynced(this, createMissingAssets: false);
            ResetCache();
#endif
        }
    }
}
