using UnityEngine;
using Zenject;

namespace ChasseGalerie
{
    public sealed class CanoeAttitude
    {
        [Inject] private CanoeAttitudeConfig _config;
        [Inject] private CanoeLiftConfig _control;

        private float _lastRollInput = float.NegativeInfinity;
        private float _destabilizedUntil;
        private float _destabilizeLevelScale = 1f;

        public float PitchInput { get; set; }
        public float RollInput { get; set; }
        public float SmoothedPitch { get; private set; }
        public float SmoothedRoll { get; private set; }
        public float LastLevelTorque { get; private set; }
        public float PitchAngle { get; private set; }
        public float TargetPitch { get; private set; }
        public float MaxAngularSpeed => _config.MaxAngularSpeed;
        public Vector3 InertiaTensor => _config.InertiaTensor;

        public bool IsDestabilized => Time.time < _destabilizedUntil;

        public float MaxImpactSpinRate(float maxDegrees)
        {
            var drag = Mathf.Min(_config.YawDrag, Mathf.Min(_config.PitchDrag, _config.RollDrag));
            var decay = Mathf.Max(0.01f, drag * Mathf.Clamp01(_config.DestabilizeDragScale));
            return Mathf.Max(0f, maxDegrees) * Mathf.Deg2Rad * decay;
        }

        public void Destabilize(Rigidbody body, float duration, float levelScale)
        {
            _destabilizedUntil = Mathf.Max(_destabilizedUntil, Time.time + Mathf.Max(0f, duration));
            _destabilizeLevelScale = Mathf.Clamp01(levelScale);

            if (body != null)
                body.maxAngularVelocity = _config.MaxAngularSpeed * Mathf.Max(1f, _config.DestabilizeAngularMultiplier);
        }

        public void Tick(Rigidbody body, float dt)
        {
            var destabilized = Time.time < _destabilizedUntil;
            var angularLimit = _config.MaxAngularSpeed;

            if (destabilized || body.angularVelocity.magnitude > angularLimit)
                angularLimit *= Mathf.Max(1f, _config.DestabilizeAngularMultiplier);

            body.maxAngularVelocity = angularLimit;

            float blend = 1f - Mathf.Exp(-_control.InputSmoothing * dt);
            SmoothedPitch = Mathf.Clamp(Mathf.Lerp(SmoothedPitch, PitchInput, blend), -1f, 1f);
            SmoothedRoll = Mathf.Clamp(Mathf.Lerp(SmoothedRoll, RollInput, blend), -1f, 1f);

            LastLevelTorque = 0f;

            Vector3 localAngular = body.transform.InverseTransformDirection(body.angularVelocity);
            float dragScale = destabilized ? Mathf.Clamp01(_config.DestabilizeDragScale) : 1f;

            Vector3 angularDrag = new Vector3(
                -localAngular.x * _config.PitchDrag,
                -localAngular.y * _config.YawDrag,
                -localAngular.z * _config.RollDrag) * dragScale;

            body.AddTorque(body.transform.TransformDirection(angularDrag), ForceMode.Acceleration);

            float pitchInput = SmoothedPitch;
            float rollInput = SmoothedRoll;

            PitchAngle = Mathf.Asin(Mathf.Clamp(body.transform.forward.y, -1f, 1f));
            TargetPitch = pitchInput * _control.MaxPitch * Mathf.Deg2Rad;

            float pitchTorque = (PitchAngle - TargetPitch) * _control.PitchSpring - localAngular.x * _control.PitchDamping;

            body.AddTorque(body.transform.right * pitchTorque, ForceMode.Acceleration);

            if (Mathf.Abs(rollInput) > _control.RollDeadzone)
            {
                _lastRollInput = Time.time;

                float targetRollRate = -rollInput * _control.MaxRollRate * Mathf.Deg2Rad;
                float rollTorque = (targetRollRate - localAngular.z) * _control.RollResponse;

                body.AddTorque(body.transform.forward * rollTorque, ForceMode.Acceleration);
                return;
            }

            if (Time.time - _lastRollInput < _config.RestabilizeDelay)
                return;

            Vector3 up = body.transform.up;
            Vector3 axis = Vector3.Cross(up, Vector3.up);

            if (axis.sqrMagnitude < 0.0001f)
            {
                if (up.y >= 0f)
                    return;

                axis = body.transform.forward;
            }

            axis.Normalize();
            float angle = Vector3.Angle(up, Vector3.up) * Mathf.Deg2Rad;
            float levelSpeed = Vector3.Dot(body.angularVelocity, axis);

            float levelScale = destabilized ? _destabilizeLevelScale : 1f;
            LastLevelTorque = (angle * _config.LevelSpring - levelSpeed * _config.LevelDamping) * levelScale;
            body.AddTorque(axis * LastLevelTorque, ForceMode.Acceleration);
        }
    }
}
