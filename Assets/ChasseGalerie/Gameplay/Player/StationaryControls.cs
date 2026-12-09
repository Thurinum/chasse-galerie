using UnityEngine;
using UnityEngine.XR;
using Zenject;

namespace ChasseGalerie.Gameplay
{
    [DefaultExecutionOrder(-100)]
    public sealed class StationaryControls : MonoBehaviour
    {
        [Inject] private CanoeAttitude _attitude;
        [Inject] private CanoeLiftConfig _lift;
        [Inject] private PlayerCharacter _player;
        [Inject] private PlayerConfig _config;

        [SerializeField] private FixedHeadPosition head;
        [SerializeField] private Transform leftController;
        [SerializeField] private Transform rightController;

        private bool _recenterHeld;
        private bool _recenterRequested;
        private bool _restartHeld;

        private void Update()
        {
            if (_config.UseDesktopControls)
                return;

            var headDevice = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            var leftDevice = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            var rightDevice = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);

            ApplyControllerPositions(headDevice, leftDevice, rightDevice);

            UpdateRestart(leftDevice);

            if (_player.MovementLocked)
            {
                _attitude.PitchInput = 0f;
                _attitude.RollInput = 0f;
            }
            else
            {
                ApplyAttitude(leftDevice, rightDevice);
            }

            UpdateRecenter(rightDevice);
        }

        private void LateUpdate()
        {
            if (!_recenterRequested)
                return;

            _recenterRequested = false;
            _player.Recenter();
        }

        private void ApplyAttitude(InputDevice leftDevice, InputDevice rightDevice)
        {
            var leftY = 0f;
            var leftX = 0f;
            var rightY = 0f;
            var rightX = 0f;

            if (leftDevice.isValid && leftDevice.TryGetFeatureValue(CommonUsages.primary2DAxis, out var leftAxis))
            {
                leftY = leftAxis.y;
                leftX = leftAxis.x;
            }

            if (rightDevice.isValid && rightDevice.TryGetFeatureValue(CommonUsages.primary2DAxis, out var rightAxis))
            {
                rightY = rightAxis.y;
                rightX = rightAxis.x;
            }

            var pitch = Mathf.Abs(leftY) >= Mathf.Abs(rightY) ? leftY : rightY;
            var roll = Mathf.Abs(leftX) >= Mathf.Abs(rightX) ? leftX : rightX;

            _attitude.PitchInput = Mathf.Abs(pitch) < _lift.Deadzone ? 0f : pitch;
            _attitude.RollInput = Mathf.Abs(roll) < _lift.RollDeadzone ? 0f : roll;
        }

        private void UpdateRecenter(InputDevice rightDevice)
        {
            if (!rightDevice.isValid
                || !rightDevice.TryGetFeatureValue(CommonUsages.secondaryButton, out var pressed)
                || !pressed)
            {
                _recenterHeld = false;
                return;
            }

            if (_recenterHeld)
                return;

            _recenterHeld = true;
            _recenterRequested = true;
        }

        private void ApplyControllerPositions(InputDevice headDevice, InputDevice leftDevice, InputDevice rightDevice)
        {
            if (!headDevice.isValid
                || !leftDevice.isValid
                || !rightDevice.isValid)
            {
                return;
            }

            if (!headDevice.TryGetFeatureValue(CommonUsages.centerEyePosition, out var headPosition)
                || headPosition.sqrMagnitude < 0.001f)
            {
                return;
            }

            if (!leftDevice.TryGetFeatureValue(CommonUsages.devicePosition, out var leftPosition)
                || !rightDevice.TryGetFeatureValue(CommonUsages.devicePosition, out var rightPosition))
            {
                return;
            }

            var cameraOffset = head.transform.parent;
            var origin = cameraOffset.parent;
            var controllerParent = leftController.parent;
            var headWorld = origin.TransformPoint(headPosition);
            var headLocal = controllerParent.InverseTransformPoint(headWorld);
            var offset = new Vector3(headLocal.x, headLocal.y - head.LocalPosition.y, headLocal.z);
            var leftWorld = origin.TransformPoint(leftPosition);
            var rightWorld = origin.TransformPoint(rightPosition);

            leftController.localPosition = controllerParent.InverseTransformPoint(leftWorld) - offset;
            rightController.localPosition = controllerParent.InverseTransformPoint(rightWorld) - offset;
        }
        private void UpdateRestart(InputDevice leftDevice)
        {
            bool pressed = false;

            if (leftDevice.isValid)
            {
                leftDevice.TryGetFeatureValue(CommonUsages.secondaryButton, out pressed);
            }

            if (pressed && !_restartHeld)
            {
                GameRestarter.Restart();
            }

            _restartHeld = pressed;
        }
    }
}
