using SolarHarmony.Config;
using UnityEngine;

namespace ChasseGalerie
{
    [RegisterConfig("Canoe")]
    public sealed class CanoeLiftConfig : ScriptableObject
    {
        [Tooltip("Maximum vertical force the lift can apply.")]
        [Min(0f)] public float LiftForce = 6000f;

        [Tooltip("Vertical speed the thumbstick asks for at full deflection.")]
        [Min(0f)] public float MaxVerticalSpeed = 12f;

        [Tooltip("Force per meter per second of vertical speed error.")]
        [Min(0f)] public float LiftResponse = 800f;

        [Tooltip("How quickly the thumbstick input is smoothed.")]
        [Min(0.01f)] public float InputSmoothing = 8f;

        [Tooltip("Thumbstick deadzone.")]
        [Range(0f, 1f)] public float Deadzone = 0.2f;
    }
}
