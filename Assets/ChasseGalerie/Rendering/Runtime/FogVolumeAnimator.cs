using UnityEngine;

namespace ChasseGalerie.Rendering
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(WeatherVolume))]
    [AddComponentMenu("Chasse Galerie/Rendering/Fog Volume Animator")]
    public sealed class FogVolumeAnimator : MonoBehaviour
    {
        [SerializeField] private Color emberColor = new(0.22f, 0.01f, 0.004f, 1f);
        [SerializeField] private Color bloodColor = new(0.62f, 0.035f, 0.01f, 1f);
        [SerializeField] private Color flameColor = new(1f, 0.38f, 0.04f, 1f);
        [SerializeField] private Color flameTipColor = new(1f, 0.72f, 0.1f, 1f);

        [Tooltip("Seconds for one full sweep of the red gradient.")]
        [Min(0.1f)] [SerializeField] private float cycleSeconds = 8f;

        [Tooltip("Seconds between flame flickers at the bottom of the fog.")]
        [Min(0.1f)] [SerializeField] private float flameSeconds = 2.4f;

        [Tooltip("How much the fog density breathes, as a fraction of the volume's density.")]
        [Range(0f, 1f)] [SerializeField] private float densityVariation = 0.18f;

        private WeatherVolume _volume;
        private float _colorSeed;
        private float _flameSeed;
        private float _densitySeed;
        private float _baseDensity;

        private void Awake()
        {
            _volume = GetComponent<WeatherVolume>();
            _baseDensity = _volume.FogDensity;
            _colorSeed = Random.value * 64f;
            _flameSeed = Random.value * 64f;
            _densitySeed = Random.value * 64f;
        }

        private void Update()
        {
            var time = Time.time / Mathf.Max(0.1f, cycleSeconds);
            var flameTime = Time.time / Mathf.Max(0.1f, flameSeconds);

            var color = Color.Lerp(emberColor, bloodColor, Mathf.PerlinNoise(_colorSeed, time));
            var flame = Color.Lerp(flameColor, flameTipColor, Mathf.PerlinNoise(_flameSeed, flameTime));
            var pulse = Mathf.PerlinNoise(_densitySeed, time) * 2f - 1f;

            _volume.SetFogColors(color, flame);
            _volume.SetFogDensity(_baseDensity * (1f + densityVariation * pulse));
        }
    }
}
