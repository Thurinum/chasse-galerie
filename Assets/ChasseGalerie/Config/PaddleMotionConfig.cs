using SolarHarmony.Config;
using UnityEngine;

namespace ChasseGalerie
{
    [RegisterConfig("Player")]
    public sealed class PaddleMotionConfig : ScriptableObject
    {
        [Tooltip("Desk: short half-arm strokes. Realistic: full-body strokes with room to move.")]
        public PaddleMotionPreset Preset = PaddleMotionPreset.Desk;

        [Tooltip("Scales hand speed into the effective stroke speed used for force.")]
        [Min(0f)] public float StrokeGain = 4.8f;

        [Tooltip("Moment arm in meters used to turn the canoe from the difference between the two oars.")]
        [Min(0f)] public float SteerArm = 0.5f;

        [Tooltip("If the weaker oar is at least this fraction of the stronger one, both oars are considered working and steering is ignored.")]
        [Range(0f, 1f)] public float TurnTolerance = 0.4f;

        [Tooltip("Time constant in seconds for the left and right activity envelopes.")]
        [Min(0.01f)] public float ActivitySmoothing = 0.5f;

        [Tooltip("Roll torque per meter per second of lateral hand motion.")]
        [Min(0f)] public float RollGain = 200f;

        [Tooltip("Minimum lateral hand speed before the oars start banking the boat.")]
        [Min(0f)] public float RollDeadzone = 0.2f;

        [Tooltip("Hard cap on the total forward thrust.")]
        [Min(0f)] public float MaxBladeForce = 8000f;

        [Tooltip("Soft speed cap; forward thrust stops above this speed.")]
        [Min(0f)] public float MaxForwardSpeed = 45f;

        [Tooltip("Hard cap on the steering torque.")]
        [Min(0f)] public float MaxSteerTorque = 600f;

        [Tooltip("Hard cap on the banking torque.")]
        [Min(0f)] public float MaxRollTorque = 1200f;

        [Tooltip("Desk preset: constant stroke grip in newtons per meter per second.")]
        [Min(0f)] public float DeskBladeGrip = 12000f;

        [Tooltip("Desk preset: quadratic stroke drag.")]
        [Min(0f)] public float DeskBladeDrag = 120f;

        [Tooltip("Desk preset: maximum stroke force.")]
        [Min(0f)] public float DeskMaxBladeForce = 40000f;

        [Tooltip("Realistic preset: constant stroke grip in newtons per meter per second.")]
        [Min(0f)] public float RealisticBladeGrip = 300f;

        [Tooltip("Realistic preset: quadratic stroke drag.")]
        [Min(0f)] public float RealisticBladeDrag = 60f;

        [Tooltip("Realistic preset: maximum stroke force.")]
        [Min(0f)] public float RealisticMaxBladeForce = 2500f;

        public float BladeGrip => Preset == PaddleMotionPreset.Desk ? DeskBladeGrip : RealisticBladeGrip;
        public float BladeDrag => Preset == PaddleMotionPreset.Desk ? DeskBladeDrag : RealisticBladeDrag;
    }
}
