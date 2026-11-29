using Zenject;

namespace ChasseGalerie.Gameplay
{
    public sealed class GameplayInstaller : MonoInstaller
    {
        public override void InstallBindings()
        {
            Container.Bind<TimeOfDayController>().FromComponentInHierarchy().AsSingle();
            Container.Bind<ScreenFader>().FromComponentInHierarchy().AsSingle();
            Container.Bind<GameLoopService>().FromComponentInHierarchy().AsSingle();
            Container.Bind<CanoeCrashSequence>().FromComponentInHierarchy().AsSingle();
            Container.Bind<CandleBurn>().FromComponentInHierarchy().AsSingle();
            Container.Bind<GoalVolume>().FromComponentInHierarchy().AsSingle();
            Container.Bind<PlayerCharacter>().FromComponentInHierarchy().AsSingle();
            Container.Bind<IPlayerCharacter>().To<PlayerCharacter>().FromResolve();
        }
    }
}
