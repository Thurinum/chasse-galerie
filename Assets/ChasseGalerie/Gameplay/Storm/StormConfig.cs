using SolarHarmony.Config;
using UnityEngine;

namespace ChasseGalerie.Gameplay
{
    [RegisterConfig("Storm")]
    public sealed class StormConfig : ScriptableObject
    {
        [Header("Return")]
        [Tooltip("World height the storm releases the canoe at. Keep it well below the storm volume.")]
        [Min(0f)] public float SafeAltitude = 220f;

        [Tooltip("Seconds the canoe tumbles before the storm starts carrying it down.")]
        [Min(0f)] public float TumbleSeconds = 3f;

        [Tooltip("Downward acceleration applied while the storm carries the canoe down.")]
        [Min(0f)] public float DescentAcceleration = 45f;

        [Tooltip("Downward speed the storm steers the canoe toward.")]
        [Min(0f)] public float MaxDescentSpeed = 30f;

        [Tooltip("Safety net: the canoe is released after this many seconds even if it never reaches the safe altitude.")]
        [Min(1f)] public float TimeoutSeconds = 40f;

        [Tooltip("Downward speed kept when control is handed back, so the player does not resume control in a plunge.")]
        [Min(0f)] public float ReleaseDescentSpeed = 2f;

        [Header("Turbulence")]
        [Tooltip("Random torque applied to the canoe while the storm has control.")]
        [Min(0f)] public float TumbleTorque = 12f;

        [Tooltip("Strength of the wind gusts pushing the canoe around.")]
        [Min(0f)] public float GustForce = 8f;

        [Tooltip("Seconds between new gust directions.")]
        [Min(0.05f)] public float GustInterval = 0.5f;

        [Tooltip("How strongly the storm levels the hull during the descent.")]
        [Min(0f)] public float DescentLevelTorque = 3f;

        [Tooltip("Damping applied to the hull's spin during the descent.")]
        [Min(0f)] public float DescentAngularDamping = 0.4f;
    }
}
