using UnityEngine;
using UnityEngine.XR;
using Zenject;

namespace ChasseGalerie
{
    [DefaultExecutionOrder(-100)]
    public sealed class StationaryControls : MonoBehaviour
    {
        [SerializeField] private Transform player;
        [SerializeField] private FixedHeadPosition head;
        [SerializeField] private Transform leftController;
        [SerializeField] private Transform rightController;

        private PlayerConfig _config;
        private bool _headingAligned;
        private bool _recenterHeld;
        private bool _recenterRequested;

        [Inject]
        private void Construct(PlayerConfig config)
        {
            _config = config;
        }

        private void Awake()
        {
            if (leftController == null)
                leftController = GameObject.Find("Canoe/Player/XR Origin/Camera Offset/Left Controller")?.transform;

            if (rightController == null)
                rightController = GameObject.Find("Canoe/Player/XR Origin/Camera Offset/Right Controller")?.transform;
        }

        private void LateUpdate()
        {
            if (player == null || head == null)
                return;

            if (!_headingAligned)
            {
                AlignSpawnHeading();
                _headingAligned = true;
            }

            if (!_recenterRequested)
                return;

            _recenterRequested = false;
            Recenter();
        }

        private void Update()
        {
            ApplyControllerPositions();

            var right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);

            if (!right.isValid
                || !right.TryGetFeatureValue(CommonUsages.secondaryButton, out var pressed)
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

        private void AlignSpawnHeading()
        {
            if (_config == null || !_config.AlignSpawnHeading)
                return;

            Recenter();
        }

        public void Recenter()
        {
            if (player == null || head == null)
                return;

            var forward = head.transform.forward;
            var flatHead = new Vector3(forward.x, 0f, forward.z);

            if (flatHead.sqrMagnitude < 0.01f)
            {
                var up = head.transform.up;
                flatHead = new Vector3(up.x, 0f, up.z);
            }

            if (flatHead.sqrMagnitude < 0.0001f)
                return;

            var parent = player.parent;
            var forwardBoat = parent != null ? parent.forward : Vector3.forward;
            var flatBoat = new Vector3(forwardBoat.x, 0f, forwardBoat.z);

            if (flatBoat.sqrMagnitude < 0.0001f)
                flatBoat = Vector3.forward;

            var headYaw = Mathf.Atan2(flatHead.x, flatHead.z) * Mathf.Rad2Deg;
            var boatYaw = Mathf.Atan2(flatBoat.x, flatBoat.z) * Mathf.Rad2Deg;
            var delta = Mathf.DeltaAngle(headYaw, boatYaw);

            player.rotation = Quaternion.Euler(0f, delta, 0f) * player.rotation;
        }

        private void ApplyControllerPositions()
        {
            if (leftController == null || rightController == null || head == null)
                return;

            var headDevice = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            var leftDevice = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            var rightDevice = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);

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
            var origin = cameraOffset != null ? cameraOffset.parent : null;
            var controllerParent = leftController.parent;

            if (cameraOffset == null || origin == null || controllerParent == null)
                return;

            var headWorld = origin.TransformPoint(headPosition);
            var headLocal = controllerParent.InverseTransformPoint(headWorld);
            var offset = new Vector3(headLocal.x, headLocal.y - head.LocalPosition.y, headLocal.z);

            var leftWorld = origin.TransformPoint(leftPosition);
            var rightWorld = origin.TransformPoint(rightPosition);

            leftController.localPosition = controllerParent.InverseTransformPoint(leftWorld) - offset;
            rightController.localPosition = controllerParent.InverseTransformPoint(rightWorld) - offset;
        }
    }
}
