using UnityEngine;
using Zenject;

namespace ChasseGalerie
{
    [DefaultExecutionOrder(100)]
    public sealed class PaddlePropulsion : MonoBehaviour
    {
        [SerializeField] Oar leftOar;
        [SerializeField] Oar rightOar;

        ICanoeMotion _canoe;
        ICanoePropulsion _propulsion;
        PaddleMotionConfig _motion;
        float _leftActivity;
        float _rightActivity;

        public float LastThrust { get; private set; }
        public float LastSteerTorque { get; private set; }
        public float LastBrake { get; private set; }
        public float LastRollTorque => 0f;
        public float LeftActivity => _leftActivity;
        public float RightActivity => _rightActivity;

        [Inject]
        void Construct(ICanoeMotion canoe, ICanoePropulsion propulsion, PaddleMotionConfig motion)
        {
            _canoe = canoe;
            _propulsion = propulsion;
            _motion = motion;
        }

        void Awake()
        {
            if (leftOar == null)
                leftOar = GameObject.Find("Canoe/Oar_L").GetComponent<Oar>();
            if (rightOar == null)
                rightOar = GameObject.Find("Canoe/Oar_R").GetComponent<Oar>();
        }

        void FixedUpdate()
        {
            if (leftOar == null || rightOar == null)
                return;

            LastThrust = 0f;
            LastSteerTorque = 0f;
            LastBrake = 0f;

            var body = _canoe.Body;
            var forward = body.transform.forward;
            var left = ActiveForward(leftOar);
            var right = ActiveForward(rightOar);
            var sum = left + right;
            var forwardSpeed = Vector3.Dot(body.linearVelocity, forward);

            if (sum > 0f && forwardSpeed < _motion.MaxForwardSpeed)
            {
                var speed = sum * _motion.StrokeGain;
                var magnitude = Mathf.Min(
                    _motion.BladeGrip * speed + _motion.BladeDrag * speed * speed,
                    _motion.MaxBladeForce);

                LastThrust = magnitude;
                _canoe.ApplyForce(forward * magnitude, body.worldCenterOfMass);
                _propulsion.Engage();
            }

            var back = ActiveBackward(leftOar) + ActiveBackward(rightOar);

            if (back < 0f)
            {
                var brakeSpeed = -back * _motion.StrokeGain;
                var brake = Mathf.Min(
                    _motion.BrakeGrip * brakeSpeed + _motion.BladeDrag * brakeSpeed * brakeSpeed,
                    _motion.MaxBrakeForce);

                LastBrake = brake;
                _canoe.ApplyForce(-forward * brake, body.worldCenterOfMass);
            }

            var deltaTime = Time.fixedDeltaTime;
            var blend = 1f - Mathf.Exp(-deltaTime / Mathf.Max(0.01f, _motion.ActivitySmoothing));
            _leftActivity = Mathf.Lerp(_leftActivity, left, blend);
            _rightActivity = Mathf.Lerp(_rightActivity, right, blend);

            var bothWorking = _leftActivity > 0.01f && _rightActivity > 0.01f
                && Mathf.Min(_leftActivity, _rightActivity)
                    >= _motion.TurnTolerance * Mathf.Max(_leftActivity, _rightActivity);

            if (!bothWorking)
            {
                var net = Force(left) - Force(right);

                if (Mathf.Abs(net) > 0.01f)
                {
                    LastSteerTorque = Mathf.Clamp(net * _motion.SteerArm, -_motion.MaxSteerTorque, _motion.MaxSteerTorque);
                    _canoe.ApplyTorque(Vector3.up * LastSteerTorque);
                }
            }
        }

        float ActiveForward(Oar oar)
        {
            if (oar == null || !oar.StrokeReady)
                return 0f;

            var value = oar.ForwardSpeed;

            return value >= _motion.MinStrokeSpeed ? value : 0f;
        }

        float ActiveBackward(Oar oar)
        {
            if (oar == null || !oar.StrokeReady)
                return 0f;

            var value = oar.ForwardSpeed;

            return value <= -_motion.MinStrokeSpeed ? value : 0f;
        }

        float Force(float handSpeed)
        {
            var speed = handSpeed * _motion.StrokeGain;

            return Mathf.Min(
                _motion.BladeGrip * speed + _motion.BladeDrag * speed * speed,
                _motion.MaxBladeForce);
        }
    }
}
