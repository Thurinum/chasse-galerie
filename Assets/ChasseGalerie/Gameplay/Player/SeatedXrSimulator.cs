using UnityEngine;
#if UNITY_EDITOR
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
#endif

namespace ChasseGalerie.Gameplay
{
    public sealed class SeatedXrSimulator : MonoBehaviour
    {
#if UNITY_EDITOR
        private void Start()
        {
            var simulator = FindAnyObjectByType<XRInteractionSimulator>();

            if (simulator == null)
                return;

            simulator.targetedDeviceInput = TargetedDevices.LeftDevice | TargetedDevices.RightDevice;
        }
#endif
    }
}
