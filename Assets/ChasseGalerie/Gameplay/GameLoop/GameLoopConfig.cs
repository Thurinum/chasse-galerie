using SolarHarmony.Config;
using UnityEngine;

namespace ChasseGalerie.Gameplay
{
    [RegisterConfig("Game Loop")]
    public sealed class GameLoopConfig : ScriptableObject
    {
        [Header("Clock")]
        [Tooltip("Hour the loop starts at. Midnight is 0.")]
        public float StartHour = 0f;

        [Tooltip("Hour the deadline is reached at.")]
        public float DeadlineHour = 6f;

        [Tooltip("Real seconds it takes for the clock to travel from StartHour to DeadlineHour.")]
        [Min(0.1f)] public float ClockDurationSeconds = 180f;

        [Header("Canoe Crash")]
        [Tooltip("Acceleration applied toward the terrain once the player loses control.")]
        [Min(0f)] public float CrashAcceleration = 38f;

        [Tooltip("How strongly the canoe is rotated toward the crash target.")]
        [Min(0f)] public float CrashTurnStrength = 2.5f;

        [Tooltip("Distance ahead of the canoe used to pick the crash point on the landscape.")]
        [Min(1f)] public float CrashLookAhead = 90f;

        [Tooltip("Height above the sampled terrain height that counts as an impact.")]
        [Min(0f)] public float CrashClearance = 1.5f;

        [Tooltip("Safety net: the impact is forced after this many seconds of diving.")]
        [Min(0f)] public float CrashTimeoutSeconds = 25f;

        [Header("Teleport")]
        public Vector3 TeleportOffset = new(0f, 1.5f, 0f);

        [Header("Fade")]
        [Min(0f)] public float FadeOutSeconds = 1.4f;
        [Min(0f)] public float BlackHoldSeconds = 0.5f;
        [Min(0f)] public float FadeInSeconds = 1.6f;

        [Header("Candle")]
        [Range(0.01f, 1f)] public float CandleMinScale = 0.18f;
        [Range(0f, 1f)] public float CandleMinLight = 0.15f;
    }
}
