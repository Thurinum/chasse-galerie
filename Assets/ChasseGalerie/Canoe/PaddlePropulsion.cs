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
        CanoeAttitude _attitude;
        float _leftActivity;
        float _rightActivity;

        public float LastThrust { get; private set; }
        public float LastSteerTorque { get; private set; }
        public float LastRollTorque { get; private set; }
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
            _attitude = GetComponent<CanoeAttitude>();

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
            LastRollTorque = 0f;

            var leftForward = Mathf.Max(0f, leftOar.ForwardSpeed);
            var rightForward = Mathf.Max(0f, rightOar.ForwardSpeed);
            var body = _canoe.Body;

            var sum = leftForward + rightForward;

            if (sum > 0f)
            {
                var speed = sum * _motion.StrokeGain;
                var magnitude = Mathf.Min(
                    _motion.BladeGrip * speed + _motion.BladeDrag * speed * speed,
                    _motion.MaxBladeForce);

                LastThrust = magnitude;
                _canoe.ApplyForce(body.transform.forward * magnitude, body.worldCenterOfMass);
                _propulsion.Engage();
            }

            var deltaTime = Time.fixedDeltaTime;
            var blend = 1f - Mathf.Exp(-deltaTime / Mathf.Max(0.01f, _motion.ActivitySmoothing));
            _leftActivity = Mathf.Lerp(_leftActivity, leftForward, blend);
            _rightActivity = Mathf.Lerp(_rightActivity, rightForward, blend);

            var bothWorking = _leftActivity > 0.01f && _rightActivity > 0.01f
                && Mathf.Min(_leftActivity, _rightActivity)
                    >= _motion.TurnTolerance * Mathf.Max(_leftActivity, _rightActivity);

            if (!bothWorking)
            {
                var net = Force(leftForward) - Force(rightForward);

                if (Mathf.Abs(net) > 0.01f)
                {
                    LastSteerTorque = net * _motion.SteerArm;
                    _canoe.ApplyTorque(body.transform.up * LastSteerTorque);
                }
            }

            var lateral = leftOar.LateralSpeed + rightOar.LateralSpeed;

            if (Mathf.Abs(lateral) > _motion.RollDeadzone)
            {
                LastRollTorque = -lateral * _motion.RollGain;
                _canoe.ApplyTorque(body.transform.forward * LastRollTorque);

                if (_attitude != null)
                    _attitude.NotifyRollInput();
            }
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
