using ChasseGalerie.ProceduralTerrain;
using UnityEngine;

namespace ChasseGalerie.Gameplay
{
    public sealed class PlayerEjection : MonoBehaviour
    {
        [SerializeField] private float inheritSpeed = 0.35f;
        [SerializeField] private float ejectUpSpeed = 4.5f;
        [SerializeField] private float ejectSideSpeed = 1.5f;
        [SerializeField] private float ejectForwardSpeed = 1f;
        [SerializeField] private float groundedHeadHeight = 0.6f;
        [Tooltip("Tumble speed of the ejected player, in degrees per second.")]
        [SerializeField] private float spinSpeed = 180f;
        [Tooltip("Random variation around the tumble speed.")]
        [SerializeField] private float spinVariance = 60f;
        [Tooltip("How quickly the ejected player stops sliding and rolling on the ground.")]
        [SerializeField] private float groundFriction = 6f;
        [Tooltip("Minimum distance the camera keeps from the terrain.")]
        [SerializeField] private float cameraClearance = 0.2f;
        [Tooltip("Upward camera pitch the player is forced into when dying.")]
        [SerializeField] private float deathLookUpDegrees = 80f;
        [Tooltip("Seconds after the ejection before the camera is forced to look up.")]
        [SerializeField] private float deathLookUpDelay = 1.1f;
        [Tooltip("Seconds the player takes to settle into the death pose.")]
        [SerializeField] private float deathPoseSeconds = 1f;

        private ProceduralTerrainWorld _terrain;
        private TerrainSurfaceSampler _sampler;
        private FixedHeadPosition _head;
        private PlayerCharacter _player;
        private Transform _homeParent;
        private Vector3 _homeLocalPosition;
        private Quaternion _homeLocalRotation;
        private Vector3 _homeHeadLocalPosition;
        private Vector3 _velocity;
        private Vector3 _spin;
        private bool _hasSampler;
        private bool _falling;
        private bool _grounded;
        private bool _posed;
        private bool _ejected;
        private float _poseAt;
        private float _poseStartTime;
        private float _poseDuration;
        private Quaternion _poseStartRotation;
        private Quaternion _poseEndRotation;
        private Vector3 _headPoseStart;
        private Vector3 _headPoseEnd;

        public bool HasLanded { get; private set; }

        private void Awake()
        {
            _head = GetComponentInChildren<FixedHeadPosition>(true);
            _player = GetComponent<PlayerCharacter>();
            _homeParent = transform.parent;
            _homeLocalPosition = transform.localPosition;
            _homeLocalRotation = transform.localRotation;

            if (_head != null)
                _homeHeadLocalPosition = _head.LocalPosition;
        }

        public void Reboard()
        {
            _falling = false;
            _grounded = false;
            _posed = false;
            _ejected = false;
            _velocity = Vector3.zero;
            _spin = Vector3.zero;
            HasLanded = false;

            transform.SetParent(_homeParent, false);
            transform.localPosition = _homeLocalPosition;
            transform.localRotation = _homeLocalRotation;

            if (_head != null)
                _head.LocalPosition = _homeHeadLocalPosition;

            _player?.ReleaseLook();
        }

        public void Eject(Vector3 sourceVelocity)
        {
            if (!Application.isPlaying || _ejected)
                return;

            _ejected = true;
            _terrain = FindFirstObjectByType<ProceduralTerrainWorld>();

            if (_terrain != null)
            {
                _sampler = _terrain.CreateSurfaceSampler();
                _hasSampler = true;
            }

            var flat = new Vector3(sourceVelocity.x, 0f, sourceVelocity.z);
            var forward = transform.forward;
            forward.y = 0f;

            if (forward.sqrMagnitude < 0.0001f)
                forward = Vector3.forward;

            forward.Normalize();

            var right = Vector3.Cross(Vector3.up, forward);

            transform.SetParent(null, true);
            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

            _velocity = flat * inheritSpeed
                        + Vector3.up * ejectUpSpeed
                        + right * ejectSideSpeed
                        + forward * ejectForwardSpeed;

            var tumble = spinSpeed + Random.Range(-spinVariance, spinVariance);

            _spin = right * tumble
                    + forward * Random.Range(-spinVariance, spinVariance) * 0.5f
                    + Random.insideUnitSphere * (spinVariance * 0.35f);
            _falling = true;
            _grounded = false;
            _posed = false;
            _poseAt = Time.time + deathLookUpDelay;
        }

