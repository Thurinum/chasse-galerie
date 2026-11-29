using UnityEngine;
using UnityEngine.XR;
using Zenject;

namespace ChasseGalerie
{
    public sealed class CanoeLift : MonoBehaviour
    {
        CanoeLiftConfig _config;
        float _pitch;
        float _roll;

        public float PitchInput => _pitch;
        public float RollInput => _roll;
        public float Input => _pitch;
        public float LastForce => 0f;
        public float RawLeft { get; private set; }
        public float RawRight { get; private set; }
        public float RawLeftX { get; private set; }
        public float RawRightX { get; private set; }
        public float? ReplayInput;
        public float? ReplayRoll;

        [Inject]
        void Construct(CanoeLiftConfig config)
        {
            _config = config;
        }

        void FixedUpdate()
        {
            var left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            var right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            RawLeft = 0f;
            RawRight = 0f;
            RawLeftX = 0f;
            RawRightX = 0f;
            Vector2 axis;

            if (left.isValid && left.TryGetFeatureValue(CommonUsages.primary2DAxis, out axis))
            {
                RawLeft = axis.y;
                RawLeftX = axis.x;
            }

            if (right.isValid && right.TryGetFeatureValue(CommonUsages.primary2DAxis, out axis))
            {
                RawRight = axis.y;
                RawRightX = axis.x;
            }

            var pitch = Mathf.Abs(RawLeft) >= Mathf.Abs(RawRight) ? RawLeft : RawRight;
            var roll = Mathf.Abs(RawLeftX) >= Mathf.Abs(RawRightX) ? RawLeftX : RawRightX;
            pitch = Mathf.Abs(pitch) < _config.Deadzone ? 0f : pitch;
            roll = Mathf.Abs(roll) < _config.RollDeadzone ? 0f : roll;

            if (ReplayInput.HasValue)
                pitch = ReplayInput.Value;
            if (ReplayRoll.HasValue)
                roll = ReplayRoll.Value;

            var blend = 1f - Mathf.Exp(-_config.InputSmoothing * Time.fixedDeltaTime);
            _pitch = Mathf.Lerp(_pitch, pitch, blend);
            _roll = Mathf.Lerp(_roll, roll, blend);
        }
    }
}
