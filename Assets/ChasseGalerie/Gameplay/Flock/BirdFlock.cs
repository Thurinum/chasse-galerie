using System.Collections.Generic;

namespace ChasseGalerie.Gameplay.Flock
{
    public sealed class BirdFlock
    {
        public readonly List<FlyingObstacle> Birds = new List<FlyingObstacle>();

        public void Remove(FlyingObstacle bird)
        {
            Birds.Remove(bird);
        }
    }
}
