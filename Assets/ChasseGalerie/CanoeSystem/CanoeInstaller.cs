using Zenject;

namespace ChasseGalerie
{
    public sealed class CanoeInstaller : MonoInstaller
    {
        public override void InstallBindings()
        {
            Container.Bind<CanoePropulsion>().AsSingle();
            Container.Bind<CanoeAttitude>().AsSingle();
            Container.Bind<CanoeFlight>().AsSingle();
            Container.Bind<OarController>().AsSingle();
            Container.Bind<Alcoholism>().AsSingle();
        }
    }
}
