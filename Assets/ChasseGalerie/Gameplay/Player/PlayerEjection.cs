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

        private ProceduralTerrainWorld _terrain;
        private TerrainSurfaceSampler _sampler;
        private FixedHeadPosition _head;
        private Vector3 _velocity;
        private bool _hasSampler;
        private bool _falling;
        private bool _ejected;

        public bool HasLanded { get; private set; }

        private void Awake()
        {
            _head = GetComponentInChildren<FixedHeadPosition>(true);
        }

        public void Eject(Vector3 sourceVelocity)
        {
            if (_ejected)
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
            _falling = true;
        }

        private void FixedUpdate()
        {
            if (!_falling)
                return;

            _velocity += Physics.gravity * Time.fixedDeltaTime;

            var position = transform.position + _velocity * Time.fixedDeltaTime;
            var ground = SampleGround(position);

            if (position.y <= ground)
            {
                position.y = ground;
                _velocity = Vector3.zero;
                _falling = false;
                HasLanded = true;

                if (_head != null)
                    _head.LocalPosition = new Vector3(_head.LocalPosition.x, groundedHeadHeight, _head.LocalPosition.z);
            }

            transform.position = position;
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
