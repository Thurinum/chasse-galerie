using SolarHarmony.Config;
using UnityEngine;

namespace ChasseGalerie
{
    [RegisterConfig("Player")]
    public sealed class AlcoholismConfig : ScriptableObject
    {
        [Header("Drinking")]
        [Tooltip("Drunkenness gained per second while the bottle is tipped at the mouth. Full drunkenness is 1.")]
        [Min(0f)] public float DrinkRate = 0.28f;

        [Tooltip("Drunkenness lost per second while not drinking.")]
        [Min(0f)] public float SoberRate = 0.06f;

        [Tooltip("How quickly the effects follow the drunkenness level.")]
        [Min(0.01f)] public float LevelSmoothing = 3f;

        [Header("Bottle")]
        [Tooltip("Maximum distance in meters between the bottle opening and the mouth for a sip to count.")]
        [Min(0f)] public float SipDistance = 0.16f;

        [Tooltip("How far the bottle must be tipped from upright, in degrees, before a sip counts.")]
        [Range(0f, 180f)] public float SipTiltDegrees = 55f;

        [Tooltip("Mouth position in head space. Local +Z is where the player looks.")]
        public Vector3 MouthOffset = new Vector3(0f, -0.075f, 0.045f);

        [Header("Bottle Failsafe")]
        [Tooltip("Distance from the canoe at which the bottle counts as having fallen overboard.")]
        [Min(0.5f)] public float OverboardDistance = 6f;

        [Tooltip("Distance below the canoe at which the bottle counts as having fallen overboard.")]
        [Min(0.5f)] public float OverboardDrop = 2f;

        [Tooltip("Seconds an overboard bottle stays before it is removed.")]
        [Min(0f)] public float OverboardRemoveDelay = 2f;

        [Tooltip("Maximum canoe tilt from upright, in degrees, before a new bottle may spawn.")]
        [Range(0f, 90f)] public float RespawnUprightAngle = 30f;

        [Tooltip("Seconds the canoe must stay upright before a new bottle spawns.")]
        [Min(0f)] public float RespawnDelay = 1f;

        [Header("Bottle Containment")]
        [Tooltip("Canoe-local box the unheld bottle is simulated inside, so speed or rolls cannot throw it out.")]
        public Vector3 ContainMin = new Vector3(-0.28f, 0.505f, -0.7f);

        [Tooltip("Upper corner of the canoe-local containment box.")]
        public Vector3 ContainMax = new Vector3(0.34f, 0.82f, 0.9f);

        [Tooltip("Drag applied to the bottle's motion inside the canoe.")]
        [Min(0f)] public float BottleDrag = 1.5f;

        [Tooltip("How much velocity the bottle keeps when it bounces off the containment box.")]
        [Range(0f, 1f)] public float BottleBounce = 0.3f;

        [Tooltip("Degrees per second the loose bottle rights itself inside the canoe.")]
        [Min(0f)] public float BottleUprightSpeed = 120f;

        [Header("Paddling")]
        [Tooltip("Extra stroke strength at full drunkenness. 5 means every paddle is six times stronger.")]
        [Min(0f)] public float PaddleBoost = 5f;

        [Tooltip("Extra forward speed cap at full drunkenness, so the boosted strokes are not clamped.")]
        [Min(0f)] public float SpeedLimitBoost = 3f;

        [Tooltip("Fraction of steering authority lost at full drunkenness.")]
        [Range(0f, 1f)] public float SteerAuthorityLoss = 0.55f;

        [Tooltip("Steering wobble at full drunkenness, as a fraction of the full steer input.")]
        [Min(0f)] public float SteerWobble = 0.45f;

        [Tooltip("How fast the drunk wobble drifts. Higher values are twitchier.")]
        [Min(0.01f)] public float WobbleFrequency = 0.22f;

        [Tooltip("Stroke irregularity at full drunkenness, as a fraction of the stroke input.")]
        [Range(0f, 1f)] public float StrokeNoise = 0.25f;

        [Header("Vision")]
        [Tooltip("Radial blur amount at full drunkenness, as a fraction of the half screen.")]
        [Range(0f, 0.5f)] public float MaxBlur = 0.12f;

        [Tooltip("Per-eye horizontal image offset at full drunkenness. This is the double vision in VR.")]
        [Range(0f, 0.2f)] public float MaxDiplopia = 0.035f;

        [Tooltip("Rotational smear at full drunkenness.")]
        [Range(0f, 0.2f)] public float MaxSwirl = 0.006f;

        [Tooltip("Screen wave distortion at full drunkenness, in UV units.")]
        [Range(0f, 0.05f)] public float MaxWarp = 0.004f;
    }
}
