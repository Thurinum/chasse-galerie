using UnityEngine;
using Zenject;

namespace ChasseGalerie
{
    [DefaultExecutionOrder(200)]
    public sealed class CanoeControlService : MonoBehaviour
    {
        private ICanoeMotion _canoe;
        private PaddleMotionConfig _motion;
        private CanoeLiftConfig _attitude;
        private float _paddle;
        private float _turn;
        private float _pitch;
        private float _roll;
        private float _steer;

        public float LastThrust { get; private set; }
        public float LastSteerTorque { get; private set; }
        public float LastBrake { get; private set; }
        public float PitchInput { get; private set; }
        public float RollInput { get; private set; }
        public float? ReplayInput;
        public float? ReplayRoll;

        [Inject]
        private void Construct(ICanoeMotion canoe, PaddleMotionConfig motion, CanoeLiftConfig attitude)
        {
            _canoe = canoe;
            _motion = motion;
            _attitude = attitude;
        }

        public void Paddle(float amount)
        {
            _paddle = Mathf.Clamp(amount, -1f, 1f);
        }

        public void Steer(float amount)
        {
            _turn = Mathf.Clamp(amount, -1f, 1f);
        }

        public void SteerWithOars(float leftEffort, float rightEffort)
        {
            var bothWorking = leftEffort > 0f && rightEffort > 0f
                && Mathf.Min(leftEffort, rightEffort) >= _motion.TurnTolerance * Mathf.Max(leftEffort, rightEffort);

            if (bothWorking || (leftEffort <= 0f && rightEffort <= 0f))
            {
                _turn = 0f;
                return;
            }

            var net = StrokeForce(leftEffort) - StrokeForce(rightEffort);

            _turn = Mathf.Abs(net) < _motion.MinSteerForce
                ? 0f
                : Mathf.Clamp(net * _motion.SteerArm, -_motion.MaxSteerTorque, _motion.MaxSteerTorque) / _motion.MaxSteerTorque;
        }

        public void Pitch(float amount)
        {
            _pitch = amount;
        }

        public void Roll(float amount)
        {
            _roll = amount;
        }

        private void FixedUpdate()
        {
            ApplyPropulsion();
            ApplyAttitude();
        }

        private void ApplyPropulsion()
        {
            LastThrust = 0f;
            LastSteerTorque = 0f;
            LastBrake = 0f;

            var body = _canoe.Body;
            var forward = body.transform.forward;
            var forwardSpeed = Vector3.Dot(body.linearVelocity, forward);

            if (_paddle > 0f && forwardSpeed < _motion.MaxForwardSpeed)
            {
                var magnitude = StrokeForce(_paddle * _motion.FullStrokeSpeed);

                LastThrust = magnitude;
                _canoe.ApplyForce(forward * magnitude, body.worldCenterOfMass);
            }
            else if (_paddle < 0f && forwardSpeed > -_motion.MaxReverseSpeed)
            {
                var magnitude = BrakeForce(-_paddle * _motion.FullStrokeSpeed);

                LastBrake = magnitude;
                _canoe.ApplyForce(-forward * magnitude, body.worldCenterOfMass);
            }

            var deltaTime = Time.fixedDeltaTime;
            var blend = 1f - Mathf.Exp(-deltaTime / Mathf.Max(0.01f, _motion.SteerSmoothing));
            _steer = Mathf.Lerp(_steer, _turn * _motion.MaxSteerTorque, blend);

            if (Mathf.Abs(_steer) <= 0.01f)
                return;

            LastSteerTorque = _steer;
            _canoe.ApplyTorque(Vector3.up * _steer);
        }

        private void ApplyAttitude()
        {
            var pitch = _pitch;
            var roll = _roll;

            if (ReplayInput.HasValue)
                pitch = ReplayInput.Value;
            if (ReplayRoll.HasValue)
                roll = ReplayRoll.Value;

            var blend = 1f - Mathf.Exp(-_attitude.InputSmoothing * Time.fixedDeltaTime);
            PitchInput = Mathf.Clamp(Mathf.Lerp(PitchInput, pitch, blend), -1f, 1f);
            RollInput = Mathf.Clamp(Mathf.Lerp(RollInput, roll, blend), -1f, 1f);
        }

        private float StrokeForce(float handSpeed)
        {
            var speed = handSpeed * _motion.StrokeGain;

            return Mathf.Min(
                _motion.BladeGrip * speed + _motion.BladeDrag * speed * speed,
                _motion.MaxBladeForce);
        }

        private float BrakeForce(float handSpeed)
        {
            var speed = handSpeed * _motion.StrokeGain;

            return Mathf.Min(
                _motion.BrakeGrip * speed + _motion.BladeDrag * speed * speed,
                _motion.MaxBrakeForce);
        }
    }
}
