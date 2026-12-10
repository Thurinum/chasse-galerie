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
        [Min(0f)] public float TrailLength = 4f;

        [Tooltip("Shortest trail lifetime, in seconds. Keeps a readable streak when a bird slows down.")]
        [Min(0.05f)] public float TrailMinTime = 0.3f;

        [Tooltip("Longest trail lifetime, in seconds.")]
        [Min(0.05f)] public float TrailMaxTime = 2f;

        [Header("Spawning")]
        [Tooltip("Distance ahead of the player at which flocks appear, in metres. Set to 0 to use the terrain fog radius.")]
        [Min(0f)] public float SpawnDistance = 0f;

        [Tooltip("Vertical scatter of the spawn positions around the player head, in metres, so the curtain has some depth.")]
        [Min(0f)] public float SpawnHeightSpread = 8f;

        [Tooltip("Minimum height above the terrain at spawn, in metres. Only lifts a bird that would otherwise start inside the ground; the curtain itself sits at the paddler's head height.")]
        [Min(0f)] public float MinHeightAboveGround = 3f;

        [Tooltip("Shortest wait between flocks, in seconds. Keep it short: it only refills the birds that have been passed.")]
        [Min(0f)] public float MinSpawnInterval = 0.5f;

        [Tooltip("Longest wait between flocks, in seconds.")]
        [Min(0f)] public float MaxSpawnInterval = 1.5f;

        [Tooltip("Fewest birds in a flock.")]
        [Min(1)] public int MinFlockSize = 1;

        [Tooltip("Most birds in a flock.")]
        [Min(1)] public int MaxFlockSize = 2;

        [Tooltip("Hard cap on live birds, so the Quest 3S frame and audio budgets stay bounded.")]
        [Min(0)] public int MaxBirds = 10;

        [Header("Flight")]
        [Tooltip("Distance from the player head at which the bird counts as a hit, in metres.")]
        [Min(0f)] public float HitRadius = 1.5f;

        [Tooltip("Euler offset applied to the bird model on top of its flight direction.")]
        public Vector3 FacingOffsetEuler;

        [Tooltip("Half-angle of the front arc around the canoe heading, in degrees. Hits only count inside this arc, so the rear stays safe.")]
        [Range(0f, 180f)] public float AttackArcDegrees = 120f;

        [Header("Curtain")]
        [Tooltip("Steady drift speed of the curtain toward the player, in metres per second. Keep it low: the canoe does the closing, the birds are obstacles.")]
        [Min(0f)] public float AdvanceSpeed = 4f;

        [Tooltip("How fast a bird corrects its altitude toward the paddler's head, in metres per second. Keeps the curtain at head height instead of staying high.")]
        [Min(0f)] public float AltitudeSpeed = 10f;

        [Tooltip("How quickly a bird corrects its heading toward the player. Low values make it drift on its line instead of homing.")]
        [Min(0.01f)] public float AdvanceSteering = 1.2f;

        [Tooltip("Maximum acceleration while drifting, in metres per second squared. Caps how hard a bird can chase a turn.")]
        [Min(0f)] public float AdvanceMaxAcceleration = 6f;

        [Tooltip("Fraction of its lane offset a bird keeps as it closes. Lower values funnel the curtain toward the canoe, higher values keep the gaps open.")]
        [Range(0f, 1f)] public float AdvanceAimKeep = 0.6f;

        [Tooltip("Half width of the curtain that birds spread across in front of the canoe, in metres. Lanes are random within this band, so some birds line up with the canoe and some pass wide.")]
        [Min(0f)] public float CurtainHalfWidth = 35f;

        [Tooltip("Vertical offset of a bird from the player head, in metres. Keep it near zero so birds actually threaten the paddler.")]
        [Min(0f)] public float CurtainClearance = 0f;

        [Tooltip("Per-bird jitter on the curtain clearance, in metres, so birds do not share an exact altitude.")]
        [Min(0f)] public float CurtainClearanceJitter = 1.2f;

        [Tooltip("How far behind the canoe a bird must fall before it is removed, in metres. Keeps passed birds from escorting the canoe.")]
        [Min(0f)] public float DespawnBehindDistance = 150f;

        [Tooltip("Distance at which a bird plays its 3D cue, in metres.")]
        [Min(0f)] public float CueDistance = 90f;

        [Tooltip("Boid neighbour radius used for separation, in metres.")]
        [Min(0f)] public float NeighborRadius = 20f;

        [Tooltip("Distance below which birds push each other apart, in metres. Keeps the curtain from collapsing into a clump.")]
        [Min(0f)] public float SeparationDistance = 12f;

        [Min(0f)] public float SeparationWeight = 1.8f;

        [Header("Grab")]
        [Tooltip("World-space grab collider radius, in metres.")]
        [Min(0.1f)] public float GrabRadius = 3.75f;

        [Tooltip("Distance at which the grab collider and interactable are created, in metres. Keeps far birds cheap.")]
        [Min(0f)] public float GrabSetupDistance = 12f;

        [Header("Impact")]
        [Tooltip("Worst-case total rotation one hit may produce, in degrees. The added spin rate is capped so the destabilised drag budget cannot carry the canoe past this angle. 0 disables the cap.")]
        [Min(0f)] public float MaxImpactSpinDegrees = 95f;

        [Tooltip("Roll spin added to the canoe, in radians per second, before ImpactForceMultiplier.")]
        [Min(0f)] public float SideRollImpulse = 0.7f;

        [Tooltip("Pitch spin added to the canoe, in radians per second, before ImpactForceMultiplier.")]
        [Min(0f)] public float SidePitchImpulse = 0.3f;

        [Tooltip("Extra pitch spin when the bird comes in from above, in radians per second, before ImpactForceMultiplier.")]
        [Min(0f)] public float TopPitchImpulse = 0.6f;

        [Tooltip("Linear velocity added to the canoe along the impact direction, in metres per second.")]
        [Min(0f)] public float LinearImpulse = 6f;

        [Tooltip("Downward velocity added to the canoe on a hit from above, in metres per second.")]
        [Min(0f)] public float TopDownImpulse = 1.5f;

        [Tooltip("Multiplier applied to the whole impact, spin included. The spin is clamped after this multiplier.")]
        [Min(0f)] public float ImpactForceMultiplier = 1f;

        [Tooltip("Hard cap on the canoe speed produced by a bird hit, in metres per second.")]
        [Min(1f)] public float MaxImpactSpeed = 40f;

        [Tooltip("Yaw spin added to the canoe on a hit, in radians per second, before ImpactForceMultiplier.")]
        [Min(0f)] public float YawSpinImpulse = 0.45f;

        [Tooltip("Random spin added around every axis, in radians per second, before ImpactForceMultiplier.")]
        [Min(0f)] public float RandomSpinImpulse = 0.15f;

        [Tooltip("Seconds the canoe's auto-levelling and angular drag are weakened after a hit. Keep it short so the spin dies before it reads as tumbling.")]
        [Min(0f)] public float DestabilizeDuration = 1.8f;

        [Tooltip("Scale applied to auto-levelling while destabilized. Lower forces the player to stabilize.")]
        [Range(0f, 1f)] public float DestabilizeLevelScale = 0.35f;
    }
}
