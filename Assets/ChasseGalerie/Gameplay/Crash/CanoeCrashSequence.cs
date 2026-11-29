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
        private bool _diving;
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

            var impact = position.y <= SampleGround(position) + _config.CrashClearance;
            var timedOut = Time.unscaledTime - _startTime >= _config.CrashTimeoutSeconds;

            if (impact || timedOut)
                StartCoroutine(CrashRoutine());
        }

        private IEnumerator CrashRoutine()
        {
            _diving = false;
            yield return _fader.FadeTo(1f, _config.FadeOutSeconds);
            Teleport();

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
