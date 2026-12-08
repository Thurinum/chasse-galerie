using SolarHarmony.Config;
using UnityEngine;

namespace ChasseGalerie.Gameplay
{
    [RegisterConfig("Birds")]
    public sealed class FlockConfig : ScriptableObject
    {
        [Header("Spawning")]
        [Tooltip("Minimum seconds between flock spawns.")]
        [Min(0.5f)] public float MinInterval = 15f;

        [Tooltip("Maximum seconds between flock spawns.")]
        [Min(0.5f)] public float MaxInterval = 30f;

        [Tooltip("Seconds before the first flock can appear.")]
        [Min(0f)] public float InitialDelay = 5f;

        [Tooltip("Maximum number of flocks alive at the same time.")]
        [Min(1)] public int MaxActiveFlocks = 2;

        [Tooltip("Prefab used for every boid. Its animator plays the skinned fly animation.")]
        public GameObject BirdPrefab;

        [Tooltip("Inclusive minimum number of boids in one flock.")]
        [Range(1, 25)] public int MinBirds = 1;

        [Tooltip("Inclusive maximum number of boids in one flock.")]
        [Range(1, 25)] public int MaxBirds = 25;

        [Tooltip("Uniform scale applied to each bird.")]
        [Min(0.1f)] public float BirdScale = 4f;

        [Header("Spawn Volume")]
        [Tooltip("Half-extent of the spawn cube as a multiple of the terrain fog cull distance.")]
        [Range(1f, 1.6f)] public float SpawnCubeScale = 1.1f;

        [Tooltip("Extra metres added to the spawn cube half-extent so endpoints sit behind the fog.")]
        [Min(0f)] public float SpawnOvershoot = 15f;

        [Tooltip("Fog distance used when no terrain is available.")]
        [Min(50f)] public float FallbackFogDistance = 240f;

        [Tooltip("Chance the flock spawns above the player and descends through the pass point.")]
        [Range(0f, 1f)] public float SpawnAboveBias = 0.65f;

        [Tooltip("Horizontal arc around the player's view direction where the flock spawns. 360 is fully random.")]
        [Range(0f, 360f)] public float SpawnArcDegrees = 140f;

        [Tooltip("Smallest vertical angle of the travel line, in degrees.")]
        [Range(0f, 45f)] public float MinFlightPitch = 3f;

        [Tooltip("Largest vertical angle of the travel line, in degrees. Keeps the direction away from the up vector.")]
        [Range(1f, 45f)] public float MaxFlightPitch = 28f;

        [Tooltip("Minimum height above terrain for the whole affine path, in metres.")]
        [Min(0f)] public float TerrainClearance = 25f;

        [Header("Pass Point")]
        [Tooltip("Chance the pass point is exactly the player position.")]
        [Range(0f, 1f)] public float DirectHitChance = 0.2f;

        [Tooltip("Maximum distance between the pass point and the player, in metres.")]
        [Min(0f)] public float MaxMissDistance = 50f;

        [Tooltip("Miss distances at or below this value count as dangerous.")]
        [Min(0f)] public float DangerousMissDistance = 6f;

        [Tooltip("Chance a miss passes above the player rather than below.")]
        [Range(0f, 1f)] public float MissAboveBias = 0.6f;

        [Tooltip("How much of a miss is vertical. Lower values pass beside the player instead of overhead.")]
        [Range(0f, 1f)] public float MissVerticalFraction = 0.35f;

        [Header("Flight")]
        [Tooltip("Minimum flock speed in metres per second.")]
        [Min(1f)] public float SpeedMin = 17f;

        [Tooltip("Maximum flock speed in metres per second.")]
        [Min(1f)] public float SpeedMax = 24f;

        [Tooltip("Lateral amplitude of the smooth 3D path noise, in metres.")]
        [Min(0f)] public float NoiseAmplitude = 16f;

        [Tooltip("Minimum number of sine cycles over the whole path.")]
        [Range(0.25f, 5f)] public float NoiseCyclesMin = 0.8f;

        [Tooltip("Maximum number of sine cycles over the whole path.")]
        [Range(0.25f, 5f)] public float NoiseCyclesMax = 2.2f;

