using SolarHarmony.Config;
using UnityEngine;

namespace ChasseGalerie.Gameplay
{
    [RegisterConfig("Storm")]
    public sealed class StormConfig : ScriptableObject
    {
        [Header("Ceiling")]
        [Tooltip("Tree canopy height above the terrain, in metres. The danger level sits this far plus the danger margin above the ground.")]
        [Min(0f)] public float TreeCanopyHeight = 35f;

        [Tooltip("Metres above the canopy at which the storm grabs the canoe. Fog thickens across this same band and reaches null visibility at the danger level.")]
        [Min(0.01f)] public float DangerMargin = 15f;

        [Tooltip("Metres above the canopy at which control is handed back, leaving clearance over the tallest trees.")]
        [Min(0f)] public float ReleaseMargin = 6f;

        [Tooltip("Precipitation density kept when the storm takes over, so the snowfall already falling does not vanish before the storm's denser snow ramps in.")]
        [Range(0f, 1f)] public float SnowDensityFloor = 0.73f;

        [Header("Return")]
        [Tooltip("Seconds the canoe tumbles before the storm starts carrying it down.")]
        [Min(0f)] public float TumbleSeconds = 1.5f;

        [Tooltip("Downward acceleration applied while the storm carries the canoe down.")]
        [Min(0f)] public float DescentAcceleration = 120f;

        [Tooltip("Downward speed the storm steers the canoe toward.")]
        [Min(0f)] public float MaxDescentSpeed = 55f;

        [Tooltip("Safety net: the canoe is released after this many seconds even if it never reaches the canopy.")]
        [Min(1f)] public float TimeoutSeconds = 15f;

        [Tooltip("Downward speed kept when control is handed back, so the player does not resume control in a plunge.")]
        [Min(0f)] public float ReleaseDescentSpeed = 4f;

        [Header("Turbulence")]
        [Tooltip("Random torque applied to the canoe while the storm has control.")]
        [Min(0f)] public float TumbleTorque = 22f;

        [Tooltip("Strength of the wind gusts pushing the canoe around.")]
        [Min(0f)] public float GustForce = 18f;

        [Tooltip("Seconds between new gust directions.")]
        [Min(0.05f)] public float GustInterval = 0.3f;

        [Tooltip("How strongly the storm levels the hull during the descent.")]
        [Min(0f)] public float DescentLevelTorque = 3f;

        [Tooltip("Damping applied to the hull's spin during the descent.")]
        [Min(0f)] public float DescentAngularDamping = 0.4f;
    }
}
