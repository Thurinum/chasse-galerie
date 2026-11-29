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

        [Inject]
        void Construct(ICanoeMotion canoe, CanoeLiftConfig config)
        {
            _canoe = canoe;
            _config = config;
        }

        void FixedUpdate()
        {
            var target = ReadVertical();
            var blend = 1f - Mathf.Exp(-_config.InputSmoothing * Time.fixedDeltaTime);
            _input = Mathf.Lerp(_input, target, blend);

            if (Mathf.Abs(_input) < 0.001f)
                return;

            _canoe.ApplyForce(Vector3.up * (_input * _config.LiftForce), _canoe.Body.worldCenterOfMass);
        }

        float ReadVertical()
        {
            var left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            var right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            var leftValue = 0f;
            var rightValue = 0f;
            Vector2 axis;

            if (left.isValid && left.TryGetFeatureValue(CommonUsages.primary2DAxis, out axis))
                leftValue = axis.y;

            if (right.isValid && right.TryGetFeatureValue(CommonUsages.primary2DAxis, out axis))
                rightValue = axis.y;

            var value = Mathf.Abs(leftValue) >= Mathf.Abs(rightValue) ? leftValue : rightValue;

            return Mathf.Abs(value) < _config.Deadzone ? 0f : value;
        }
    }
}
