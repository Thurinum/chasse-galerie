using SolarHarmony.Config;
using UnityEngine;

namespace ChasseGalerie.Gameplay
{
    [RegisterConfig("Destination")]
    public sealed class DestinationConfig : ScriptableObject
    {
        [Tooltip("Distance range from the canoe start to the destination, in metres.")]
        [Min(0f)] public float MinDistance = 1200f;
        [Min(0f)] public float MaxDistance = 2500f;

        [Tooltip("Horizontal radius that counts as arrived, in metres.")]
        [Min(1f)] public float ArrivalRadius = 40f;

        [Tooltip("The canoe must be at most this high above the destination ground.")]
        [Min(0f)] public float ArrivalMaxHeight = 60f;

        [Min(1f)] public float BeaconHeight = 400f;
        [Min(1f)] public float BeaconRadius = 60f;
        [Min(3)] public int BeaconSegments = 32;

        public Color LightColor = new Color(0.55f, 1f, 0.65f);
        [Min(0f)] public float LightIntensity = 30f;

        [Tooltip("Radius around the destination where trees are removed, in metres.")]
        [Min(0f)] public float TreeClearRadius = 64f;

        [Tooltip("Radius around the destination where procedural buildings and obstacles are removed, in metres.")]
        [Min(0f)] public float OtherClearRadius = 128f;
    }
}