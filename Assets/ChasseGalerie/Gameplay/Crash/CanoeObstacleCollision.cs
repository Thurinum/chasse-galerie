using ChasseGalerie.ProceduralTerrain;
using UnityEngine;

namespace ChasseGalerie.Gameplay
{
    public sealed class CanoeObstacleCollision : MonoBehaviour, ITerrainPointHitHandler
    {
        [SerializeField] private GameObject impactVfx;
        [SerializeField] private float armDelay = 1f;
        [SerializeField] private float minImpactSpeed = 2f;
        [SerializeField] private float vfxLifetime = 2f;
        [Header("Tree brush")]
        [SerializeField, Range(0f, 1f)] private float treeSpeedRetention = 0.92f;
        [SerializeField, Min(0f)] private float treeAngularKick = 0.35f;
        [SerializeField, Min(0f)] private float treeCooldown = 0.3f;
        [SerializeField, Min(0f)] private float treePitchKick = 0.25f;
        [SerializeField, Min(1)] private int treeMaxStacks = 6;
        [SerializeField, Min(0.1f)] private float treeStackRecoverSeconds = 1.5f;
        [SerializeField, Range(0f, 0.2f)] private float treeRetentionLossPerStack = 0.03f;
        [SerializeField, Min(0f)] private float treePitchGainPerStack = 0.35f;
        [SerializeField, Range(0f, 1f)] private float treePitchDownBias = 0.8f;

        public event System.Action<Vector3, float> TreeBrushed;

        private float _nextTreeBrushAt;

        public event System.Action<Vector3, float> Impacted;

        private CanoeCrashSequence _crashSequence;
        private Rigidbody _body;
        private float _armedAt;
        private bool _triggered;
        private bool _muted;
        private float _treeStack;
        private float _lastTreeBrushAt;

        private static Material _impactMaterial;

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _crashSequence = GetComponent<CanoeCrashSequence>();
            _armedAt = Time.time + armDelay;
        }

        public void MuteImpacts()
        {
            _muted = true;
        }

        public void OnTerrainPointEnter(TerrainPointHit hit)
        {
            if (_muted || Time.time < _armedAt)
                return;

            var speed = _body.linearVelocity.magnitude;

            if (speed < minImpactSpeed)
                return;

            if (hit.Type == TerrainPointType.Tree)
            {
                BrushTree(hit, speed);
                return;
            }

            var position = hit.WorldBounds.ClosestPoint(transform.position);

            if (!_triggered)
            {
                _triggered = true;
                SpawnVfx(position);
                _crashSequence.Begin();
            }

            Impacted?.Invoke(position, speed);
        }

        private void BrushTree(TerrainPointHit hit, float speed)
        {
            if (Time.time < _nextTreeBrushAt)
            {
                return;
            }

            _nextTreeBrushAt = Time.time + treeCooldown;

            float drained = (Time.time - _lastTreeBrushAt) / treeStackRecoverSeconds;
            _treeStack = Mathf.Min(treeMaxStacks, Mathf.Max(0f, _treeStack - drained) + 1f);
            _lastTreeBrushAt = Time.time;

            float extraStacks = _treeStack - 1f;
            Vector3 position = hit.WorldBounds.ClosestPoint(transform.position);
            float side = transform.InverseTransformPoint(position).x >= 0f ? 1f : -1f;

            _body.linearVelocity *= Mathf.Clamp01(treeSpeedRetention - treeRetentionLossPerStack * extraStacks);

            _body.AddTorque(transform.up * (-side * treeAngularKick), ForceMode.VelocityChange);
            _body.AddTorque(transform.forward * (side * treeAngularKick * 0.5f), ForceMode.VelocityChange);

            float pitchRange = treePitchKick * (1f + treePitchGainPerStack * extraStacks);
            float pitch = Random.Range(-pitchRange * (1f - treePitchDownBias), pitchRange);
            _body.AddTorque(transform.right * pitch, ForceMode.VelocityChange);

            TreeBrushed?.Invoke(position, speed);
        }

        private void SpawnVfx(Vector3 position)
        {
            if (impactVfx != null)
            {
                var instance = Instantiate(impactVfx, position, Quaternion.identity);

                foreach (var system in instance.GetComponentsInChildren<ParticleSystem>())
                    system.Play();

                Destroy(instance, vfxLifetime);
                return;
            }

            var burst = new GameObject("Obstacle Impact");
            burst.transform.position = position;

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

            var renderer = burst.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = ImpactMaterial();

            particles.Play();
            Destroy(burst, vfxLifetime);
        }

        private static Material ImpactMaterial()
        {
            if (_impactMaterial != null)
                return _impactMaterial;

            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");

            if (shader == null)
                return null;

            _impactMaterial = new Material(shader) { name = "Impact Burst (Runtime)" };
            return _impactMaterial;
        }
    }
}
