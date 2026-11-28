using SolarHarmony.Config;
using UnityEngine;

namespace ChasseGalerie
{
    [RegisterConfig("Canoe")]
    public sealed class CanoeTetherConfig : ScriptableObject
    {
        [Tooltip("Grip travel in meters that maps to full lift input.")]
        [Min(0.01f)] public float PullRange = 0.35f;

        [Tooltip("Upward force applied at full pull.")]
        [Min(0f)] public float LiftForce = 300f;

        [Tooltip("Smoothing applied to the lift input.")]
        [Min(0.01f)] public float InputSmoothing = 12f;

        [Tooltip("Speed at which a released grip returns to rest.")]
        [Min(0f)] public float ReturnSpeed = 2.5f;
    }
}
