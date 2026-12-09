using UnityEngine;
using Zenject;

namespace ChasseGalerie.Gameplay
{
    public sealed class PlayerCharacter : MonoBehaviour
    {
        [Inject] private PlayerConfig _config;

        private Camera _headCamera;
        private bool _headingAligned;
        private bool _lookLocked;
        private float _lookBlendFrom;
        private float _lookBlendTo;
        private float _lookBlendStart;
        private float _lookBlendDuration;
        private float _lookPitch;
        private Quaternion _headRestRotation;

        public Transform Head => _headCamera.transform;

        public bool MovementLocked { get; set; }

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

            if (flatHead.sqrMagnitude < 0.0001f || transform.parent == null)
                return;

            var forwardBoat = transform.parent.forward;
            var flatBoat = new Vector3(forwardBoat.x, 0f, forwardBoat.z);

            var headYaw = Mathf.Atan2(flatHead.x, flatHead.z) * Mathf.Rad2Deg;
            var boatYaw = Mathf.Atan2(flatBoat.x, flatBoat.z) * Mathf.Rad2Deg;
            var delta = Mathf.DeltaAngle(headYaw, boatYaw);

            transform.rotation = Quaternion.Euler(0f, delta, 0f) * transform.rotation;
        }

        private void Update()
        {
            if (_lookBlendDuration <= 0f)
                return;

            var t = Mathf.Clamp01((Time.time - _lookBlendStart) / _lookBlendDuration);
            var smooth = Mathf.SmoothStep(0f, 1f, t);

            _lookPitch = Mathf.Lerp(_lookBlendFrom, _lookBlendTo, smooth);
            ApplyLookPitch();

            if (t >= 1f)
                _lookBlendDuration = 0f;
        }

        public void ForceLookUp(float degrees, float duration)
        {
            _lookLocked = true;
            _lookBlendFrom = _lookPitch;
            _lookBlendTo = Mathf.Clamp(-Mathf.Abs(degrees), -_config.MaxLookPitch, 0f);
            _lookBlendStart = Time.time;
            _lookBlendDuration = Mathf.Max(0.01f, duration);
        }

        public void ReleaseLook()
        {
            _lookLocked = false;
            _lookBlendDuration = 0f;
            _lookPitch = 0f;
            ApplyLookPitch();
        }

        public void Look(float yawDegrees, float pitchDegrees)
        {
            if (_lookLocked)
                return;

            transform.Rotate(0f, yawDegrees, 0f, Space.Self);

            _lookPitch = Mathf.Clamp(_lookPitch - pitchDegrees, -_config.MaxLookPitch, _config.MaxLookPitch);
            ApplyLookPitch();
        }

        private void ApplyLookPitch()
        {
            Head.localRotation = _headRestRotation * Quaternion.Euler(_lookPitch, 0f, 0f);
        }
    }
}
