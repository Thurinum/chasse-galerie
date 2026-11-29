using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ChasseGalerie
{
    public sealed class PlayerCharacter : MonoBehaviour, IPlayerCharacter
    {
        private Camera _headCamera;

        public Transform Head => _headCamera != null ? _headCamera.transform : transform;

        private void Awake()
        {
            _headCamera = GetComponentInChildren<Camera>();
        }

        public void SendHaptic(IXRInteractor interactor, float amplitude, float duration)
        {
            if (interactor is XRBaseInputInteractor inputInteractor)
                inputInteractor.SendHapticImpulse(Mathf.Clamp01(amplitude), duration);
        }
    }
}
