using UnityEngine;
using Zenject;

namespace ChasseGalerie
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class CanoeFlight : MonoBehaviour, ICanoePropulsion
    {
        private CanoeFlightConfig _config;
        private Rigidbody _body;
        private bool _engaged;

        public void Engage()
        {
            _engaged = true;
        }

        [Inject]
        private void Construct(CanoeFlightConfig config)
        {
            _config = config;
        }

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _body.useGravity = false;
            _body.linearDamping = 0f;
            _body.angularDamping = 0f;
        }

        private void FixedUpdate()
        {
            var velocity = _body.linearVelocity;
            var localVelocity = transform.InverseTransformDirection(velocity);

            var drag = new Vector3(
                -localVelocity.x * Mathf.Abs(localVelocity.x) * _config.LateralDrag,
                -localVelocity.y * Mathf.Abs(localVelocity.y) * _config.VerticalDrag,
                -localVelocity.z * (Mathf.Abs(localVelocity.z) * _config.ForwardDrag + _config.ForwardLinearDrag));

            _body.AddForce(transform.TransformDirection(drag), ForceMode.Acceleration);

            if (!_engaged || !_config.AutomaticCruise)
                return;

            var forwardSpeed = Vector3.Dot(velocity, transform.forward);
            var thrust = Mathf.Clamp(
                (_config.CruiseSpeed - forwardSpeed) * 0.9f,
                -_config.ForwardBrake,
                _config.ForwardThrust);

            _body.AddForce(transform.forward * thrust, ForceMode.Acceleration);
        }
    }
}
