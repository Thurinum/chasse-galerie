using UnityEngine;

namespace ChasseGalerie.Rendering
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("Chasse Galerie/Rendering/Gradient Fog Settings")]
    public sealed class GradientFogSettings : MonoBehaviour
    {
        [Header("Height Fog")]
        [Tooltip("Extinction per metre at the base height. Weather volumes add to this, and the sky absorbs the same tint.")]
        [Min(0f)] [SerializeField] private float density = 0.0022f;
        [Tooltip("World height where the fog layer is thickest; it thins out above this.")]
        [SerializeField] private float baseHeight;
        [Tooltip("How quickly the fog thins with height, per metre.")]
        [Min(0f)] [SerializeField] private float heightFalloff = 0.012f;

        [Header("Fake Scattering")]
        [Tooltip("Cheap forward-scatter glow added around the sun direction. Keep low for Quest.")]
        [Range(0f, 2f)] [SerializeField] private float scatterStrength = 0.45f;
        [Tooltip("Tightness of the forward lobe. Higher concentrates the glow around the sun.")]
        [Range(1f, 32f)] [SerializeField] private float scatterPower = 6f;
        [Tooltip("Tint of the scattered light, multiplied by the sky's sun-side fog colour.")]
        [SerializeField] private Color scatterTint = new Color(1f, 0.92f, 0.8f, 1f);

        private void OnEnable()
        {
            Apply();
        }

        private void OnValidate()
        {
            Apply();
        }

        public void Apply()
        {
            GradientFog.SetFog(density, baseHeight, heightFalloff, scatterStrength, scatterPower, scatterTint);
        }
    }
}
