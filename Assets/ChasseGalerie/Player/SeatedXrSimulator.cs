using UnityEngine;
#if UNITY_EDITOR
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
#endif

namespace ChasseGalerie
{
    public sealed class SeatedXrSimulator : MonoBehaviour
    {
#if UNITY_EDITOR
        private bool _configured;

        private void Update()
        {
            if (_configured)
                return;

            var simulator = FindAnyObjectByType<XRInteractionSimulator>();

            if (simulator == null)
                return;

            simulator.targetedDeviceInput = TargetedDevices.LeftDevice | TargetedDevices.RightDevice;
            _configured = true;
        }
#endif
    }
}
