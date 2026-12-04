using SolarHarmony.Config;
using UnityEngine;

namespace ChasseGalerie
{
    [RegisterConfig("Canoe")]
    public sealed class CanoeLiftConfig : ScriptableObject
    {
        [Header("Stick")]
        [Tooltip("Maximum pitch angle in degrees from the thumbstick Y axis.")]
        [Min(0f)] public float MaxPitch = 30f;

        [Tooltip("Spring pulling the pitch toward the thumbstick target.")]
        [Min(0f)] public float PitchSpring = 8f;

        [Tooltip("Pitch damping.")]
        [Min(0f)] public float PitchDamping = 4f;

        [Tooltip("Maximum roll rate in degrees per second from the thumbstick X axis.")]
        [Min(0f)] public float MaxRollRate = 90f;

        [Tooltip("Roll response strength.")]
        [Min(0f)] public float RollResponse = 3f;

        [Tooltip("Roll thumbstick deadzone.")]
        [Range(0f, 1f)] public float RollDeadzone = 0.2f;

        [Tooltip("Pitch thumbstick deadzone.")]
        [Range(0f, 1f)] public float Deadzone = 0.2f;

        [Tooltip("How quickly the thumbstick input is smoothed.")]
        [Min(0.01f)] public float InputSmoothing = 8f;

        [Header("Tether")]
        [Tooltip("Grip travel in meters that maps to full lift input.")]
        [Min(0.01f)] public float PullRange = 0.35f;

        [Tooltip("Upward force applied at full pull.")]
        [Min(0f)] public float LiftForce = 300f;

        [Tooltip("Smoothing applied to the tether lift input.")]
        [Min(0.01f)] public float TetherInputSmoothing = 12f;

        [Tooltip("Speed at which a released grip returns to rest.")]
        [Min(0f)] public float ReturnSpeed = 2.5f;
    }
}
