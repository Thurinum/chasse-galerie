using System.Collections;
using ChasseGalerie.ProceduralTerrain;
using UnityEngine;
using Zenject;

namespace ChasseGalerie.Gameplay
{
    public sealed class CanoeCrashSequence : MonoBehaviour
    {
        [Inject] private GameLoopConfig _config;
        [Inject] private ScreenFader _fader;
        [Inject] private Alcoholism _alcoholism;

        [SerializeField] private Rigidbody body;
        [SerializeField] private Transform hell;
        [SerializeField] private ProceduralTerrainWorld terrain;

        private CanoeDriver _driver;
        private TerrainCollisionProbe _probe;
        private PlayerEjection _playerEjection;
        private CanoeObstacleCollision _obstacleCollision;
        private Renderer[] _renderers;
        private Light[] _lights;
        private TerrainSurfaceSampler _sampler;
        private bool _hasSampler;
        private bool _diving;
        private bool _landing;
        private bool _running;
        private bool _finished;
        private float _startTime;

        public bool IsActive => _diving || _running || _finished;

        public event System.Action<Vector3, float> GroundImpacted;

        private void Awake()
        {
            _driver = GetComponent<CanoeDriver>();
            _probe = GetComponent<TerrainCollisionProbe>();
            _obstacleCollision = GetComponent<CanoeObstacleCollision>();
            _playerEjection = GetComponentInChildren<PlayerEjection>(true);
            _renderers = GetComponentsInChildren<Renderer>(true);
            _lights = GetComponentsInChildren<Light>(true);
        }

        public void Begin()
        {
            if (_diving || _running || _finished)
                return;

            _diving = true;
            _running = true;
            _startTime = Time.unscaledTime;

            if (_driver != null)
                _driver.enabled = false;
        }

        private void FixedUpdate()
        {
            if (!_diving)
                return;

            if (_landing)
            {
                ResolveGround();
                return;
            }

            var position = body.position;
            var forward = body.transform.forward;
            var flat = new Vector3(forward.x, 0f, forward.z);

            if (flat.sqrMagnitude < 0.0001f)
                flat = Vector3.forward;

            flat.Normalize();

            var probe = position + flat * _config.CrashLookAhead;
            var target = new Vector3(probe.x, SampleGround(probe), probe.z);
            var direction = target - position;

            if (direction.sqrMagnitude > 0.0001f)
            {
                direction.Normalize();
                body.AddForce(direction * _config.CrashAcceleration, ForceMode.Acceleration);
                body.AddTorque(Vector3.Cross(forward, direction) * _config.CrashTurnStrength, ForceMode.Acceleration);
            }

            var timedOut = Time.unscaledTime - _startTime >= _config.CrashTimeoutSeconds;

            if (TryFindDeepestContact(out _, out _) || timedOut)
                StartLanding();
        }

        private void StartLanding()
        {
            if (_landing)
                return;

            _landing = true;
            body.useGravity = true;

            if (_config.CrashBlurSeconds > 0f)
                _alcoholism.Drink(1f);

            if (_playerEjection != null)
                _playerEjection.Eject(body.linearVelocity);

            GroundImpacted?.Invoke(body.position, body.linearVelocity.magnitude);
            ApplyImpactSpin();
            StartCoroutine(CrashRoutine());
        }

        private void ApplyImpactSpin()
        {
            var velocity = body.linearVelocity;
            var flat = new Vector3(velocity.x, 0f, velocity.z);
            var direction = flat.sqrMagnitude > 0.0001f ? flat.normalized : body.transform.right;
            var axis = Vector3.Cross(Vector3.up, direction);

            body.AddTorque(axis * _config.CrashImpactSpin, ForceMode.VelocityChange);

            if (_config.CrashImpactSpinVariance > 0f)
                body.angularVelocity += Random.insideUnitSphere * _config.CrashImpactSpinVariance;
        }

