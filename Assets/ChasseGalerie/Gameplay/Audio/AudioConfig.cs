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

        [Header("Church Bell")]
        [Tooltip("Tolled once when the clock strikes midnight at the start of the run.")]
        public AudioClip ChurchBellClip;

        [Range(0f, 1f)] public float ChurchBellVolume = 0.8f;

        [Tooltip("Seconds the bell tolls at full volume before it starts to fade out.")]
        [Min(0f)] public float ChurchBellHoldSeconds = 10f;

        [Tooltip("Seconds the bell takes to fade out once the hold time is over.")]
        [Min(0f)] public float ChurchBellFadeOutSeconds = 2f;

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

        [Tooltip("Pooled bird audio voices. Kept small and low priority so birds cannot starve ambience.")]
        [Range(1, 4)] public int BirdVoices = 2;

        [Tooltip("Seconds between bird calls across the whole flock.")]
        [Min(0f)] public float BirdCrowCooldown = 0.6f;

        [Tooltip("Seconds between bird whooshes across the whole flock.")]
        [Min(0f)] public float BirdWhooshCooldown = 0.12f;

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

        [Tooltip("Spatial 3D cue played at the bird when it turns back and joins the curtain heading for the canoe. Leave empty to disable the cue.")]
        public AudioClip CueClip;

        [Tooltip("Seconds between bird cues across the whole flock.")]
        [Min(0f)] public float CueCooldown = 0.8f;

        [Tooltip("Distance at which the bird cue starts to fade with distance.")]
        [Min(0.1f)] public float CueMinDistance = 4f;

        [Tooltip("Distance at which the bird cue becomes inaudible. Keep it above the circling distance so the approach always reads.")]
        [Min(1f)] public float CueMaxDistance = 160f;

        [Range(0f, 1f)] public float CueVolume = 0.9f;

        [Range(0.5f, 1.5f)] public float CuePitchMin = 0.92f;

        [Range(0.5f, 1.5f)] public float CuePitchMax = 1.08f;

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

        [Header("Impact")]
        [Tooltip("Played when the canoe strikes a tree or another obstacle point.")]
        public AudioClip ObstacleImpactClip;

        [Tooltip("Played when the canoe strikes the ground.")]
        public AudioClip GroundImpactClip;

        [Range(0f, 1f)] public float ImpactVolume = 0.9f;

        [Tooltip("Number of thud voices, so rapid tree hits do not cut each other off.")]
        [Range(1, 8)] public int ImpactVoices = 4;

        [Tooltip("Seconds before another impact of the same kind can retrigger.")]
        [Min(0f)] public float ImpactCooldown = 0.15f;

        [Tooltip("Impact speed that maps to the quietest hit.")]
        [Min(0f)] public float ImpactSpeedMin = 4f;

        [Tooltip("Impact speed that maps to the loudest hit.")]
        [Min(0f)] public float ImpactSpeedMax = 22f;

        [Range(0f, 0.5f)] public float ImpactPitchJitter = 0.09f;

        [Range(0f, 0.5f)] public float ImpactVolumeJitter = 0.1f;

        [Tooltip("Distance at which an impact starts to fade with distance.")]
        [Min(0.1f)] public float ImpactMinDistance = 1.5f;

        [Tooltip("Distance at which an impact becomes inaudible.")]
        [Min(1f)] public float ImpactMaxDistance = 45f;

        [Header("Leaves")]
        [Tooltip("Rustle one-shots played when the canoe clips a tree.")]
        public AudioClip[] LeafRustleClips;

        [Range(0f, 1f)] public float LeafRustleVolume = 0.75f;

        [Tooltip("Seconds before another rustle can play while ploughing through trees.")]
        [Min(0f)] public float LeafRustleCooldown = 0.45f;

        [Tooltip("Length of the rustle window cut from the leaf loop, in seconds.")]
        [Min(0.1f)] public float LeafRustleDuration = 1.6f;

        [Range(0.5f, 2f)] public float LeafRustlePitchMin = 0.85f;

        [Range(0.5f, 2f)] public float LeafRustlePitchMax = 1.15f;
    }
}
