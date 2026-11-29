using SolarHarmony.Config;
using UnityEngine;

namespace ChasseGalerie
{
    [RegisterConfig("Canoe")]
    public sealed class CanoeLiftConfig : ScriptableObject
    {
        [Tooltip("Upward force at full thumbstick deflection.")]
        [Min(0f)] public float LiftForce = 6000f;

        [Tooltip("How quickly the thumbstick input is smoothed.")]
        [Min(0.01f)] public float InputSmoothing = 8f;

        [Tooltip("Thumbstick deadzone.")]
        [Range(0f, 1f)] public float Deadzone = 0.15f;
    }
}
