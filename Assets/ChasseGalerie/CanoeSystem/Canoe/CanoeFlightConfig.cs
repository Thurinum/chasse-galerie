using SolarHarmony.Config;
using UnityEngine;

namespace ChasseGalerie
{
    [RegisterConfig("Canoe")]
    public sealed class CanoeFlightConfig : ScriptableObject
    {
        [Tooltip("Quadratic drag along the forward axis. Low values let speed stack up across strokes.")]
        [Min(0f)] public float ForwardDrag = 0.002f;

        [Tooltip("Linear drag along the forward axis. Low values mean only deliberate braking sheds speed.")]
        [Min(0f)] public float ForwardLinearDrag = 0.03f;

        [Tooltip("Quadratic drag along the lateral axis.")]
        [Min(0f)] public float LateralDrag = 0.2f;

        [Tooltip("Quadratic drag along the vertical axis.")]
        [Min(0f)] public float VerticalDrag = 0.12f;

        [Tooltip("Constant downward acceleration (m/s²). Keep it low so the canoe sinks slowly.")]
        [Min(0f)] public float Gravity = 0.3f;
    }
}
