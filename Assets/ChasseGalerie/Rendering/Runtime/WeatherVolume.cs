using UnityEngine;

namespace ChasseGalerie.Rendering
{
    public enum WeatherKind
    {
        Snow,
        Rain
    }

    [DisallowMultipleComponent]
    [AddComponentMenu("Chasse Galerie/Rendering/Weather Volume")]
    public sealed class WeatherVolume : MonoBehaviour
    {
        [Header("Region")]
        [SerializeField] WeatherKind kind = WeatherKind.Snow;
        [SerializeField] int priority;
        [SerializeField] Vector3 size = new Vector3(48f, 14f, 48f);
        [Min(0.01f)] [SerializeField] float blendDistance = 4f;

        [Header("Precipitation")]
        [Min(0)] [SerializeField] int particleCount = 6000;
        [Tooltip("Multiplier applied to the particle count when computing density. Raise it to thicken precipitation without changing the flake size.")]
        [Min(1f)] [SerializeField] float particleCountMultiplier = 1f;
        [Min(0.0001f)] [SerializeField] float particleRadius = 0.04f;
        [SerializeField] Color precipitationColor = new Color(0.93f, 0.96f, 1f, 1f);
        [SerializeField] Color precipitationNightColor = new Color(0.34f, 0.4f, 0.52f, 1f);
        [Min(0f)] [SerializeField] float fallSpeed = 1.4f;
        [SerializeField] Vector3 wind = new Vector3(1.1f, 0f, 0.55f);
        [Min(0f)] [SerializeField] float turbulence = 0.45f;
        [Min(1f)] [SerializeField] float rainStretch = 28f;
        [Min(1f)] [SerializeField] float viewDistance = 14f;
        [Tooltip("Precipitation density kept while this volume is active, so switching weather does not hide the precipitation already falling. The volume's own density is reached at full weight.")]
        [Range(0f, 1f)] [SerializeField] float precipitationDensityFloor;

        [Header("Fog")]
        [Tooltip("Adds an overcast layer on top of the sky atmosphere. The fog colour always comes from the sky, so this also changes the sky backdrop.")]
        [SerializeField] bool overrideFog = true;
        [Tooltip("Haze tint multiplied into the sky colour. The object fog matches the tinted sky.")]
        [SerializeField] Color fogColor = new Color(0.66f, 0.7f, 0.76f, 1f);
        [SerializeField] Color fogNightColor = new Color(0.16f, 0.2f, 0.27f, 1f);
        [Tooltip("Colour of the fog looking down, used by absolute fog volumes.")]
        [SerializeField] Color fogGroundColor = new Color(1f, 0.32f, 0.03f, 1f);
        [Tooltip("Extinction per metre added to the sky atmosphere's base fog density.")]
        [Min(0f)] [SerializeField] float fogDensity = 0.006f;
        [Tooltip("How strongly the weather greys out the sky and fog.")]
        [Range(0f, 1f)] [SerializeField] float fogHaze = 0.45f;
        [Tooltip("Exponent applied to the volume weight while ramping fog. 1 is linear; higher values keep the air clear until the player is well inside the volume, based on elevation.")]
        [Min(1f)] [SerializeField] float fogRampPower = 10f;
        [Tooltip("Use this volume's fog instead of blending it with the other volumes, as long as it has the highest priority.")]
        [SerializeField] bool exclusiveFog;
        [Tooltip("Use the fog colour directly instead of multiplying it by the sky colour. Requires Exclusive Fog.")]
        [SerializeField] bool absoluteFogColor;

        [SerializeField, HideInInspector] WeatherKind appliedKind = WeatherKind.Snow;

        public int Priority => priority;
        public Vector3 Size => size;
        public bool OverridesFog => overrideFog;
        public float FogDensity => fogDensity;
        public float FogHaze => fogHaze;
        public float FogRampPower => Mathf.Max(1f, fogRampPower);
        public bool ExclusiveFog => exclusiveFog;
        public bool AbsoluteFogColor => absoluteFogColor;
        public Color FogGroundColor => fogGroundColor;

