using SolarHarmony.Config;
using UnityEngine;

namespace ChasseGalerie
{
    [RegisterConfig("Player")]
    public sealed class PlayerConfig : ScriptableObject
    {
        [Tooltip("Rotate the player rig once at spawn so the headset's initial gaze follows the canoe's forward. Off by default: the player keeps the scene setup.")]
        public bool AlignSpawnHeading = false;
    }
}
