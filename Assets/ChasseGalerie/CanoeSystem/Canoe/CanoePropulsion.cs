using UnityEngine;
using Zenject;

namespace ChasseGalerie
{
    public sealed class CanoePropulsion
    {
        [Inject] private PaddleMotionConfig _motion;

        private const float IdleInputThreshold = 0.01f;

        private float _paddle;
        private float _turn;
        private float _steerTorque;
        private float _idleTime;

        public float Paddle
        {
            get => _paddle;
            set => _paddle = Mathf.Clamp(value, -1f, 1f);
        }

        public float Steer
        {
            get => _turn;
            set => _turn = Mathf.Clamp(value, -1f, 1f);
        }

        public float LastThrust { get; private set; }
        public float LastSteerTorque { get; private set; }
        public float LastBrake { get; private set; }

        public float SpeedLimitScale { get; set; } = 1f;

        public void Tick(Rigidbody body, float paddle, float turn, float dt)
        {
            LastThrust = 0f;
            LastSteerTorque = 0f;
            LastBrake = 0f;

            var forward = body.transform.forward;
            float forwardSpeed = Vector3.Dot(body.linearVelocity, forward);

            ApplyIdleDrag(body, paddle, dt);

            if (paddle > 0f && forwardSpeed < _motion.MaxForwardSpeed * SpeedLimitScale)
            {
                float magnitude = StrokeForce(paddle * _motion.FullStrokeSpeed);

                LastThrust = magnitude;
                body.AddForce(forward * magnitude, ForceMode.Force);
            }
            else if (paddle < 0f && forwardSpeed > -_motion.MaxReverseSpeed * SpeedLimitScale)
            {
                float magnitude = BrakeForce(-paddle * _motion.FullStrokeSpeed);

                LastBrake = magnitude;
                body.AddForce(-forward * magnitude, ForceMode.Force);
            }

            float blend = 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, _motion.SteerSmoothing));
            _steerTorque = Mathf.Lerp(_steerTorque, turn * _motion.MaxSteerTorque, blend);

            if (Mathf.Abs(_steerTorque) <= 0.01f)
                return;

            LastSteerTorque = _steerTorque;
            body.AddTorque(Vector3.up * _steerTorque, ForceMode.Force);
        }

        private void ApplyIdleDrag(Rigidbody body, float paddle, float dt)
        {
            if (Mathf.Abs(paddle) > IdleInputThreshold)
                _idleTime = 0f;
            else
                _idleTime += dt;

            float ramp = Mathf.Clamp01((_idleTime - _motion.IdleDragDelay) / Mathf.Max(0.01f, _motion.IdleDragRamp));

            if (ramp <= 0f)
                return;

            var localVelocity = body.transform.InverseTransformDirection(body.linearVelocity);
            var drag = new Vector3(-localVelocity.x, 0f, -localVelocity.z) * (_motion.IdleDrag * ramp);

            body.AddForce(body.transform.TransformDirection(drag), ForceMode.Acceleration);
        }

        private float StrokeForce(float handSpeed) => BladeForce(handSpeed, _motion.StrokeGain, _motion.BladeDrag, _motion.BladeGrip, _motion.MaxBladeForce);
        private float BrakeForce(float handSpeed) => BladeForce(handSpeed, _motion.StrokeGain, _motion.BladeDrag, _motion.BrakeGrip, _motion.MaxBrakeForce);

        private static float BladeForce(float handSpeed, float strokeGain, float bladeDrag, float gripCoefficient, float maxForce)
        {
            float speed = handSpeed * strokeGain;
            float force = gripCoefficient * speed + bladeDrag * speed * speed;
            return Mathf.Min(force, maxForce);
        }

        public float SteerFromOars(float leftEffort, float rightEffort)
        {
            bool bothWorking = leftEffort > 0f && rightEffort > 0f && Mathf.Min(leftEffort, rightEffort) >= _motion.TurnTolerance * Mathf.Max(leftEffort, rightEffort);
            if (bothWorking || (leftEffort <= 0f && rightEffort <= 0f))
                return 0f;

            float net = StrokeForce(leftEffort) - StrokeForce(rightEffort);
            float authority = Mathf.Clamp01(_motion.OarSteerAuthority);

            return Mathf.Abs(net) < _motion.MinSteerForce
                ? 0f
                : Mathf.Clamp(net * _motion.SteerArm, -_motion.MaxSteerTorque, _motion.MaxSteerTorque) / _motion.MaxSteerTorque * authority;
        }
    }
}
