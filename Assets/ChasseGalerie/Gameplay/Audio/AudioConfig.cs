using SolarHarmony.Config;
using UnityEngine;

namespace ChasseGalerie.Gameplay.Audio
{
    [RegisterConfig("Audio")]
    public sealed class AudioConfig : ScriptableObject
    {
        [Header("Clips")]
        public AudioClip CrowClip;
        public AudioClip CrowMurderClip;
        public AudioClip WhooshLowClip;
        public AudioClip WhooshHighClip;
        public AudioClip WhooshLowerClip;
        public AudioClip PaddleClip;
        public AudioClip PaddleAccentClip;
        public AudioClip DrinkClip;

        [Header("Ambience")]
        [Tooltip("Seconds the bed takes to fade in or out.")]
        [Min(0f)] public float AmbienceFadeTime = 3f;

        [Tooltip("Seconds the bed takes to crossfade into an overlay volume and back. Keep this at or below the death fade so the swap is hidden by the screen transition.")]
        [Min(0f)] public float AmbienceOverlayFadeTime = 0.6f;

        [Tooltip("Volume drift of each stem, as a fraction of its own volume.")]
        [Range(0f, 0.5f)] public float AmbienceDriftDepth = 0.1f;

        [Tooltip("Slowest drift cycle, in hertz.")]
        [Min(0.001f)] public float AmbienceDriftRateMin = 0.02f;

        [Tooltip("Fastest drift cycle, in hertz.")]
        [Min(0.001f)] public float AmbienceDriftRateMax = 0.07f;

        [Header("Flock")]
        [Tooltip("Distance at which a flock call becomes inaudible.")]
        [Min(1f)] public float CrowAudibleDistance = 150f;

        [Range(0f, 1f)] public float CrowVolume = 0.7f;

        [Range(0f, 0.5f)] public float CrowPitchJitter = 0.12f;

        [Tooltip("Distance at which a passing whoosh becomes inaudible.")]
        [Min(1f)] public float WhooshAudibleDistance = 70f;

        [Tooltip("Miss distance treated as a direct hit for whoosh strength.")]
        [Min(0f)] public float WhooshMinMissDistance = 2f;

        [Tooltip("Miss distance at which the whoosh is at its quietest audible strength.")]
        [Min(0f)] public float WhooshMaxMissDistance = 55f;

        [Tooltip("Miss distance where the whoosh stops being a close pass and becomes a distant one.")]
        [Min(0f)] public float WhooshMidMissDistance = 22f;

        [Range(0f, 1f)] public float WhooshVolume = 0.9f;

        [Tooltip("Flock speed that maps to the darkest whoosh.")]
        [Min(1f)] public float WhooshSpeedMin = 15f;

        [Tooltip("Flock speed that maps to the brightest whoosh.")]
        [Min(1f)] public float WhooshSpeedMax = 32f;

        [Range(0.5f, 1.5f)] public float WhooshPitchMin = 0.88f;

        [Range(0.5f, 1.5f)] public float WhooshPitchMax = 1.12f;

        [Header("Paddle")]
        [Range(0f, 1f)] public float PaddleVolume = 0.85f;

        [Range(0f, 1f)] public float PaddleAccentVolume = 0.5f;

        [Tooltip("Normalized stroke speed below which the blade accent is skipped.")]
        [Range(0f, 1f)] public float PaddleAccentThreshold = 0.25f;

        [Range(0.5f, 1.5f)] public float PaddlePitchMin = 0.86f;

        [Range(0.5f, 1.5f)] public float PaddlePitchMax = 1.18f;

        [Tooltip("Lateral offset of each oar sound from the canoe centre, in metres.")]
        [Min(0f)] public float PaddleSideOffset = 0.8f;

        [Tooltip("Forward offset of each oar sound from the canoe centre, in metres.")]
        public float PaddleForwardOffset = 0.2f;

        [Header("Drink")]
        [Range(0f, 1f)] public float DrinkVolume = 1f;

        [Tooltip("Seconds before another gulp can retrigger the drink clip.")]
        [Min(0f)] public float DrinkCooldown = 3f;

        [Range(0f, 0.5f)] public float DrinkPitchJitter = 0.06f;
    }
}
