using ChasseGalerie.Rendering;
using UnityEngine;
using Zenject;

namespace ChasseGalerie.Gameplay
{
    [DefaultExecutionOrder(300)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(WeatherVolume))]
    [AddComponentMenu("Chasse Galerie/Gameplay/Sky Storm")]
    public sealed class SkyStorm : MonoBehaviour
    {
        [Inject] private StormConfig _config;
        [Inject] private CanoeMotion _canoe;
        [Inject] private CanoeCrashSequence _crash;

        private WeatherVolume _stormVolume;
        private Rigidbody _body;
        private OarControls _oars;
        private CanoeControlService _controls;
        private CanoeAttitude _attitude;
        private CanoeTether _tether;
        private CanoeFlight _flight;

        private bool _oarsWasEnabled;
        private bool _controlsWasEnabled;
        private bool _attitudeWasEnabled;
        private bool _tetherWasEnabled;
        private bool _flightWasEnabled;

        private bool _active;
        private bool _returning;
        private bool _suspended;
        private bool _armed = true;
        private float _enteredAt;
        private Vector3 _gust = Vector3.forward;
        private float _nextGustAt;

        public bool IsActive => _active;

        private void Awake()
        {
            _stormVolume = GetComponent<WeatherVolume>();
        }

        private void Start()
        {
            if (_canoe == null)
                return;

            _body = _canoe.Body;
            _oars = _canoe.GetComponent<OarControls>();
            _controls = _canoe.GetComponent<CanoeControlService>();
            _attitude = _canoe.GetComponent<CanoeAttitude>();
            _tether = _canoe.GetComponent<CanoeTether>();
            _flight = _canoe.GetComponent<CanoeFlight>();
        }

        private void FixedUpdate()
        {
            if (_body == null)
                return;

            if (!_active)
            {
                var inside = IsInside(_body.position);

                if (!inside)
                    _armed = true;
                else if (_armed && (_crash == null || !_crash.IsActive))
                    Begin();

                return;
            }

            if (_crash != null && _crash.IsActive)
            {
                _active = false;
                _returning = false;
                _suspended = false;
                return;
            }

            ApplyTurbulence(_body);

            if (!_returning && Time.time - _enteredAt >= _config.TumbleSeconds)
                _returning = true;

            if (_returning)
            {
                ApplyDescent(_body);

                if (_body.position.y <= _config.SafeAltitude ||
                    Time.time - _enteredAt >= _config.TimeoutSeconds)
                {
                    Release();
                }
            }
            else if (Time.time - _enteredAt >= _config.TimeoutSeconds)
            {
                Release();
            }
        }

        private bool IsInside(Vector3 position)
        {
            return _stormVolume != null && _stormVolume.EvaluateWeight(position) >= 0.95f;
        }

        public void Begin()
        {
            if (_active || _body == null || _config == null)
                return;

            if (_body.position.y <= _config.SafeAltitude)
                return;

            _active = true;
            _returning = false;
            _suspended = true;
            _armed = false;
            _enteredAt = Time.time;
            _nextGustAt = 0f;

            _oarsWasEnabled = _oars != null && _oars.enabled;
            _controlsWasEnabled = _controls != null && _controls.enabled;
            _attitudeWasEnabled = _attitude != null && _attitude.enabled;
            _tetherWasEnabled = _tether != null && _tether.enabled;
            _flightWasEnabled = _flight != null && _flight.enabled;

            if (_oars != null) _oars.enabled = false;
            if (_controls != null) _controls.enabled = false;
            if (_attitude != null) _attitude.enabled = false;
            if (_tether != null) _tether.enabled = false;
            if (_flight != null) _flight.enabled = false;
        }

        private void ApplyTurbulence(Rigidbody body)
        {
            if (Time.time >= _nextGustAt)
            {
                _nextGustAt = Time.time + Mathf.Max(0.05f, _config.GustInterval);

                var direction = new Vector3(
                    Random.Range(-1f, 1f),
                    Random.Range(-0.4f, 0.4f),
                    Random.Range(-1f, 1f));

                if (direction.sqrMagnitude < 0.01f)
                    direction = Vector3.forward;

                _gust = direction.normalized * Random.Range(0.4f, 1f);
                body.AddTorque(Random.onUnitSphere * _config.TumbleTorque, ForceMode.Acceleration);
            }

            body.AddForce(_gust * _config.GustForce, ForceMode.Acceleration);
        }

        private void ApplyDescent(Rigidbody body)
        {
            body.AddForce(Vector3.down * _config.DescentAcceleration, ForceMode.Acceleration);

            var velocity = body.linearVelocity;

            if (velocity.y < -_config.MaxDescentSpeed)
            {
                velocity.y = -_config.MaxDescentSpeed;
                body.linearVelocity = velocity;
            }

            var flat = new Vector3(velocity.x, 0f, velocity.z);
            body.AddForce(-flat * 0.4f, ForceMode.Acceleration);

            var up = transform.up;
            var levelAxis = Vector3.Cross(up, Vector3.up);

            if (levelAxis.sqrMagnitude > 0.0001f)
            {
                var angle = Vector3.Angle(up, Vector3.up) * Mathf.Deg2Rad;
                body.AddTorque(levelAxis.normalized * angle * _config.DescentLevelTorque, ForceMode.Acceleration);
            }

            body.AddTorque(-body.angularVelocity * _config.DescentAngularDamping, ForceMode.Acceleration);
        }

        private void Release()
        {
            if (!_active)
                return;

            _active = false;
            _returning = false;

            if (_suspended)
            {
                if (_oars != null) _oars.enabled = _oarsWasEnabled;
                if (_controls != null) _controls.enabled = _controlsWasEnabled;
                if (_attitude != null) _attitude.enabled = _attitudeWasEnabled;
                if (_tether != null) _tether.enabled = _tetherWasEnabled;
                if (_flight != null) _flight.enabled = _flightWasEnabled;

                _suspended = false;
            }

            if (_body != null)
            {
                var velocity = _body.linearVelocity;
                velocity.y = Mathf.Max(velocity.y, -_config.ReleaseDescentSpeed);
                _body.linearVelocity = velocity;
                _body.angularVelocity *= 0.25f;
            }
        }

        private void OnDisable()
        {
            Release();
        }
    }
}
