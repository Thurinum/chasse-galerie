using UnityEngine;
using UnityEngine.XR;
using Zenject;

namespace ChasseGalerie
{
    [DefaultExecutionOrder(250)]
    public sealed class StationaryControls : MonoBehaviour
    {
        [SerializeField] Transform player;
        [SerializeField] FixedHeadPosition head;

        PlayerConfig _config;
        Vector3 _basePlayerPosition;
        bool _headingAligned;
        bool _recenterHeld;
        bool _recenterRequested;

        [Inject]
        void Construct(PlayerConfig config)
        {
            _config = config;
        }

        void Start()
        {
            if (player != null)
                _basePlayerPosition = player.localPosition;
        }

        void LateUpdate()
        {
            if (player == null || head == null || !head.HasTrackedStart)
            {
                _recenterRequested = false;
                return;
            }

            if (!_headingAligned)
            {
                AlignSpawnHeading();
                _headingAligned = true;
            }

            var parent = player.parent;
            var headParent = head.transform.parent;

            if (parent == null || headParent == null)
            {
                _recenterRequested = false;
                return;
            }

            var drift = headParent.rotation * head.BodyOffset;

            player.localPosition = _basePlayerPosition - parent.InverseTransformVector(drift);

            if (_recenterRequested)
            {
                _recenterRequested = false;
                Recenter();
            }
        }

        void Update()
        {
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

        void AlignSpawnHeading()
        {
            if (_config == null || !_config.AlignSpawnHeading)
                return;

            Recenter();
        }

        public void Recenter()
        {
            if (player == null || head == null || !head.HasTrackedStart)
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

            var before = head.transform.position;
            player.rotation = Quaternion.Euler(0f, delta, 0f) * player.rotation;
            var after = head.transform.position;
            var horizontal = before - after;
            horizontal.y = 0f;
            player.position += horizontal;

            if (parent != null)
                _basePlayerPosition = player.localPosition;
        }
    }
}
