using UnityEngine;
using Zenject;

namespace ChasseGalerie
{
    [DefaultExecutionOrder(250)]
    public sealed class CanoeAttitude : MonoBehaviour
    {
        private CanoeAttitudeConfig _config;
        private CanoeLiftConfig _control;
        private CanoeControlService _input;
        private Rigidbody _body;
        private float _lastRollInput = float.NegativeInfinity;

        public float LastLevelTorque { get; private set; }
        public float PitchAngle { get; private set; }
        public float TargetPitch { get; private set; }

        [Inject]
        private void Construct(CanoeAttitudeConfig config, CanoeLiftConfig control, CanoeControlService input)
        {
            _config = config;
            _control = control;
            _input = input;
        }

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
        }

        private void Start()
        {
            _body.maxAngularVelocity = _config.MaxAngularSpeed;
        }

        private void FixedUpdate()
        {
            LastLevelTorque = 0f;

            var localAngular = transform.InverseTransformDirection(_body.angularVelocity);

            var angularDrag = new Vector3(
                -localAngular.x * _config.PitchDrag,
                -localAngular.y * _config.YawDrag,
                -localAngular.z * _config.RollDrag);

            _body.AddTorque(transform.TransformDirection(angularDrag), ForceMode.Acceleration);

            var pitchInput = _input.PitchInput;
            var rollInput = _input.RollInput;

            PitchAngle = Mathf.Asin(Mathf.Clamp(transform.forward.y, -1f, 1f));
            TargetPitch = pitchInput * _control.MaxPitch * Mathf.Deg2Rad;

            var pitchTorque = (PitchAngle - TargetPitch) * _control.PitchSpring
                - localAngular.x * _control.PitchDamping;

            _body.AddTorque(transform.right * pitchTorque, ForceMode.Acceleration);

            if (Mathf.Abs(rollInput) > _control.RollDeadzone)
            {
                _lastRollInput = Time.time;

                var targetRollRate = -rollInput * _control.MaxRollRate * Mathf.Deg2Rad;
                var rollTorque = (targetRollRate - localAngular.z) * _control.RollResponse;

                _body.AddTorque(transform.forward * rollTorque, ForceMode.Acceleration);
                return;
            }

            if (Time.time - _lastRollInput < _config.RestabilizeDelay)
                return;

            var up = transform.up;
            var axis = Vector3.Cross(up, Vector3.up);

            if (axis.sqrMagnitude < 0.0001f)
            {
                if (up.y >= 0f)
                    return;

                axis = transform.forward;
            }

            axis.Normalize();
            var angle = Vector3.Angle(up, Vector3.up) * Mathf.Deg2Rad;
            var levelSpeed = Vector3.Dot(_body.angularVelocity, axis);

            LastLevelTorque = angle * _config.LevelSpring - levelSpeed * _config.LevelDamping;
            _body.AddTorque(axis * LastLevelTorque, ForceMode.Acceleration);
        }
    }
}
