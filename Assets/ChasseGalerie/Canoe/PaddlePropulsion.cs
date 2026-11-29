using UnityEngine;
using Zenject;

namespace ChasseGalerie
{
    [DefaultExecutionOrder(100)]
    public sealed class PaddlePropulsion : MonoBehaviour
    {
        [SerializeField] private Oar leftOar;

        [SerializeField] private Oar rightOar;

        private ICanoeMotion _canoe;
        private ICanoePropulsion _propulsion;
        private PaddleMotionConfig _motion;
        private float _leftNeutralZ;
        private float _rightNeutralZ;
        private bool _leftNeutralReady;
        private bool _rightNeutralReady;
        private float _steer;

        public float LastThrust { get; private set; }
        public float LastSteerTorque { get; private set; }
        public float LastBrake { get; private set; }
        public float LastRollTorque => 0f;
        public float LeftActivity { get; private set; }
        public float RightActivity { get; private set; }

        [Inject]
        private void Construct(ICanoeMotion canoe, ICanoePropulsion propulsion, PaddleMotionConfig motion)
        {
            _canoe = canoe;
            _propulsion = propulsion;
            _motion = motion;
        }

        private void Awake()
        {
            if (leftOar == null)
                leftOar = GameObject.Find("Canoe/Oar_L").GetComponent<Oar>();
            if (rightOar == null)
                rightOar = GameObject.Find("Canoe/Oar_R").GetComponent<Oar>();
        }

        private void FixedUpdate()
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
                var magnitude = StrokeForce(sum);

                LastThrust = magnitude;
                _canoe.ApplyForce(forward * magnitude, body.worldCenterOfMass);
                _propulsion.Engage();
            }

            UpdateNeutral(leftOar, ref _leftNeutralZ, ref _leftNeutralReady);
            UpdateNeutral(rightOar, ref _rightNeutralZ, ref _rightNeutralReady);

            var leftBack = BackstrokeSpeed(leftOar, _leftNeutralZ);
            var rightBack = BackstrokeSpeed(rightOar, _rightNeutralZ);

            if (leftBack > 0f && rightBack > 0f && forwardSpeed > -_motion.MaxReverseSpeed)
            {
                var back = leftBack + rightBack;
                var magnitude = BrakeForce(back);

                LastBrake = magnitude;
                _canoe.ApplyForce(-forward * magnitude, body.worldCenterOfMass);
            }

            var deltaTime = Time.fixedDeltaTime;
            var blend = 1f - Mathf.Exp(-deltaTime / Mathf.Max(0.01f, _motion.ActivitySmoothing));
            LeftActivity = Mathf.Lerp(LeftActivity, left, blend);
            RightActivity = Mathf.Lerp(RightActivity, right, blend);

            var leftSteer = SteerEffort(leftOar);
            var rightSteer = SteerEffort(rightOar);

            var bothWorking = leftSteer > 0f && rightSteer > 0f
                && Mathf.Min(leftSteer, rightSteer) >= _motion.TurnTolerance * Mathf.Max(leftSteer, rightSteer);

            var targetSteer = 0f;

            if (!bothWorking && (leftSteer > 0f || rightSteer > 0f))
            {
                var net = Force(leftSteer) - Force(rightSteer);

                if (Mathf.Abs(net) >= _motion.MinSteerForce)
                    targetSteer = Mathf.Clamp(net * _motion.SteerArm, -_motion.MaxSteerTorque, _motion.MaxSteerTorque);
            }

            var steerBlend = 1f - Mathf.Exp(-deltaTime / Mathf.Max(0.01f, _motion.SteerSmoothing));
            _steer = Mathf.Lerp(_steer, targetSteer, steerBlend);

            if (Mathf.Abs(_steer) <= 0.01f)
                return;

            LastSteerTorque = _steer;
            _canoe.ApplyTorque(Vector3.up * _steer);
        }

        private float ActiveForward(Oar oar)
        {
            if (oar == null || !oar.StrokeReady)
                return 0f;

            var value = oar.ForwardSpeed;

            return value >= _motion.MinStrokeSpeed ? value : 0f;
        }

        private float SteerEffort(Oar oar)
        {
            if (oar == null || !oar.StrokeReady)
                return 0f;

            var forward = oar.ForwardSpeed;
            var lateral = oar.LateralSpeed;
            var speed = Mathf.Sqrt(forward * forward + lateral * lateral);

            return speed >= _motion.MinStrokeSpeed ? speed : 0f;
        }

        private float BackstrokeSpeed(Oar oar, float neutralZ)
        {
            if (oar == null || !oar.StrokeReady)
                return 0f;

            var value = oar.ForwardSpeed;

            if (value > -_motion.MinStrokeSpeed)
                return 0f;

            var depth = neutralZ - oar.HandLocal.z;

            return depth >= _motion.BackstrokeMargin ? -value : 0f;
        }

        private void UpdateNeutral(Oar oar, ref float neutralZ, ref bool ready)
        {
            if (oar == null || !oar.IsSelected)
            {
                ready = false;
                return;
            }

            if (!oar.StrokeReady)
                return;

            if (!ready)
            {
                neutralZ = oar.HandLocal.z;
                ready = true;
                return;
            }

            if (Mathf.Abs(oar.ForwardSpeed) < _motion.MinStrokeSpeed)
                neutralZ = oar.HandLocal.z;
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

        private float Force(float handSpeed)
        {
            return StrokeForce(handSpeed);
        }
    }
}
