using SolarHarmony.Config;
using UnityEngine;

namespace ChasseGalerie
{
    [RegisterConfig("Canoe")]
    public sealed class OarConfig : ScriptableObject
    {
        [Tooltip("Higher values make the oar track the hand more tightly; lower values smooth the motion more.")]
        [Min(0.01f)] public float HandSmoothing = 15f;

        [Tooltip("Speed in meters per second at which a released oar returns to its rest position.")]
        [Min(0f)] public float ReturnPositionSpeed = 2f;

        [Tooltip("Speed in degrees per second at which a released oar returns to its rest rotation.")]
        [Min(0f)] public float ReturnRotationSpeed = 180f;

        [Tooltip("Hand poses farther than this from the canoe are ignored instead of dragging the oar.")]
        [Min(0.1f)] public float MaxHandDistance = 3f;

        [Tooltip("Seconds after grabbing an oar before stroke force is allowed.")]
        [Min(0f)] public float GrabSettleTime = 0.3f;

        [Tooltip("How quickly the hand velocity is smoothed.")]
        [Min(0.01f)] public float BladeVelocitySmoothing = 14f;
    }
}
