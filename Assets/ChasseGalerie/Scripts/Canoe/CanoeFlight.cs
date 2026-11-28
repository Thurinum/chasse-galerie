using UnityEngine;

namespace ChasseGalerie
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class CanoeFlight : MonoBehaviour, ICanoePropulsion
    {
        [Header("Forward Motion")]
        [SerializeField, Min(0f)] float cruiseSpeed = 9f;
        [SerializeField, Min(0f)] float forwardThrust = 3.5f;
        [SerializeField, Min(0f)] float forwardBrake = 4f;
        [SerializeField, Min(0f)] float forwardDrag = 0.004f;

        [Header("Air Resistance")]
        [SerializeField, Min(0f)] float lateralDrag = 0.28f;
        [SerializeField, Min(0f)] float verticalDrag = 0.18f;

        [Header("Angular Resistance")]
        [SerializeField, Min(0f)] float yawDrag = 1.8f;
        [SerializeField, Min(0f)] float pitchDrag = 2.2f;
        [SerializeField, Min(0f)] float rollDrag = 2.2f;

        [Header("Banking")]
        [SerializeField, Min(0f)] float bankPerYawRate = 0.65f;
        [SerializeField, Min(0f)] float maxBank = 32f;
        [SerializeField, Min(0f)] float bankSpring = 18f;
        [SerializeField, Min(0f)] float bankDamping = 6f;

        [Header("Climb Attitude")]
        [SerializeField, Min(0f)] float pitchPerClimbSpeed = 1.2f;
        [SerializeField, Min(0f)] float maxPitch = 8f;
        [SerializeField, Min(0f)] float pitchSpring = 9f;
        [SerializeField, Min(0f)] float pitchDamping = 4.5f;

        [SerializeField, Min(0f)] float maxAngularSpeed = 1.2f;

        Rigidbody _body;
        bool _engaged;

        public void Engage()
        {
            _engaged = true;
        }

        void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _body.useGravity = false;
            _body.linearDamping = 0f;
            _body.angularDamping = 0f;
            _body.maxAngularVelocity = maxAngularSpeed;
        }

        void FixedUpdate()
        {
            var velocity = _body.linearVelocity;
            var localVelocity = transform.InverseTransformDirection(velocity);
            var localAngularVelocity = transform.InverseTransformDirection(_body.angularVelocity);

            var drag = new Vector3(
                -localVelocity.x * Mathf.Abs(localVelocity.x) * lateralDrag,
                -localVelocity.y * Mathf.Abs(localVelocity.y) * verticalDrag,
                -localVelocity.z * Mathf.Abs(localVelocity.z) * forwardDrag);
            _body.AddForce(transform.TransformDirection(drag), ForceMode.Acceleration);

            if (_engaged)
            {
                var forwardSpeed = Vector3.Dot(velocity, transform.forward);
                var thrust = Mathf.Clamp((cruiseSpeed - forwardSpeed) * 0.9f, -forwardBrake, forwardThrust);
                _body.AddForce(transform.forward * thrust, ForceMode.Acceleration);
            }

            var angularDrag = new Vector3(
                -localAngularVelocity.x * pitchDrag,
                -localAngularVelocity.y * yawDrag,
                -localAngularVelocity.z * rollDrag);
            _body.AddTorque(transform.TransformDirection(angularDrag), ForceMode.Acceleration);

            var targetBank = Mathf.Clamp(
                -localAngularVelocity.y * bankPerYawRate,
                -maxBank * Mathf.Deg2Rad,
                maxBank * Mathf.Deg2Rad);
            var targetPitch = Mathf.Clamp(
                velocity.y * pitchPerClimbSpeed * Mathf.Deg2Rad,
                -maxPitch * Mathf.Deg2Rad,
                maxPitch * Mathf.Deg2Rad);

            var roll = Mathf.DeltaAngle(0f, transform.eulerAngles.z) * Mathf.Deg2Rad;
            var pitch = Mathf.DeltaAngle(0f, transform.eulerAngles.x) * Mathf.Deg2Rad;

            var rollAcceleration = (targetBank - roll) * bankSpring - localAngularVelocity.z * bankDamping;
            var pitchAcceleration = (targetPitch - pitch) * pitchSpring - localAngularVelocity.x * pitchDamping;

            var attitude = new Vector3(pitchAcceleration, 0f, rollAcceleration);
            _body.AddTorque(transform.TransformDirection(attitude), ForceMode.Acceleration);
        }
    }
}
