using UnityEngine;
using UnityEngine.Rendering;

namespace ChasseGalerie.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class DestinationTrail : MonoBehaviour
    {
        private const int MaxMotes = 512;

        private static Texture2D _moteTexture;
        private static Material _moteMaterial;

        private ParticleSystem _system;
        private ParticleSystem.Particle[] _buffer;
        private Transform _canoe;
        private Vector3 _goal;
        private DestinationConfig _config;
        private float _phase;

        public static DestinationTrail Create(Transform canoe, Vector3 goal, DestinationConfig config)
        {
            if (canoe == null || config == null)
                return null;

            var host = new GameObject("Destination Trail");
            var trail = host.AddComponent<DestinationTrail>();
            trail.Build(canoe, goal, config);
            return trail;
        }

        private void Build(Transform canoe, Vector3 goal, DestinationConfig config)
        {
            _canoe = canoe;
            _goal = goal;
            _config = config;

            var count = Mathf.Clamp(config.TrailMotes, 4, MaxMotes);
            _buffer = new ParticleSystem.Particle[count];

            _system = gameObject.AddComponent<ParticleSystem>();

            var main = _system.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.startLifetime = 100000f;
            main.startSize = Mathf.Max(0.05f, config.TrailMoteSize);
            main.startColor = Color.white;
            main.gravityModifier = 0f;
            main.maxParticles = count;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;

            var emission = _system.emission;
            emission.enabled = false;

            var shape = _system.shape;
            shape.enabled = false;

            var velocity = _system.velocityOverLifetime;
            velocity.enabled = false;

            var renderer = GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.sharedMaterial = MoteMaterial();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            _system.Play();
        }

        private void LateUpdate()
        {
            if (_system == null || _canoe == null || _buffer == null)
                return;

            var from = _canoe.position + Vector3.up * 1.4f;
            var delta = _goal - from;
            var distance = delta.magnitude;

            if (distance < 2f)
            {
                _system.Clear();
                return;
            }

            var direction = delta / distance;
            var length = Mathf.Min(Mathf.Max(10f, _config.TrailLength), distance);
            var end = from + direction * length;

            var right = Vector3.Cross(Vector3.up, direction);

            if (right.sqrMagnitude < 0.0001f)
                right = Vector3.right;
            else
                right.Normalize();

            var speed = Mathf.Max(0f, _config.TrailSpeed) / Mathf.Max(1f, length);
            _phase = Mathf.Repeat(_phase + Time.deltaTime * speed, 1f);

            var time = Time.time;
            var colorA = _config.TrailColor;
            var colorB = _config.TrailColorAlt;
            var count = _buffer.Length;

            for (var i = 0; i < count; i++)
            {
                var t = Mathf.Repeat(_phase + i / (float)count, 1f);

                var position = Vector3.Lerp(from, end, t)
                               + Vector3.up * (Mathf.Sin(t * 11f + time * 1.1f + i) * 0.8f)
                               + right * (Mathf.Cos(t * 8f + time * 0.7f + i) * 0.8f);

                var fade = Mathf.Clamp01(t / 0.12f) * Mathf.Clamp01((1f - t) / 0.32f);
                var size = _config.TrailMoteSize * (0.45f + 0.55f * Mathf.Sin(t * Mathf.PI));
                var color = i % 2 == 0 ? colorA : colorB;

                var particle = _buffer[i];
                particle.position = position;
                particle.velocity = Vector3.zero;
                particle.startSize = size;
                particle.startLifetime = 100000f;
                particle.remainingLifetime = 100000f;
                particle.startColor = new Color(color.r, color.g, color.b, color.a * fade);
                _buffer[i] = particle;
            }

            _system.SetParticles(_buffer, count);
        }

        private static Material MoteMaterial()
        {
            if (_moteMaterial != null)
                return _moteMaterial;

            var shader = Shader.Find("Legacy Shaders/Particles/Additive");

            if (shader == null)
                shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");

            if (shader == null)
                return null;

            var texture = MoteTexture();
            _moteMaterial = new Material(shader) { name = "Destination Trail (Runtime)" };
            _moteMaterial.mainTexture = texture;
            _moteMaterial.SetTexture("_BaseMap", texture);
            _moteMaterial.SetColor("_BaseColor", Color.white);
            _moteMaterial.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            return _moteMaterial;
        }

        private static Texture2D MoteTexture()
        {
            if (_moteTexture != null)
                return _moteTexture;

            const int size = 64;
            _moteTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Destination Trail Mote",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };

            var pixels = new Color[size * size];

            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var u = (x + 0.5f) / size * 2f - 1f;
                    var v = (y + 0.5f) / size * 2f - 1f;
                    var falloff = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v));
                    var alpha = falloff * falloff;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            _moteTexture.SetPixels(pixels);
            _moteTexture.Apply();
            return _moteTexture;
        }
    }
}
