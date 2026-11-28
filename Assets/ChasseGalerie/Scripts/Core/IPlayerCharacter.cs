using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ChasseGalerie
{
    public interface IPlayerCharacter
    {
        Transform Head { get; }
        void SendHaptic(IXRInteractor interactor, float amplitude, float duration);
    }
}