        private void FixedUpdate()
        {
            if (!_falling)
                return;

            var deltaTime = Time.fixedDeltaTime;
            _velocity += Physics.gravity * deltaTime;

            var position = transform.position + _velocity * deltaTime;

            if (!_posed && Time.time >= _poseAt)
                ApplyDeathPose();

            if (_spin.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.AngleAxis(_spin.magnitude * deltaTime, _spin.normalized) * transform.rotation;

            if (_poseDuration > 0f)
            {
                var poseT = Mathf.Clamp01((Time.time - _poseStartTime) / _poseDuration);
                var smooth = Mathf.SmoothStep(0f, 1f, poseT);

                transform.rotation = Quaternion.Slerp(_poseStartRotation, _poseEndRotation, smooth);

                if (_head != null)
                    _head.LocalPosition = Vector3.Lerp(_headPoseStart, _headPoseEnd, smooth);

                if (poseT >= 1f)
                    _poseDuration = 0f;
            }

            transform.position = position;

            if (!_grounded)
            {
                var ground = SampleGround(position);

                if (position.y <= ground || CameraHitsGround())
                {
                    transform.position = new Vector3(position.x, Mathf.Max(position.y, ground), position.z);
                    _grounded = true;
                    HasLanded = true;
                    _velocity = new Vector3(_velocity.x, 0f, _velocity.z);

                    if (!_posed)
                        ApplyDeathPose();
                    else
                        KeepCameraAboveGround();
                }
                else
                {
                    KeepCameraAboveGround();
                }

                return;
            }

            var floor = SampleGround(transform.position);
            transform.position = new Vector3(transform.position.x, floor, transform.position.z);

            KeepCameraAboveGround();

            var damping = Mathf.Exp(-groundFriction * deltaTime);
            var sliding = new Vector3(_velocity.x, 0f, _velocity.z) * damping;

            _velocity = sliding;

            if (sliding.sqrMagnitude < 0.01f)
            {
                _velocity = Vector3.zero;
                _falling = false;
            }
        }

        private void ApplyDeathPose()
        {
            _posed = true;
            _spin = Vector3.zero;
            _poseStartRotation = transform.rotation;
            _poseEndRotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            _poseStartTime = Time.time;
            _poseDuration = Mathf.Max(0.01f, deathPoseSeconds);

            if (_head != null)
            {
                _headPoseStart = _head.LocalPosition;
                _headPoseEnd = new Vector3(_headPoseStart.x, groundedHeadHeight, _headPoseStart.z);
            }

            _player?.ForceLookUp(deathLookUpDegrees, deathPoseSeconds);
            KeepCameraAboveGround();
        }

        private bool CameraHitsGround()
        {
            if (_head == null)
                return false;

            var cameraPosition = _head.transform.position;
            return cameraPosition.y <= SampleGround(cameraPosition) + cameraClearance;
        }

        private void KeepCameraAboveGround()
        {
            var camera = _head != null ? _head.transform : transform;
            var minimum = SampleGround(camera.position) + cameraClearance;

            if (camera.position.y < minimum)
                transform.position += Vector3.up * (minimum - camera.position.y);
        }

        private float SampleGround(Vector3 position)
        {
            if (_terrain == null)
                return 0f;

            if (!_hasSampler)
            {
                _sampler = _terrain.CreateSurfaceSampler();
                _hasSampler = true;
            }

            return _sampler.TrySampleHeight(position.x, position.z, out var height, out _)
                ? height
                : _terrain.SampleHeight(position.x, position.z);
        }
    }
}
