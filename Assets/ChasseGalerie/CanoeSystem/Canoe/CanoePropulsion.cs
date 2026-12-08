using UnityEngine;
using Zenject;

namespace ChasseGalerie
{
    public sealed class CanoePropulsion
    {
        [Inject] private PaddleMotionConfig _motion;

        private float _paddle;
        private float _turn;
        private float _steerTorque;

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

            return Mathf.Abs(net) < _motion.MinSteerForce
                ? 0f
                : Mathf.Clamp(net * _motion.SteerArm, -_motion.MaxSteerTorque, _motion.MaxSteerTorque) / _motion.MaxSteerTorque;
        }
    }
}
