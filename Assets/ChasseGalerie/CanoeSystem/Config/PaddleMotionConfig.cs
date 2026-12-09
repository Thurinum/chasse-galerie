using SolarHarmony.Config;
using UnityEngine;

namespace ChasseGalerie
{
    public enum PaddleMotionPreset
    {
        Desk,
        Realistic
    }
    
    [RegisterConfig("Player")]
    public sealed class PaddleMotionConfig : ScriptableObject
    {
        [Tooltip("Desk: short half-arm strokes. Realistic: full-body strokes with room to move.")]
        public PaddleMotionPreset Preset = PaddleMotionPreset.Desk;

        [Tooltip("Scales hand speed into the effective stroke speed used for force.")]
        [Min(0f)] public float StrokeGain = 4.8f;

        [Tooltip("Minimum forward hand speed that counts as a stroke. Filters grab jitter.")]
        [Min(0f)] public float MinStrokeSpeed = 0.2f;

        [Tooltip("Hand speed that maps to a full normalized stroke input.")]
        [Min(0.01f)] public float FullStrokeSpeed = 2f;

        [Tooltip("Moment arm in meters used to turn the canoe from the difference between the two oars.")]
        [Min(0f)] public float SteerArm = 0.5f;

        [Tooltip("If the weaker oar is at least this fraction of the stronger one, both oars are considered working and steering is ignored.")]
        [Range(0f, 1f)] public float TurnTolerance = 0.4f;

        [Tooltip("Smallest force difference between the oars that steers.")]
        [Min(0f)] public float MinSteerForce = 80f;

        [Tooltip("Time constant in seconds for steering torque changes.")]
        [Min(0.01f)] public float SteerSmoothing = 0.1f;

        [Tooltip("Hard cap on the total forward thrust.")]
        [Min(0f)] public float MaxBladeForce = 35000f;

        [Tooltip("Soft speed cap; forward thrust stops above this speed.")]
        [Min(0f)] public float MaxForwardSpeed = 80f;

        [Tooltip("Hard cap on the steering torque.")]
        [Min(0f)] public float MaxSteerTorque = 900f;

        [Tooltip("One-oar steering authority as a fraction of stick steering. Lower values make a one-sided stroke turn more gently.")]
        [Range(0f, 1f)] public float OarSteerAuthority = 0.35f;

        [Tooltip("How far the hand must pull behind its grab point before a backstroke counts. Filters the stroke recovery.")]
        [Min(0f)] public float BackstrokeMargin = 0.15f;

        [Tooltip("Grip coefficient for backpedal braking.")]
        [Min(0f)] public float BrakeGrip = 1100f;

        [Tooltip("Hard cap on the braking force.")]
        [Min(0f)] public float MaxBrakeForce = 2800f;

        [Tooltip("Backpedal speed limit.")]
        [Min(0f)] public float MaxReverseSpeed = 8f;

        [Tooltip("Linear drag (1/s) on forward and lateral motion once the oars go idle, so the canoe coasts to a stop instead of drifting forever.")]
        [Min(0f)] public float IdleDrag = 0.7f;

        [Tooltip("Seconds without a stroke before idle drag starts, leaving room for stroke recovery between paddles.")]
        [Min(0f)] public float IdleDragDelay = 0.6f;

        [Tooltip("Seconds over which idle drag ramps from zero to full strength, so the stop is gradual.")]
        [Min(0.01f)] public float IdleDragRamp = 1.2f;

        [Tooltip("Desk preset: constant stroke grip in newtons per meter per second.")]
        [Min(0f)] public float DeskBladeGrip = 1500f;

        [Tooltip("Desk preset: quadratic stroke drag.")]
        [Min(0f)] public float DeskBladeDrag = 700f;

        [Tooltip("Realistic preset: constant stroke grip in newtons per meter per second.")]
        [Min(0f)] public float RealisticBladeGrip = 3000f;

        [Tooltip("Realistic preset: quadratic stroke drag.")]
        [Min(0f)] public float RealisticBladeDrag = 600f;

        public float BladeGrip => Preset == PaddleMotionPreset.Desk ? DeskBladeGrip : RealisticBladeGrip;
        public float BladeDrag => Preset == PaddleMotionPreset.Desk ? DeskBladeDrag : RealisticBladeDrag;
    }
}