        [Tooltip("The path stays affine while it is this close to the player.")]
        [Min(1f)] public float GraceRadius = 65f;

        [Tooltip("Distance over which noise fades back in after the grace window.")]
        [Min(1f)] public float GraceFade = 25f;

        [Tooltip("Number of samples used to bake the curved path.")]
        [Range(32, 512)] public int PathSamples = 160;

        [Header("Boids")]
        [Tooltip("Distance at which boids push away from each other.")]
        [Min(0.1f)] public float SeparationRadius = 2f;

        [Tooltip("Distance at which boids align and cohere.")]
        [Min(0.1f)] public float NeighborRadius = 7f;

        [Tooltip("Separation acceleration weight.")]
        [Min(0f)] public float SeparationWeight = 14f;

        [Tooltip("Velocity matching acceleration weight.")]
        [Min(0f)] public float AlignmentWeight = 1.1f;

        [Tooltip("Flock centre attraction acceleration weight.")]
        [Min(0f)] public float CohesionWeight = 0.35f;

        [Tooltip("Anchor seek steering weight.")]
        [Min(0f)] public float SeekWeight = 1.2f;

        [Tooltip("Per-bird wander acceleration.")]
        [Min(0f)] public float Jitter = 2.5f;

        [Tooltip("Maximum acceleration applied by any steering force.")]
        [Min(0.1f)] public float MaxAcceleration = 24f;

        [Tooltip("Minimum boid speed in metres per second.")]
        [Min(0.1f)] public float MinSpeed = 10f;

        [Tooltip("Maximum boid speed in metres per second.")]
        [Min(0.1f)] public float MaxSpeed = 34f;

        [Tooltip("Hard limit on how far a boid may lag behind the moving flock anchor.")]
        [Min(1f)] public float MaxAnchorLag = 30f;

        [Tooltip("Formation tightening while the flock is in its grace window. 1 leaves it untouched.")]
        [Range(0.1f, 1f)] public float GraceFormationScale = 0.55f;

        [Tooltip("Formation tightening for dangerous flocks. 1 leaves it untouched.")]
        [Range(0.1f, 1f)] public float DangerousFormationScale = 0.4f;

        [Tooltip("Bank angle produced per degree per second of turn rate.")]
        [Min(0f)] public float BankPerTurnRate = 2.2f;

        [Tooltip("Maximum bank angle in degrees.")]
        [Min(0f)] public float MaxBank = 55f;

        [Tooltip("Idle bank wobble in degrees.")]
        [Min(0f)] public float BankWobble = 7f;

        [Tooltip("How quickly bird rotations follow their velocity.")]
        [Min(0.01f)] public float RotationSmoothing = 9f;

        [Header("Rendering")]
        [Tooltip("Distance at which bird animators stop updating. Renderers stay enabled.")]
        [Min(0f)] public float AnimationDistance = 110f;

        [Tooltip("Extra render distance beyond the terrain fog cull distance.")]
        [Min(0f)] public float RenderDistanceMargin = 20f;

        [Tooltip("Seconds the flock keeps flying after reaching the far endpoint before it is destroyed.")]
        [Min(0f)] public float DespawnDelay = 1.5f;

        [Header("Impact")]
        [Tooltip("Radius around the canoe centre that counts as a bird strike.")]
        [Min(0f)] public float HitRadius = 3.5f;

        [Tooltip("Velocity change applied to the canoe along the flock direction.")]
        [Min(0f)] public float ImpactSpeed = 6f;

        [Tooltip("Roll rate impulse around the canoe forward axis, in radians per second.")]
        [Min(0f)] public float ImpactRoll = 1.2f;

        [Tooltip("Pitch rate impulse around the canoe right axis, in radians per second.")]
        [Min(0f)] public float ImpactPitch = 0.8f;

        [Tooltip("Yaw rate impulse around the canoe up axis, in radians per second.")]
        [Min(0f)] public float ImpactYaw = 0.5f;

        [Tooltip("Extra impact strength at the maximum flock size.")]
        [Range(0f, 2f)] public float ImpactSizeBonus = 0.5f;
    }
}
