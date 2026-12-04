using Zenject;

namespace ChasseGalerie
{
    public sealed class CanoeInstaller : MonoInstaller
    {
        public override void InstallBindings()
        {
            Container.Bind<CanoeMotion>().FromComponentInHierarchy().AsSingle();
            Container.Bind<CanoeControlService>().FromComponentInHierarchy().AsSingle();
        }
    }
}
