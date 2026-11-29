using SolarHarmony.Config;
using UnityEngine;

namespace ChasseGalerie
{
    [RegisterConfig("Player")]
    public sealed class PlayerConfig : ScriptableObject
    {
        [Tooltip("Rotate the player rig once at spawn so the headset's initial gaze follows the canoe's forward. Off by default: the player keeps the scene setup.")]
        public bool AlignSpawnHeading = false;

        [Tooltip("Canoe-local offset applied to the Player when recentering. Negative X is left, positive Z is forward.")]
        public Vector3 RecenterOffset = new(-0.05f, 0f, 0.097f);
    }
}
