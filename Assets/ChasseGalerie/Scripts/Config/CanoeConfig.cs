using SolarHarmony.Config;
using UnityEngine;

namespace ChasseGalerie
{
    [RegisterConfig("Canoe")]
    public sealed class CanoeConfig : ScriptableObject
    {
        [Tooltip("Rigidbody inertia tensor applied to the canoe hull.")]
        public Vector3 InertiaTensor = new(280f, 200f, 30f);
    }
}
