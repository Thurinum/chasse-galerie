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
        private PaddlePropulsion _paddle;
        private CanoeAttitude _attitude;
        private CanoeLift _lift;
        private CanoeFlight _flight;

        private bool _diving;
        private float _startTime;

        public bool Finished { get; private set; }

        [Inject]
        private void Construct(GameLoopConfig config, ScreenFader fader)
        {
            _config = config;
            _fader = fader;
        }

        private void Awake()
        {
            if (body == null)
                body = GetComponent<Rigidbody>();

            if (terrain == null)
                terrain = FindFirstObjectByType<ProceduralTerrainWorld>();

            _paddle = GetComponent<PaddlePropulsion>();
            _attitude = GetComponent<CanoeAttitude>();
            _lift = GetComponent<CanoeLift>();
            _flight = GetComponent<CanoeFlight>();
        }

        public void Begin()
        {
            if (_diving || Finished)
                return;

            _diving = true;
            _startTime = Time.unscaledTime;

            if (_paddle != null)
                _paddle.enabled = false;

            if (_attitude != null)
                _attitude.enabled = false;

            if (_lift != null)
                _lift.enabled = false;

            if (_flight != null)
                _flight.enabled = false;
        }

        private void FixedUpdate()
        {
            if (!_diving || body == null)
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

            if (_fader != null)
                yield return _fader.FadeTo(1f, _config.FadeOutSeconds);

            Teleport();

            if (_config.BlackHoldSeconds > 0f)
                yield return new WaitForSecondsRealtime(_config.BlackHoldSeconds);

            if (_fader != null)
                yield return _fader.FadeTo(0f, _config.FadeInSeconds);

            Finished = true;
        }

        private void Teleport()
        {
            if (body == null)
                return;

            var destination = hell != null ? hell.position : transform.position;
            var rotation = hell != null ? hell.rotation : transform.rotation;

            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.position = destination + _config.TeleportOffset;
            body.rotation = rotation;

            transform.SetPositionAndRotation(destination + _config.TeleportOffset, rotation);
        }

        private float SampleGround(Vector3 position)
        {
            if (terrain == null)
                return position.y - 1000f;

            return terrain.TrySampleHeight(position.x, position.z, out var height)
                ? height
                : terrain.SampleHeight(position.x, position.z);
        }
    }
}
