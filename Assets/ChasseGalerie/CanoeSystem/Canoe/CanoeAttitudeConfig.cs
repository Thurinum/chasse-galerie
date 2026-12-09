using SolarHarmony.Config;
using UnityEngine;

namespace ChasseGalerie
{
    [RegisterConfig("Canoe")]
    public sealed class CanoeAttitudeConfig : ScriptableObject
    {
        [Tooltip("Rigidbody inertia tensor applied to the canoe hull.")]
        public Vector3 InertiaTensor = new(280f, 200f, 30f);

        [Tooltip("Angular resistance around the yaw axis.")]
        [Min(0f)] public float YawDrag = 3f;

        [Tooltip("Angular resistance around the pitch axis.")]
        [Min(0f)] public float PitchDrag = 3.5f;

        [Tooltip("Angular resistance around the roll axis.")]
        [Min(0f)] public float RollDrag = 3.5f;

        [Tooltip("Maximum angular speed of the canoe in radians per second.")]
        [Min(0f)] public float MaxAngularSpeed = 1.5f;

        [Tooltip("Seconds without lateral oar input before the boat starts righting itself.")]
        [Min(0f)] public float RestabilizeDelay = 1f;

        [Tooltip("Strength of the torque that rotates the boat back to Y up.")]
        [Min(0f)] public float LevelSpring = 6f;

        [Tooltip("Damping applied while the boat is righting itself.")]
        [Min(0f)] public float LevelDamping = 4.5f;

        [Tooltip("Angular speed multiplier while recovering from a bird hit, so the canoe can actually spin.")]
        [Min(1f)] public float DestabilizeAngularMultiplier = 4f;

        [Tooltip("Angular drag multiplier while destabilized. Lower values let the spin persist.")]
        [Range(0f, 1f)] public float DestabilizeDragScale = 0.25f;
    }
}
