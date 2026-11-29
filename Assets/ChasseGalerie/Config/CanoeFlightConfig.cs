using SolarHarmony.Config;
using UnityEngine;

namespace ChasseGalerie
{
    [RegisterConfig("Canoe")]
    public sealed class CanoeFlightConfig : ScriptableObject
    {
        [Tooltip("When on, the canoe also gets an automatic cruise thrust after the first stroke.")]
        public bool AutomaticCruise = false;

        [Tooltip("Top speed the automatic cruise thrust drives the canoe toward.")]
        [Min(0f)] public float CruiseSpeed = 18f;

        [Tooltip("Maximum acceleration used to reach CruiseSpeed.")]
        [Min(0f)] public float ForwardThrust = 8f;

        [Tooltip("Maximum braking acceleration when above cruise speed.")]
        [Min(0f)] public float ForwardBrake = 4f;

        [Tooltip("Quadratic drag along the forward axis. Low values let speed stack up across strokes.")]
        [Min(0f)] public float ForwardDrag = 0.002f;

        [Tooltip("Linear drag along the forward axis. Low values mean only deliberate braking sheds speed.")]
        [Min(0f)] public float ForwardLinearDrag = 0.03f;

        [Tooltip("Quadratic drag along the lateral axis.")]
        [Min(0f)] public float LateralDrag = 0.2f;

        [Tooltip("Quadratic drag along the vertical axis.")]
        [Min(0f)] public float VerticalDrag = 0.12f;
    }
}
