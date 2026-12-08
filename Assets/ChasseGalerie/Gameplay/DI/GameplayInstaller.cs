using ChasseGalerie.Gameplay.Audio;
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
            Container.Bind<AlcoholismComponent>().FromComponentInHierarchy().AsSingle();
            Container.Bind<CanoeDriver>().FromComponentInHierarchy().AsSingle();
            Container.Bind<FlockController>().FromComponentInHierarchy().AsSingle();
            Container.Bind<SoundAmbience>().FromComponentInHierarchy().AsSingle();
            Container.BindInterfacesAndSelfTo<PaddleAudio>().AsSingle().NonLazy();
            Container.BindInterfacesAndSelfTo<DrinkAudio>().AsSingle().NonLazy();
            Container.Bind<CanoeControlMode>()
                .FromMethod(ctx => new CanoeControlMode
                {
                    UseOars = !ctx.Container.Resolve<PlayerConfig>().UseDesktopControls
                })
                .AsSingle();
        }
    }
}
