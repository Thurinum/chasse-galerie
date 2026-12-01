using System.Collections;
using ChasseGalerie.ProceduralTerrain;
using UnityEngine;
using Zenject;

namespace ChasseGalerie.Gameplay
{
    public sealed class CanoeCrashSequence : MonoBehaviour
    {
        [SerializeField] private Rigidbody body;
        [SerializeField] private Transform hell;
        [SerializeField] private ProceduralTerrainWorld terrain;

        private GameLoopConfig _config;
        private ScreenFader _fader;
        private OarControls _oars;
        private CanoeAttitude _attitude;
        private CanoeControlService _controls;
        private CanoeFlight _flight;
        private TerrainCollisionProbe _probe;
        private PlayerEjection _playerEjection;
        private TerrainSurfaceSampler _sampler;
        private bool _hasSampler;
        private bool _diving;
        private bool _landing;
        private bool _running;
        private bool _finished;
        private float _startTime;

        public bool IsActive => _diving || _running || _finished;

        [Inject]
        private void Construct(GameLoopConfig config, ScreenFader fader)
        {
            _config = config;
            _fader = fader;
        }

        private void Awake()
        {
            _oars = GetComponent<OarControls>();
            _attitude = GetComponent<CanoeAttitude>();
            _controls = GetComponent<CanoeControlService>();
            _flight = GetComponent<CanoeFlight>();
            _probe = GetComponent<TerrainCollisionProbe>();
            _playerEjection = GetComponentInChildren<PlayerEjection>(true);
        }

        public void Begin()
        {
            if (_diving || _running || _finished)
                return;

            _diving = true;
            _running = true;
            _startTime = Time.unscaledTime;

            _oars.enabled = false;
            _attitude.enabled = false;
            _controls.enabled = false;
            _flight.enabled = false;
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

            if (_playerEjection != null)
                _playerEjection.Eject(body.linearVelocity);

            StartCoroutine(CrashRoutine());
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

            yield return _fader.FadeTo(1f, _config.FadeOutSeconds);
            Teleport();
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
            var destination = hell.position;
            var rotation = hell.rotation;

            body.useGravity = false;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.position = destination + _config.TeleportOffset;
            body.rotation = rotation;
        }

        private float SampleGround(Vector3 position)
        {
            return terrain.TrySampleHeight(position.x, position.z, out var height)
                ? height
                : terrain.SampleHeight(position.x, position.z);
        }
    }
}
