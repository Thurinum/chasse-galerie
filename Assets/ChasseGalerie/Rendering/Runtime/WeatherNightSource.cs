using UnityEngine;

namespace ChasseGalerie.Rendering
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Chasse Galerie/Rendering/Weather Night Source")]
    public sealed class WeatherNightSource : MonoBehaviour, IWeatherNightSource
    {
        [Range(0f, 1f)] [SerializeField] float nightFactor;

        public float NightFactor
        {
            get => nightFactor;
            set => nightFactor = Mathf.Clamp01(value);
        }

        void OnEnable()
        {
            WeatherSystem.NightSource = this;
        }

        void OnDisable()
        {
            if (ReferenceEquals(WeatherSystem.NightSource, this)) WeatherSystem.NightSource = null;
        }
    }
}
