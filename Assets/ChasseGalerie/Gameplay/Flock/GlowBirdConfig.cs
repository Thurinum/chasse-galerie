using SolarHarmony.Config;
using UnityEngine;

namespace ChasseGalerie.Gameplay.Flock
{
    [RegisterConfig("Glow Bird")]
    public sealed class GlowBirdConfig : ScriptableObject
    {
        [Header("Spawn")]
        [Tooltip("Prefab spawned by the flying obstacle controller.")]
        public FlyingObstacle Prefab;

        [Tooltip("Highest spawn height above the player, in metres.")]
        [Min(0f)] public float MaxSpawnHeightAbovePlayer = 50f;

        [Tooltip("Lowest spawn height above the terrain, in metres. Keeps birds above the canopy.")]
        [Min(0f)] public float CanopyHeight = 35f;

        [Header("Flight")]
        [Tooltip("Cruise speed of the bird in metres per second.")]
        [Min(0f)] public float Speed = 22f;

        [Tooltip("Maximum acceleration the bird can steer with, in metres per second squared.")]
        [Min(0f)] public float MaxAcceleration = 120f;

        [Tooltip("How quickly the bird corrects its heading toward the intercept point.")]
        [Min(0.01f)] public float SteeringResponsiveness = 8f;

        [Tooltip("Seconds the bird lives before it despawns.")]
        [Min(0f)] public float Lifetime = 15f;

        [Tooltip("Distance from the player head at which the bird counts as a hit, in metres.")]
        [Min(0f)] public float HitRadius = 1.5f;

        [Tooltip("Euler offset applied to the bird model on top of its flight direction.")]
        public Vector3 FacingOffsetEuler;

        [Header("Impact")]
        [Tooltip("Roll spin added to the canoe, in radians per second.")]
        [Min(0f)] public float SideRollImpulse = 9f;

        [Tooltip("Pitch spin added to the canoe, in radians per second.")]
        [Min(0f)] public float SidePitchImpulse = 5f;

        [Tooltip("Extra pitch spin when the bird comes in from above, in radians per second.")]
        [Min(0f)] public float TopPitchImpulse = 7f;

        [Tooltip("Linear velocity added to the canoe along the impact direction, in metres per second.")]
        [Min(0f)] public float LinearImpulse = 24f;

        [Tooltip("Downward velocity added to the canoe on a hit from above, in metres per second.")]
        [Min(0f)] public float TopDownImpulse = 12f;
    }
}
