using UnityEngine;
using UnityEngine.Rendering;

namespace ChasseGalerie.Rendering
{
    internal sealed class PrecipitationRenderer
    {
        static readonly int BoxSizeId = Shader.PropertyToID("_WeatherBoxSize");
        static readonly int AnchorId = Shader.PropertyToID("_WeatherAnchor");
        static readonly int WindId = Shader.PropertyToID("_WeatherWind");
        static readonly int FallId = Shader.PropertyToID("_WeatherFall");
        static readonly int TurbulenceId = Shader.PropertyToID("_WeatherTurbulence");
        static readonly int DiscId = Shader.PropertyToID("_WeatherDisc");
        static readonly int ViewDistanceId = Shader.PropertyToID("_WeatherViewDistance");
        static readonly int NearFadeId = Shader.PropertyToID("_WeatherNearFade");
        static readonly int EdgeFadeId = Shader.PropertyToID("_WeatherEdgeFade");
        static readonly int ColorId = Shader.PropertyToID("_WeatherColor");
        static readonly int NightColorId = Shader.PropertyToID("_WeatherNightColor");
        static readonly int NightFactorId = Shader.PropertyToID("_WeatherNightFactor");

        const float NearFade = 0.35f;
        const float MaxPixelRadius = 10f;

        readonly GameObject _root;
        readonly MeshRenderer _renderer;
        readonly Mesh _mesh;
        readonly Material _material;

        public PrecipitationRenderer(int particleCapacity)
        {
            _mesh = PrecipitationMeshBuilder.Build(particleCapacity);

            var shader = Resources.Load<Shader>("WeatherPrecipitation");
            if (shader == null)
            {
                Debug.LogError("[Weather] Missing Resources/WeatherPrecipitation shader.");
                return;
            }

            _material = new Material(shader)
            {
                name = "Weather Precipitation",
                hideFlags = HideFlags.DontSave
            };

            _root = new GameObject("[Weather Precipitation]") { hideFlags = HideFlags.DontSave };
            Object.DontDestroyOnLoad(_root);

            _root.AddComponent<MeshFilter>().sharedMesh = _mesh;

            _renderer = _root.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = _material;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _renderer.enabled = false;
        }

        public void Render(in PrecipitationState state, float nightFactor, Vector3 cameraPosition)
        {
            if (_renderer == null || state.Density <= 0.0005f || state.Radius <= 0f)
            {
                if (_renderer != null) _renderer.enabled = false;
                return;
            }

            _renderer.enabled = true;
            _root.transform.position = cameraPosition;

            var box = new Vector3(state.ViewDistance * 2f, state.ViewDistance, state.ViewDistance * 2f);
            var edgeFade = Mathf.Max(1f, Mathf.Min(box.x, box.y, box.z) * 0.2f);

            Shader.SetGlobalVector(BoxSizeId, box);
            Shader.SetGlobalVector(AnchorId, cameraPosition);
            Shader.SetGlobalVector(WindId, state.Wind);
            Shader.SetGlobalVector(FallId, new Vector4(0f, -1f, 0f, state.FallSpeed));
            Shader.SetGlobalFloat(TurbulenceId, state.Turbulence);
            Shader.SetGlobalVector(DiscId, new Vector4(state.Radius, state.Stretch, MaxPixelRadius, state.Density));
            Shader.SetGlobalFloat(ViewDistanceId, state.ViewDistance);
            Shader.SetGlobalFloat(NearFadeId, NearFade);
            Shader.SetGlobalFloat(EdgeFadeId, edgeFade);
            Shader.SetGlobalColor(ColorId, state.Color);
            Shader.SetGlobalColor(NightColorId, state.NightColor);
            Shader.SetGlobalFloat(NightFactorId, nightFactor);
        }

        public void Dispose()
        {
            if (_root != null) Object.Destroy(_root);
            if (_mesh != null) Object.Destroy(_mesh);
            if (_material != null) Object.Destroy(_material);
        }
    }
}
