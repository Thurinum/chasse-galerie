using System;
using System.Collections.Generic;
using UnityEngine;

namespace SolarHarmony.Config
{
    /// <summary>
    /// Holds every registered config instance for the runtime. Created and bound NonLazy
    /// by the main project installer, which also binds each config type FromInstance.
    /// Instances are cached at construction - no asset loading happens on access.
    /// </summary>
    public sealed class ConfigService
    {
        private readonly Dictionary<Type, ScriptableObject> _byType;

        public IReadOnlyList<ScriptableObject> Configs { get; }

        public ConfigService(IEnumerable<ScriptableObject> configs)
        {
            Configs = new List<ScriptableObject>(configs);
            _byType = new Dictionary<Type, ScriptableObject>(Configs.Count);
            foreach (var config in Configs)
            {
                if (config != null)
                    _byType[config.GetType()] = config;
            }
        }

        public T Get<T>() where T : ScriptableObject => Get(typeof(T)) as T;

        public ScriptableObject Get(Type type)
        {
            _byType.TryGetValue(type, out var config);
            return config;
        }
    }
}
