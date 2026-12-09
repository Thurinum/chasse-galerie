using UnityEngine;
using UnityEngine.Rendering;

namespace ChasseGalerie.Gameplay.Flock
{
    public static class BirdPopVfx
    {
        private static Material _material;
        private static Texture2D _texture;

        public static void Spawn(Vector3 position)
        {
            var host = new GameObject("Bird Pop");
            host.transform.position = position;

            var particles = host.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = particles.main;
            main.duration = 0.5f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.02f, 0.02f, 0.02f, 0.95f),
                new Color(0.14f, 0.14f, 0.14f, 0.75f));
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.04f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 32;

            var emission = particles.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });

            var shape = particles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.25f;

            var color = particles.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.03f, 0.03f, 0.03f), 0f),
                    new GradientColorKey(new Color(0.16f, 0.16f, 0.16f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.95f, 0f),
                    new GradientAlphaKey(0f, 1f)
                });
            color.color = gradient;

            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 2.2f));

            var renderer = host.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = SmokeMaterial();

            particles.Play();
            Object.Destroy(host, 1.2f);
        }

        private static Material SmokeMaterial()
        {
            if (_material != null)
                return _material;

            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");

            if (shader == null)
                shader = Shader.Find("Particles/Standard Unlit");

            if (shader == null)
                return null;

            _material = new Material(shader) { name = "Bird Pop Smoke (Runtime)" };
            _material.SetTexture("_BaseMap", SmokeTexture());
            _material.SetFloat("_Surface", 1f);
            _material.SetFloat("_Blend", 0f);
            _material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            _material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            _material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            _material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            _material.SetFloat("_ZWrite", 0f);
            _material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _material.renderQueue = (int)RenderQueue.Transparent;
            return _material;
        }

        private static Texture2D SmokeTexture()
        {
            if (_texture != null)
                return _texture;

            const int size = 32;
            _texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Bird Pop Smoke (Runtime)"
            };

            var pixels = new Color32[size * size];
            var center = (size - 1) * 0.5f;

            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var dx = (x - center) / center;
                    var dy = (y - center) / center;
                    var alpha = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    alpha *= alpha;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            _texture.SetPixels32(pixels);
            _texture.Apply();
            return _texture;
        }
    }
}
