using UnityEngine;
using UnityEngine.XR;
using Zenject;

namespace ChasseGalerie
{
    public sealed class CanoeLift : MonoBehaviour
    {
        private CanoeLiftConfig _config;

        public float PitchInput { get; private set; }
        public float RollInput { get; private set; }
        public float Input => PitchInput;
        public float LastForce => 0f;
        public float RawLeft { get; private set; }
        public float RawRight { get; private set; }
        public float RawLeftX { get; private set; }
        public float RawRightX { get; private set; }
        public float? ReplayInput;
        public float? ReplayRoll;

        [Inject]
        private void Construct(CanoeLiftConfig config)
        {
            _config = config;
        }

        private void FixedUpdate()
        {
            var left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            var right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            RawLeft = 0f;
            RawRight = 0f;
            RawLeftX = 0f;
            RawRightX = 0f;

            if (left.isValid && left.TryGetFeatureValue(CommonUsages.primary2DAxis, out var leftAxis))
            {
                RawLeft = leftAxis.y;
                RawLeftX = leftAxis.x;
            }

            if (right.isValid && right.TryGetFeatureValue(CommonUsages.primary2DAxis, out var rightAxis))
            {
                RawRight = rightAxis.y;
                RawRightX = rightAxis.x;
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
            PitchInput = Mathf.Lerp(PitchInput, pitch, blend);
            RollInput = Mathf.Lerp(RollInput, roll, blend);
        }
    }
}
