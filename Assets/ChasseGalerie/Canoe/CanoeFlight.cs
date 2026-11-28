using UnityEngine;
using Zenject;

namespace ChasseGalerie
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class CanoeFlight : MonoBehaviour, ICanoePropulsion
    {
        CanoeFlightConfig _config;
        Rigidbody _body;
        bool _engaged;

        public void Engage()
        {
            _engaged = true;
        }

        [Inject]
        void Construct(CanoeFlightConfig config)
        {
            _config = config;
        }

        void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _body.useGravity = false;
            _body.linearDamping = 0f;
            _body.angularDamping = 0f;
        }

        void Start()
        {
            _body.maxAngularVelocity = _config.MaxAngularSpeed;
        }

        void FixedUpdate()
        {
            var velocity = _body.linearVelocity;
            var localVelocity = transform.InverseTransformDirection(velocity);
            var localAngularVelocity = transform.InverseTransformDirection(_body.angularVelocity);

            var drag = new Vector3(
                -localVelocity.x * Mathf.Abs(localVelocity.x) * _config.LateralDrag,
                -localVelocity.y * Mathf.Abs(localVelocity.y) * _config.VerticalDrag,
                -localVelocity.z * Mathf.Abs(localVelocity.z) * _config.ForwardDrag);
            _body.AddForce(transform.TransformDirection(drag), ForceMode.Acceleration);

            if (_engaged && _config.AutomaticCruise)
            {
                var forwardSpeed = Vector3.Dot(velocity, transform.forward);
                var thrust = Mathf.Clamp(
                    (_config.CruiseSpeed - forwardSpeed) * 0.9f,
                    -_config.ForwardBrake,
                    _config.ForwardThrust);
                _body.AddForce(transform.forward * thrust, ForceMode.Acceleration);
            }

            var angularDrag = new Vector3(
                -localAngularVelocity.x * _config.PitchDrag,
                -localAngularVelocity.y * _config.YawDrag,
                -localAngularVelocity.z * _config.RollDrag);
            _body.AddTorque(transform.TransformDirection(angularDrag), ForceMode.Acceleration);

            var targetBank = Mathf.Clamp(
                -localAngularVelocity.y * _config.BankPerYawRate,
                -_config.MaxBank * Mathf.Deg2Rad,
                _config.MaxBank * Mathf.Deg2Rad);
            var targetPitch = Mathf.Clamp(
                velocity.y * _config.PitchPerClimbSpeed * Mathf.Deg2Rad,
                -_config.MaxPitch * Mathf.Deg2Rad,
                _config.MaxPitch * Mathf.Deg2Rad);

            var yawRotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            var localRotation = Quaternion.Inverse(yawRotation) * transform.rotation;
            var localEuler = localRotation.eulerAngles;
            var roll = Mathf.DeltaAngle(0f, localEuler.z) * Mathf.Deg2Rad;
            var pitch = Mathf.DeltaAngle(0f, localEuler.x) * Mathf.Deg2Rad;

            var rollAcceleration = (targetBank - roll) * _config.BankSpring - localAngularVelocity.z * _config.BankDamping;
            var pitchAcceleration = (targetPitch - pitch) * _config.PitchSpring - localAngularVelocity.x * _config.PitchDamping;

            var attitude = new Vector3(pitchAcceleration, 0f, rollAcceleration);
            _body.AddTorque(transform.TransformDirection(attitude), ForceMode.Acceleration);
        }
    }
}
