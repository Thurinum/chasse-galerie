using Zenject;

namespace ChasseGalerie
{
    public sealed class CanoeInstaller : MonoInstaller
    {
        public override void InstallBindings()
        {
            Container.Bind<Canoe>().FromComponentInHierarchy().AsSingle();
            Container.Bind<ICanoeMotion>().To<Canoe>().FromResolve();
            Container.Bind<CanoeControlService>().FromComponentInHierarchy().AsSingle();
            Container.Bind<PlayerCharacter>().FromComponentInHierarchy().AsSingle();
            Container.Bind<IPlayerCharacter>().To<PlayerCharacter>().FromResolve();
        }
    }
}
