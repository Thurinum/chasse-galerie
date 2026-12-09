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

        [Header("VFX")]
        [Tooltip("Material used for the bird pop smoke. Needs Universal Render Pipeline/Particles/Unlit with alpha blending.")]
        public Material BirdPopMaterial;

        [Header("Trail")]
        [Tooltip("Target length of the red trail behind each bird, in metres. The trail lifetime adapts to speed to hold this length.")]
        [Min(0f)] public float TrailLength = 20f;

        [Tooltip("Shortest trail lifetime, in seconds. Keeps a readable streak when the bird brakes.")]
        [Min(0.05f)] public float TrailMinTime = 0.9f;

        [Tooltip("Longest trail lifetime, in seconds.")]
        [Min(0.05f)] public float TrailMaxTime = 4f;

        [Tooltip("Highest spawn height above the player, in metres.")]
        [Min(0f)] public float MaxSpawnHeightAbovePlayer = 50f;

        [Tooltip("Lowest spawn height above the terrain, in metres. Keeps birds above the canopy.")]
        [Min(0f)] public float CanopyHeight = 35f;

        [Tooltip("Shortest wait between flocks, in seconds.")]
        [Min(0f)] public float MinSpawnInterval = 7f;

        [Tooltip("Longest wait between flocks, in seconds.")]
        [Min(0f)] public float MaxSpawnInterval = 18f;

        [Tooltip("Fewest birds in a flock.")]
        [Min(1)] public int MinFlockSize = 1;

        [Tooltip("Most birds in a flock.")]
        [Min(1)] public int MaxFlockSize = 10;

        [Tooltip("Horizontal spacing between birds in a flock, in metres.")]
        [Min(0f)] public float FlockSpacing = 12f;

        [Tooltip("Minimum direction change between consecutive flocks, in degrees.")]
        [Range(0f, 180f)] public float MinDirectionChange = 120f;

        [Tooltip("Hard cap on live birds, so the Quest 3S frame and audio budgets stay bounded.")]
        [Min(0)] public int MaxBirds = 40;

        [Header("Flight")]
        [Tooltip("Cruise speed of the bird in metres per second.")]
        [Min(0f)] public float Speed = 22f;

        [Tooltip("Maximum acceleration the bird can steer with, in metres per second squared.")]
        [Min(0f)] public float MaxAcceleration = 120f;

        [Tooltip("How quickly the bird corrects its heading toward the intercept point.")]
        [Min(0.01f)] public float SteeringResponsiveness = 8f;

        [Tooltip("Distance from the player head at which the bird counts as a hit, in metres.")]
        [Min(0f)] public float HitRadius = 1.5f;

        [Tooltip("Euler offset applied to the bird model on top of its flight direction.")]
        public Vector3 FacingOffsetEuler;

        [Header("Flock")]
        [Tooltip("Half-angle of the front/side arc around the canoe heading, in degrees. Hits only count inside this arc, so the rear stays safe.")]
        [Range(0f, 180f)] public float AttackArcDegrees = 120f;

        [Tooltip("Boid neighbour radius, in metres.")]
        [Min(0f)] public float NeighborRadius = 20f;

        [Tooltip("Distance below which birds push apart, in metres.")]
        [Min(0f)] public float SeparationDistance = 8f;

        [Min(0f)] public float SeparationWeight = 1.8f;

        [Min(0f)] public float AlignmentWeight = 0.8f;

        [Min(0f)] public float CohesionWeight = 0.6f;

        [Header("Attack Run")]
        [Tooltip("Rush speed as a multiple of the canoe speed while overtaking from behind.")]
        [Min(0f)] public float RushSpeedMultiplier = 1.6f;

        [Tooltip("Extra rush speed above the canoe, in metres per second.")]
        [Min(0f)] public float RushSpeedBonus = 12f;

        [Tooltip("Vertical clearance above or below the canoe during the rush, in metres.")]
        [Min(0f)] public float RushClearance = 5f;

        [Tooltip("Per-bird jitter on the rush clearance, in metres.")]
        [Min(0f)] public float RushClearanceJitter = 2f;

        [Tooltip("How far ahead of the canoe the rush aims, in metres.")]
        [Min(0f)] public float RushLeadDistance = 40f;

        [Tooltip("Brake speed as a fraction of the canoe speed. Keep well below 1 so the canoe catches up.")]
        [Range(0f, 1f)] public float BrakeSpeedMultiplier = 0.3f;

        [Tooltip("Lowest brake speed, in metres per second.")]
        [Min(0f)] public float MinBrakeSpeed = 2f;

        [Tooltip("Vertical offset above or below the canoe while braking. 0 puts the bird directly in the path.")]
        [Min(0f)] public float BrakeClearance = 0f;

        [Tooltip("Look-ahead used to fly the braking bird in a straight line, in metres.")]
        [Min(1f)] public float BrakeLeadDistance = 30f;

        [Tooltip("How far ahead the bird must get before it stops rushing and brakes, in metres.")]
        [Min(0f)] public float StateLeadDistance = 40f;

        [Tooltip("Per-bird jitter on the brake lead, so a flock does not brake as one wall.")]
        [Min(0f)] public float StateLeadJitter = 10f;

        [Tooltip("How far behind the canoe the bird must fall before it rushes again, in metres.")]
        [Min(0f)] public float StateTrailDistance = 4f;

        [Tooltip("Minimum seconds spent braking before the bird can rush again, so the pass has a readable dodge window.")]
        [Min(0f)] public float BrakeHoldTime = 2f;

        [Tooltip("Distance at which a bird eases into its attack point instead of overshooting, in metres.")]
        [Min(1f)] public float ArriveRadius = 12f;

        [Header("Grab")]
        [Tooltip("World-space grab collider radius, in metres.")]
        [Min(0.1f)] public float GrabRadius = 3.75f;

        [Tooltip("Distance at which the grab collider and interactable are created, in metres. Keeps far birds cheap.")]
        [Min(0f)] public float GrabSetupDistance = 12f;

        [Header("Impact")]
        [Tooltip("Roll spin added to the canoe, in radians per second.")]
        [Min(0f)] public float SideRollImpulse = 2f;

        [Tooltip("Pitch spin added to the canoe, in radians per second.")]
        [Min(0f)] public float SidePitchImpulse = 0.5f;

        [Tooltip("Extra pitch spin when the bird comes in from above, in radians per second.")]
        [Min(0f)] public float TopPitchImpulse = 1f;

        [Tooltip("Linear velocity added to the canoe along the impact direction, in metres per second.")]
        [Min(0f)] public float LinearImpulse = 2f;

        [Tooltip("Downward velocity added to the canoe on a hit from above, in metres per second.")]
        [Min(0f)] public float TopDownImpulse = 0.1f;

        [Tooltip("Multiplier applied to the whole impact, spin included.")]
        [Min(0f)] public float ImpactForceMultiplier = 1f;

        [Tooltip("Hard cap on the canoe speed produced by a bird hit, in metres per second.")]
        [Min(1f)] public float MaxImpactSpeed = 8f;

        [Tooltip("Yaw spin added to the canoe on a hit, in radians per second.")]
        [Min(0f)] public float YawSpinImpulse = 2.5f;

        [Tooltip("Random spin added around every axis, in radians per second.")]
        [Min(0f)] public float RandomSpinImpulse = 1.5f;

        [Tooltip("Seconds the canoe's auto-levelling and angular drag are weakened after a hit.")]
        [Min(0f)] public float DestabilizeDuration = 1.5f;

        [Tooltip("Scale applied to auto-levelling while destabilized. Lower forces the player to stabilize.")]
        [Range(0f, 1f)] public float DestabilizeLevelScale = 0.2f;
    }
}