        public void SetFogColors(Color color, Color groundColor)
        {
            fogColor = color;
            fogNightColor = color;
            fogGroundColor = groundColor;
        }

        public void SetFogDensity(float value)
        {
            fogDensity = Mathf.Max(0f, value);
        }

        public void SetBlendDistance(float value)
        {
            blendDistance = Mathf.Max(0.01f, value);
        }

        public void SetPrecipitationDensityFloor(float value)
        {
            precipitationDensityFloor = Mathf.Clamp01(value);
        }

        void OnEnable()
        {
            WeatherSystem.Register(this);
        }

        void OnDisable()
        {
            WeatherSystem.Unregister(this);
        }

        void OnValidate()
        {
            size = Vector3.Max(size, new Vector3(0.1f, 0.1f, 0.1f));
            blendDistance = Mathf.Max(0.01f, blendDistance);
            viewDistance = Mathf.Max(1f, viewDistance);
            rainStretch = Mathf.Max(1f, rainStretch);

            if (appliedKind != kind)
            {
                appliedKind = kind;
                ApplyKindPreset();
            }
        }

        void ApplyKindPreset()
        {
            if (kind == WeatherKind.Rain)
            {
                particleCount = 5200;
                particleRadius = 0.012f;
                fallSpeed = 11f;
                turbulence = 0.06f;
                viewDistance = 16f;
                precipitationColor = new Color(0.74f, 0.8f, 0.9f, 1f);
                precipitationNightColor = new Color(0.22f, 0.27f, 0.38f, 1f);
                return;
            }

            particleCount = 6000;
            particleRadius = 0.04f;
            fallSpeed = 1.4f;
            turbulence = 0.45f;
            viewDistance = 14f;
            precipitationColor = new Color(0.93f, 0.96f, 1f, 1f);
            precipitationNightColor = new Color(0.34f, 0.4f, 0.52f, 1f);
        }

        public float EvaluateWeight(Vector3 worldPosition)
        {
            var local = transform.InverseTransformPoint(worldPosition);
            var half = size * 0.5f;
            var inside = Mathf.Min(
                half.x - Mathf.Abs(local.x),
                Mathf.Min(half.y - Mathf.Abs(local.y), half.z - Mathf.Abs(local.z)));

            return Mathf.Clamp01(inside / blendDistance);
        }

        public Color EvaluateFogColor(float nightFactor)
        {
            return Color.Lerp(fogColor, fogNightColor, nightFactor);
        }

        internal PrecipitationState BuildState(float weight, int capacity)
        {
            var multiplier = particleCountMultiplier > 0f ? particleCountMultiplier : 1f;
            var full = Mathf.Clamp01((float)particleCount * multiplier / Mathf.Max(1, capacity));

            return new PrecipitationState
            {
                Density = Mathf.Lerp(precipitationDensityFloor, full, Mathf.Clamp01(weight)),
                Radius = particleRadius,
                FallSpeed = fallSpeed,
                Turbulence = turbulence,
                Stretch = kind == WeatherKind.Rain ? rainStretch : 1f,
                ViewDistance = viewDistance,
                Wind = wind,
                Color = precipitationColor,
                NightColor = precipitationNightColor
            };
        }

        void OnDrawGizmos()
        {
            Gizmos.matrix = transform.localToWorldMatrix;

            Gizmos.color = kind == WeatherKind.Rain
                ? new Color(0.35f, 0.6f, 1f, 0.7f)
                : new Color(0.9f, 0.95f, 1f, 0.7f);
            Gizmos.DrawWireCube(Vector3.zero, size);

            var inner = Vector3.Max(size - Vector3.one * (blendDistance * 2f), Vector3.zero);
            Gizmos.color = new Color(1f, 1f, 1f, 0.18f);
            Gizmos.DrawWireCube(Vector3.zero, inner);
        }
    }
}
