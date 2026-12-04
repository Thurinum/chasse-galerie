using System;
using System.Reflection;
using SolarHarmony.Config;
using UnityEngine;
using Zenject;

namespace ChasseGalerie.Gameplay
{
    public sealed class ConfigInstaller : MonoInstaller
    {
        [SerializeField] private ConfigRegistry configRegistry;

        public override void InstallBindings()
        {
            var service = new ConfigService(
                configRegistry != null ? configRegistry.Configs : Array.Empty<ScriptableObject>());
            Container.Bind<ConfigService>().FromInstance(service).AsSingle().NonLazy();

            foreach (var config in service.Configs)
            {
                if (config == null)
                    continue;

                var attribute = config.GetType().GetCustomAttribute<RegisterConfig>();
                if (attribute?.EditorOnly == true)
                    continue;

                Container.Bind(config.GetType()).FromInstance(config).IfNotBound();
            }
        }
    }
}
