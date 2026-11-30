using UnityEngine;
using Zenject;

namespace ChasseGalerie.Gameplay
{
    public sealed class PlayerCharacter : MonoBehaviour, IPlayerCharacter
    {
        private Camera _headCamera;
        private PlayerConfig _config;
        private bool _headingAligned;
        private float _lookPitch;
        private Quaternion _headRestRotation;

        public Transform Head => _headCamera.transform;

        [Inject]
        private void Construct(PlayerConfig config)
        {
            _config = config;
        }

        private void Awake()
        {
            _headCamera = GetComponentInChildren<Camera>();
            _headRestRotation = _headCamera.transform.localRotation;
        }

        private void LateUpdate()
        {
            if (_headingAligned || !_config.AlignSpawnHeading)
                return;

            Recenter();
            _headingAligned = true;
        }

        public void Recenter()
        {
            var forward = Head.forward;
            var flatHead = new Vector3(forward.x, 0f, forward.z);

            if (flatHead.sqrMagnitude < 0.01f)
            {
                var up = Head.up;
                flatHead = new Vector3(up.x, 0f, up.z);
            }

            if (flatHead.sqrMagnitude < 0.0001f)
                return;

            var forwardBoat = transform.parent.forward;
            var flatBoat = new Vector3(forwardBoat.x, 0f, forwardBoat.z);

            var headYaw = Mathf.Atan2(flatHead.x, flatHead.z) * Mathf.Rad2Deg;
            var boatYaw = Mathf.Atan2(flatBoat.x, flatBoat.z) * Mathf.Rad2Deg;
            var delta = Mathf.DeltaAngle(headYaw, boatYaw);

            transform.rotation = Quaternion.Euler(0f, delta, 0f) * transform.rotation;
        }

        public void Look(float yawDegrees, float pitchDegrees)
        {
            transform.Rotate(0f, yawDegrees, 0f, Space.Self);

            _lookPitch = Mathf.Clamp(_lookPitch - pitchDegrees, -_config.MaxLookPitch, _config.MaxLookPitch);
            Head.localRotation = _headRestRotation * Quaternion.Euler(_lookPitch, 0f, 0f);
        }
    }
}
