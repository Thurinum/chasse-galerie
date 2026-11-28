using SolarHarmony.Config;
using UnityEngine;

namespace ChasseGalerie
{
    [RegisterConfig("Canoe")]
    public sealed class CanoeFlightConfig : ScriptableObject
    {
        [Tooltip("When on, the canoe also gets an automatic cruise thrust after the first stroke. Leave off for paddle-only momentum.")]
        public bool AutomaticCruise = false;

        [Tooltip("Top speed the automatic cruise thrust drives the canoe toward once paddling engages. Only used when AutomaticCruise is on.")]
        [Min(0f)] public float CruiseSpeed = 18f;

        [Tooltip("Maximum acceleration used to reach CruiseSpeed. Only used when AutomaticCruise is on; it cannot push the canoe past CruiseSpeed.")]
        [Min(0f)] public float ForwardThrust = 8f;

        [Tooltip("Maximum braking acceleration when above cruise speed.")]
        [Min(0f)] public float ForwardBrake = 4f;

        [Tooltip("Quadratic drag along the forward axis.")]
        [Min(0f)] public float ForwardDrag = 0.004f;

        [Tooltip("Quadratic drag along the lateral axis.")]
        [Min(0f)] public float LateralDrag = 0.28f;

        [Tooltip("Quadratic drag along the vertical axis.")]
        [Min(0f)] public float VerticalDrag = 0.18f;

        [Tooltip("Angular resistance around the yaw axis.")]
        [Min(0f)] public float YawDrag = 1.8f;

        [Tooltip("Angular resistance around the pitch axis.")]
        [Min(0f)] public float PitchDrag = 2.2f;

        [Tooltip("Angular resistance around the roll axis.")]
        [Min(0f)] public float RollDrag = 2.2f;

        [Tooltip("Bank angle in degrees per unit of yaw rate.")]
        [Min(0f)] public float BankPerYawRate = 0.65f;

        [Tooltip("Maximum bank angle in degrees.")]
        [Min(0f)] public float MaxBank = 32f;

        [Tooltip("Spring strength pulling the canoe toward its target bank.")]
        [Min(0f)] public float BankSpring = 18f;

        [Tooltip("Damping applied to bank rotation.")]
        [Min(0f)] public float BankDamping = 6f;

        [Tooltip("Pitch angle in degrees per unit of climb speed.")]
        [Min(0f)] public float PitchPerClimbSpeed = 1.2f;

        [Tooltip("Maximum pitch angle in degrees.")]
        [Min(0f)] public float MaxPitch = 8f;

        [Tooltip("Spring strength pulling the canoe toward its target pitch.")]
        [Min(0f)] public float PitchSpring = 9f;

        [Tooltip("Damping applied to pitch rotation.")]
        [Min(0f)] public float PitchDamping = 4.5f;

        [Tooltip("Maximum angular speed of the canoe in radians per second.")]
        [Min(0f)] public float MaxAngularSpeed = 1.2f;
    }
}