        private void ResolveGround()
        {
            if (!TryFindDeepestContact(out var penetration, out var normal))
                return;

            body.position += normal * penetration;

            var velocity = body.linearVelocity;
            var normalSpeed = Vector3.Dot(velocity, normal);

            if (normalSpeed < 0f)
                velocity -= normal * normalSpeed * (1f + _config.CrashRestitution);

            var tangent = velocity - normal * Vector3.Dot(velocity, normal);
            var slide = 1f - Mathf.Exp(-_config.CrashGroundFriction * Time.fixedDeltaTime);
            body.linearVelocity = velocity - tangent * slide;
            body.angularVelocity *= 1f - Mathf.Exp(-_config.CrashAngularFriction * Time.fixedDeltaTime);
        }

        private bool TryFindDeepestContact(out float penetration, out Vector3 normal)
        {
            penetration = 0f;
            normal = Vector3.up;

            var points = _probe != null ? _probe.localPoints : null;

            if (points == null || points.Length == 0)
                return TryGroundContact(body.position, out penetration, out normal);

            var matrix = transform.localToWorldMatrix;

            for (var i = 0; i < points.Length; i++)
            {
                var worldPoint = matrix.MultiplyPoint3x4(points[i]);

                if (TryGroundContact(worldPoint, out var depth, out var surfaceNormal) && depth > penetration)
                {
                    penetration = depth;
                    normal = surfaceNormal;
                }
            }

            return penetration > 0f;
        }

        private bool TryGroundContact(Vector3 worldPoint, out float penetration, out Vector3 normal)
        {
            penetration = SampleGround(worldPoint) - worldPoint.y;
            normal = Vector3.up;

            if (penetration <= 0f)
                return false;

            normal = SampleNormal(worldPoint);
            return true;
        }

        private Vector3 SampleNormal(Vector3 position)
        {
            if (terrain == null)
                return Vector3.up;

            if (!_hasSampler)
            {
                _sampler = terrain.CreateSurfaceSampler();
                _hasSampler = true;
            }

            if (!_sampler.TrySampleSurface(position.x, position.z, out var surface) ||
                surface.Normal.sqrMagnitude < 0.0001f)
                return Vector3.up;

            return surface.Normal;
        }

        private IEnumerator CrashRoutine()
        {
            yield return new WaitForSecondsRealtime(_config.CrashSettleSeconds);

            var blurred = _config.CrashBlurSeconds > 0f;

            if (blurred)
                yield return new WaitForSecondsRealtime(_config.CrashBlurSeconds);

            yield return _fader.FadeTo(1f, _config.FadeOutSeconds);
            Teleport();

            if (_playerEjection != null)
                _playerEjection.Reboard();

            if (blurred)
                _alcoholism.Drink(-_alcoholism.Level);

            _diving = false;
            _landing = false;

            if (_config.BlackHoldSeconds > 0f)
                yield return new WaitForSecondsRealtime(_config.BlackHoldSeconds);

            yield return _fader.FadeTo(0f, _config.FadeInSeconds);

            _running = false;
            _finished = true;
        }

        private void Teleport()
        {
            if (_obstacleCollision != null)
                _obstacleCollision.MuteImpacts();

            var destination = hell.position;
            var rotation = hell.rotation;

            body.useGravity = false;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.position = destination + _config.TeleportOffset;
            body.rotation = rotation;

            HideCanoe();
        }

        private void HideCanoe()
        {
            var player = _playerEjection != null ? _playerEjection.transform : null;

            for (var i = 0; i < _renderers.Length; i++)
            {
                var renderer = _renderers[i];
                if (renderer == null) continue;
                if (player != null && renderer.transform.IsChildOf(player)) continue;
                renderer.enabled = false;
            }

            for (var i = 0; i < _lights.Length; i++)
            {
                var light = _lights[i];
                if (light == null) continue;
                if (player != null && light.transform.IsChildOf(player)) continue;
                light.enabled = false;
            }
        }

        private float SampleGround(Vector3 position)
        {
            return terrain.TrySampleHeight(position.x, position.z, out var height)
                ? height
                : terrain.SampleHeight(position.x, position.z);
        }
    }
}
