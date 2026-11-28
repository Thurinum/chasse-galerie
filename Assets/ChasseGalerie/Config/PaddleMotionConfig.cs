using SolarHarmony.Config;
using UnityEngine;

namespace ChasseGalerie
{
    [RegisterConfig("Player")]
    public sealed class PaddleMotionConfig : ScriptableObject
    {
        [Tooltip("Desk: short half-arm strokes. Realistic: full-body strokes with room to move.")]
        public PaddleMotionPreset Preset = PaddleMotionPreset.Desk;

        [Tooltip("Desk preset: constant blade grip in newtons per meter per second.")]
        [Min(0f)] public float DeskBladeGrip = 1200f;

        [Tooltip("Desk preset: quadratic blade drag.")]
        [Min(0f)] public float DeskBladeDrag = 120f;

        [Tooltip("Desk preset: maximum blade force.")]
        [Min(0f)] public float DeskMaxBladeForce = 4000f;

        [Tooltip("Realistic preset: constant blade grip in newtons per meter per second.")]
        [Min(0f)] public float RealisticBladeGrip = 300f;

        [Tooltip("Realistic preset: quadratic blade drag.")]
        [Min(0f)] public float RealisticBladeDrag = 60f;

        [Tooltip("Realistic preset: maximum blade force.")]
        [Min(0f)] public float RealisticMaxBladeForce = 2500f;

        public float BladeGrip => Preset == PaddleMotionPreset.Desk ? DeskBladeGrip : RealisticBladeGrip;
        public float BladeDrag => Preset == PaddleMotionPreset.Desk ? DeskBladeDrag : RealisticBladeDrag;
        public float MaxBladeForce => Preset == PaddleMotionPreset.Desk ? DeskMaxBladeForce : RealisticMaxBladeForce;
    }
}
