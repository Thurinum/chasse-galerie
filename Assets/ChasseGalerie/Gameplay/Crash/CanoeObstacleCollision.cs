using ChasseGalerie.ProceduralTerrain;
using UnityEngine;

namespace ChasseGalerie.Gameplay
{
    public sealed class CanoeObstacleCollision : MonoBehaviour, ITerrainPointHitHandler
    {
        [SerializeField] private TerrainPointHitDetector detector;
        [SerializeField] private GameObject impactVfx;
        [SerializeField] private float armDelay = 1f;
        [SerializeField] private float minImpactSpeed = 2f;
        [SerializeField] private float vfxLifetime = 2f;

        private CanoeCrashSequence _crashSequence;
        private Rigidbody _body;
        private float _armedAt;
        private bool _triggered;

        private static Material _impactMaterial;

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _crashSequence = GetComponent<CanoeCrashSequence>();
            _armedAt = Time.time + armDelay;

            if (detector == null)
                detector = GetComponentInChildren<TerrainPointHitDetector>();
        }

        public void OnTerrainPointEnter(TerrainPointHit hit)
        {
            if (_triggered || Time.time < _armedAt)
                return;

            if (_body != null && _body.linearVelocity.magnitude < minImpactSpeed)
                return;

            _triggered = true;

            SpawnVfx(hit);
            _crashSequence?.Begin();
        }

        public void OnTerrainPointExit(TerrainPointHit hit)
        {
        }

        private void SpawnVfx(TerrainPointHit hit)
        {
            var position = hit.WorldBounds.ClosestPoint(transform.position);

            if (impactVfx != null)
            {
                var instance = Instantiate(impactVfx, position, Quaternion.identity);

                foreach (var system in instance.GetComponentsInChildren<ParticleSystem>())
                    system.Play();

                Destroy(instance, vfxLifetime);
                return;
            }

            var burst = new GameObject("Obstacle Impact") { transform = { position = position } };
            var particles = burst.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = particles.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 6.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.4f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.55f, 0.38f, 0.2f),
                new Color(0.75f, 0.55f, 0.3f));
            main.gravityModifier = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 64;

            var emission = particles.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 32) });

            var shape = particles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.35f;

            var particleRenderer = burst.GetComponent<ParticleSystemRenderer>();
            particleRenderer.sharedMaterial = ImpactMaterial();

            particles.Play();
            Destroy(burst, vfxLifetime);
        }

        private static Material ImpactMaterial()
        {
            if (_impactMaterial != null)
                return _impactMaterial;

            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
                shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");

            if (shader == null)
                return null;

            _impactMaterial = new Material(shader) { name = "Impact Burst (Runtime)" };
            return _impactMaterial;
        }
    }
}
