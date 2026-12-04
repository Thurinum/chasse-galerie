using SolarHarmony.Config;
using UnityEngine;

namespace ChasseGalerie.Gameplay
{
    [RegisterConfig("Player")]
    public sealed class PlayerConfig : ScriptableObject
    {
        [Tooltip("Rotate the player rig once at spawn so the headset's initial gaze follows the canoe's forward. Off by default: the player keeps the scene setup.")]
        public bool AlignSpawnHeading;

        [Tooltip("Drive the canoe with the keyboard and mouse instead of the VR controllers.")]
        public bool UseDesktopControls;

        [Tooltip("Throttle while W or S is held, as a fraction of a full stroke.")]
        [Range(0f, 1f)] public float DesktopThrottle = 0.5f;

        [Tooltip("Steering while A or D is held, as a fraction of the full steer torque.")]
        [Range(0f, 1f)] public float DesktopTurn = 1f;

        [Tooltip("Pitch target change per mouse wheel notch.")]
        [Range(0f, 1f)] public float WheelPitchStep = 0.1f;

        [Tooltip("Roll rate input per mouse wheel notch while Shift is held.")]
        [Min(0f)] public float WheelRollStep = 6f;

        [Tooltip("Degrees of view rotation per pixel of mouse movement.")]
        [Min(0f)] public float MouseSensitivity = 0.12f;

        [Tooltip("Maximum view pitch in degrees.")]
        [Range(1f, 89f)] public float MaxLookPitch = 85f;
    }
}
