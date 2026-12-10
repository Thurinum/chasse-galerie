using ChasseGalerie.ProceduralTerrain;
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
        [Inject] private CanoeDriver _driver;
        [Inject] private CanoeLiftConfig _lift;
        [Inject] private CanoeCrashSequence _crash;
        [Inject] private ProceduralTerrainWorld _terrain;

        private WeatherVolume _stormVolume;
        private Rigidbody _body;
        private float _safeAltitude;
        private float _dangerAltitude;

        private bool _driverWasEnabled;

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
            if (_driver == null)
                return;

            _body = _driver.Body;

            if (_stormVolume != null && _config != null)
                _stormVolume.SetPrecipitationDensityFloor(_config.SnowDensityFloor);

            UpdateGate(_body.position);
        }

        private void FixedUpdate()
        {
            if (_body == null || _config == null)
                return;

            UpdateGate(_body.position);

            if (!_active)
            {
                if (!IsTooHigh(_body.position))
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
            ApplyPitchGuidance(_body);

            if (!_returning && Time.time - _enteredAt >= _config.PitchDownSeconds)
                _returning = true;

            if (_returning)
            {
                ApplyDescent(_body);

                if (_body.position.y <= _safeAltitude ||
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

        private bool IsTooHigh(Vector3 position)
        {
            return position.y >= _dangerAltitude;
        }

        private void UpdateGate(Vector3 position)
        {
            if (_stormVolume == null || _config == null)
                return;

            var treeHeight = Mathf.Max(0f, _config.TreeCanopyHeight);
            var margin = Mathf.Max(0.01f, _config.DangerMargin);
            var releaseMargin = Mathf.Clamp(_config.ReleaseMargin, 0f, margin);
            var ground = _terrain != null
                ? _terrain.SampleWorldHeight(position.x, position.z)
                : position.y - treeHeight - margin;

            _safeAltitude = ground + treeHeight + releaseMargin;
            _dangerAltitude = ground + treeHeight + margin;

            var centerY = ground + treeHeight + _stormVolume.Size.y * 0.5f;

            transform.position = new Vector3(position.x, centerY, position.z);
            _stormVolume.SetBlendDistance(margin);
        }

        public void Begin()
        {
            if (_active || _body == null || _config == null)
                return;

            if (_body.position.y <= _safeAltitude)
                return;

            _active = true;
            _returning = false;
            _suspended = true;
            _armed = false;
            _enteredAt = Time.time;
            _nextGustAt = 0f;

            _driverWasEnabled = _driver != null && _driver.enabled;

            if (_driver != null) _driver.enabled = false;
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
            }

            body.AddForce(_gust * _config.GustForce, ForceMode.Acceleration);
        }

        private void ApplyPitchGuidance(Rigidbody body)
        {
            var forward = body.transform.forward;
            var pitchAngle = Mathf.Asin(Mathf.Clamp(forward.y, -1f, 1f));
            var playerTarget = _driver != null && _lift != null
                ? _driver.Attitude.PitchInput * _lift.MaxPitch * Mathf.Deg2Rad
                : 0f;
            var targetPitch = playerTarget - _config.PitchDownAngle * Mathf.Deg2Rad;
            var pitchRate = body.transform.InverseTransformDirection(body.angularVelocity).x;

            var torque = (pitchAngle - targetPitch) * _config.PitchGuidanceSpring
                         - pitchRate * _config.PitchGuidanceDamping;

            body.AddTorque(body.transform.right * torque, ForceMode.Acceleration);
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
        }

        private void Release()
        {
            if (!_active)
                return;

            _active = false;
            _returning = false;

            if (_suspended)
            {
                if (_driver != null) _driver.enabled = _driverWasEnabled;

                _suspended = false;
            }

            if (_body != null)
            {
                var velocity = _body.linearVelocity;
                velocity.y = Mathf.Max(velocity.y, -_config.ReleaseDescentSpeed);
                _body.linearVelocity = velocity;
            }
        }

        private void OnDisable()
        {
            Release();
        }
    }
}
