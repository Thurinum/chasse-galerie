using SolarHarmony.Config;
using UnityEngine;

namespace ChasseGalerie.Gameplay
{
    [RegisterConfig("Destination")]
    public sealed class DestinationConfig : ScriptableObject
    {
        [Header("Placement")]
        [Tooltip("Distance range from the canoe start to the destination, in metres. Only used when no destination city is assigned.")]
        [Min(0f)] public float MinDistance = 1200f;
        [Min(0f)] public float MaxDistance = 2500f;

        [Header("Arrival")]
        [Tooltip("Horizontal radius that counts as arrived, in metres.")]
        [Min(1f)] public float ArrivalRadius = 40f;

        [Tooltip("Height of the landing volume above the destination ground, in metres.")]
        [Min(1f)] public float ArrivalMaxHeight = 90f;

        [Tooltip("Radius around the destination where trees are removed, in metres.")]
        [Min(0f)] public float TreeClearRadius = 64f;

        [Tooltip("Radius around the destination where procedural buildings and obstacles are removed, in metres.")]
        [Min(0f)] public float OtherClearRadius = 128f;

        [Header("Christmas Tree")]
        [Min(1f)] public float TreeHeight = 34f;
        [Min(0.5f)] public float TreeRadius = 7f;
        [Min(2)] public int TreeTiers = 6;
        [Min(0)] public int BaubleCount = 54;
        [Min(0.05f)] public float BaubleSize = 0.55f;
        [Min(0)] public int LightCount = 14;
        [Min(0f)] public float LightRange = 45f;
        [Min(0f)] public float LightIntensity = 90f;
        [Min(0f)] public float BaubleGlow = 1.6f;
        public Color TrunkColor = new Color(0.24f, 0.15f, 0.08f);
        public Color FoliageColor = new Color(0.04f, 0.2f, 0.09f);
        public Color StarColor = new Color(1f, 0.92f, 0.62f);
        public Color[] BaubleColors =
        {
            new Color(0.95f, 0.12f, 0.16f),
            new Color(1f, 0.72f, 0.16f),
            new Color(0.18f, 0.55f, 1f),
            new Color(0.95f, 0.95f, 0.95f)
        };

        [Header("Guidance Trail")]
        [Tooltip("Material used for the guidance motes. Needs Universal Render Pipeline/Particles/Unlit with additive blending.")]
        public Material TrailMaterial;

        [Tooltip("Length of the mote trail ahead of the canoe, in metres.")]
        [Min(10f)] public float TrailLength = 260f;

        [Min(4)] public int TrailMotes = 72;
        [Min(0.05f)] public float TrailMoteSize = 0.55f;

        [Tooltip("Drift speed of the motes toward the destination, in metres per second.")]
        [Min(0f)] public float TrailSpeed = 16f;

        public Color TrailColor = new Color(0.4f, 0.9f, 1f, 0.45f);

        [Tooltip("Secondary colour of the motes, alternating with the primary one.")]
        public Color TrailColorAlt = new Color(0.72f, 0.45f, 1f, 0.45f);

        [Header("Landing")]
        [Tooltip("Fastest descent the canoe is eased down at inside the goal volume, in metres per second.")]
        [Min(0.1f)] public float LandingDescentSpeed = 11f;

        [Tooltip("Seconds the final approach takes to settle onto the ground.")]
        [Min(0.1f)] public float LandingSettleSeconds = 1.4f;

        [Tooltip("Height of the canoe centre above the ground once it has landed.")]
        [Min(0f)] public float LandingRestHeight = 1.1f;

        [Header("Victory")]
        [Tooltip("Seconds the player takes to rise from the canoe to the Space object.")]
        [Min(0.1f)] public float VictoryFloatSeconds = 10f;

        [Tooltip("Hour the clock is pushed to while the player floats above the clouds.")]
        [Range(0f, 24f)] public float VictoryNightHour = 22f;
    }
}
