using UnityEngine;
using UnityEngine.XR;
using Zenject;

namespace ChasseGalerie
{
    public sealed class CanoeLift : MonoBehaviour
    {
        CanoeLiftConfig _config;
        ICanoeMotion _canoe;
        float _input;

        public float Input => _input;
        public float LastForce { get; private set; }
        public float RawLeft { get; private set; }
        public float RawRight { get; private set; }
        public float? ReplayInput;

        [Inject]
        void Construct(ICanoeMotion canoe, CanoeLiftConfig config)
        {
            _canoe = canoe;
            _config = config;
        }

        void FixedUpdate()
        {
            LastForce = 0f;
            var target = ReplayInput ?? ReadVertical();
            var blend = 1f - Mathf.Exp(-_config.InputSmoothing * Time.fixedDeltaTime);
            _input = Mathf.Lerp(_input, target, blend);

            var body = _canoe.Body;
            var targetSpeed = _input * _config.MaxVerticalSpeed;
            var force = Mathf.Clamp(
                (targetSpeed - body.linearVelocity.y) * _config.LiftResponse,
                -_config.LiftForce,
                _config.LiftForce);

            LastForce = force;

            if (Mathf.Abs(force) > 1f)
                _canoe.ApplyForce(Vector3.up * force, body.worldCenterOfMass);
        }

        float ReadVertical()
        {
            var left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            var right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            RawLeft = 0f;
            RawRight = 0f;
            Vector2 axis;

            if (left.isValid && left.TryGetFeatureValue(CommonUsages.primary2DAxis, out axis))
                RawLeft = axis.y;

            if (right.isValid && right.TryGetFeatureValue(CommonUsages.primary2DAxis, out axis))
                RawRight = axis.y;

            var value = Mathf.Abs(RawLeft) >= Mathf.Abs(RawRight) ? RawLeft : RawRight;

            return Mathf.Abs(value) < _config.Deadzone ? 0f : value;
        }
    }
}
