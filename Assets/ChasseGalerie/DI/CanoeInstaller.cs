using Zenject;

namespace ChasseGalerie
{
    public sealed class CanoeInstaller : MonoInstaller
    {
        public override void InstallBindings()
        {
            Container.Bind<Canoe>().FromComponentInHierarchy().AsSingle();
            Container.Bind<ICanoeMotion>().To<Canoe>().FromResolve();
            Container.Bind<CanoeFlight>().FromComponentInHierarchy().AsSingle();
            Container.Bind<ICanoePropulsion>().To<CanoeFlight>().FromResolve();
            Container.Bind<PlayerCharacter>().FromComponentInHierarchy().AsSingle();
            Container.Bind<IPlayerCharacter>().To<PlayerCharacter>().FromResolve();
        }
    }
}
