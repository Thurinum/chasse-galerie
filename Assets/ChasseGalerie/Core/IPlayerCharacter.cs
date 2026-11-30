using UnityEngine;

namespace ChasseGalerie
{
    public interface IPlayerCharacter
    {
        Transform Head { get; }
        void Recenter();
        void Look(float yawDegrees, float pitchDegrees);
    }
}
