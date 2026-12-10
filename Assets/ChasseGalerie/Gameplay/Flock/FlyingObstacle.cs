using ChasseGalerie.Gameplay.Audio;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Zenject;

namespace ChasseGalerie.Gameplay.Flock
{
    [RequireComponent(typeof(Animator))]
    public sealed class FlyingObstacle : MonoBehaviour
    {
        [Inject] private PlayerCharacter _player;
        [Inject] private GlowBirdConfig _config;
        [Inject] private AudioConfig _audioConfig;
        [Inject] private ImpactAudio _impactAudio;
        [Inject] private CanoeDriver _canoe;

        private Animator _animator;
        private TrailRenderer _trail;
        private Rigidbody _playerBody;
        private SphereCollider _grabCollider;
        private BirdFlock _flock;
        private Vector3 _velocity;
        private Vector3 _previousTargetPosition;
        private Vector3 _targetVelocity;
        private bool _hasTargetSample;
        private bool _crowPlayed;
        private bool _cuePlayed;
        private bool _whooshPlayed;
        private bool _grabReady;
        private float _lastDistance = -1f;
        private float _attackSide = 1f;
        private float _clearanceOffset;
        private float _lateralOffset;

        public Vector3 Velocity => _velocity;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _trail = GetComponentInChildren<TrailRenderer>(true);

            if (_animator != null)
                _animator.cullingMode = AnimatorCullingMode.CullCompletely;

            var renderers = GetComponentsInChildren<Renderer>(true);
            for (var i = 0; i < renderers.Length; i++)
            {
                renderers[i].shadowCastingMode = ShadowCastingMode.Off;
                renderers[i].receiveShadows = false;
            }
        }

        private void OnEnable()
        {
            _hasTargetSample = false;
            _crowPlayed = false;
            _cuePlayed = false;
            _whooshPlayed = false;
            _grabReady = false;
            _lastDistance = -1f;
            _targetVelocity = Vector3.zero;
            _playerBody = null;
            _attackSide = 1f;
            _clearanceOffset = 0f;
            _lateralOffset = 0f;

            if (_animator != null)
                _animator.Play("Fly", 0, 0f);
        }

        public void Configure(BirdFlock flock, float attackSide, float clearanceOffset, float lateralOffset)
        {
            _flock = flock;
            _attackSide = attackSide >= 0f ? 1f : -1f;
            _clearanceOffset = clearanceOffset;
            _lateralOffset = lateralOffset;

            if (_playerBody == null && _player != null)
                _playerBody = _player.GetComponentInParent<Rigidbody>();

            if (flock != null && !flock.Birds.Contains(this))
                flock.Birds.Add(this);
        }

        public void Launch(Vector3 initialVelocity)
        {
            _velocity = initialVelocity;
        }

        private void FixedUpdate()
        {
            if (_player == null)
                _player = FindFirstObjectByType<PlayerCharacter>();

            if (_player == null)
                return;

            var dt = Time.fixedDeltaTime;

            if (dt <= 0f)
                return;

            var target = TargetPosition();
            var previousTarget = _previousTargetPosition;

            if (!_hasTargetSample)
            {
                _previousTargetPosition = target;
                previousTarget = target;
                _hasTargetSample = true;
            }

            _targetVelocity = (target - _previousTargetPosition) / dt;
            _previousTargetPosition = target;

            if (_playerBody == null)
                _playerBody = _player.GetComponentInParent<Rigidbody>();

            var position = transform.position;
            var forward = FlatForward();

            if (!_crowPlayed)
            {
                _crowPlayed = true;
                _impactAudio?.PlayBirdCrow(position);
            }

            if (!_cuePlayed && (target - position).magnitude <= Mathf.Max(0f, _config.CueDistance))
            {
                _cuePlayed = true;
                _impactAudio?.PlayBirdCue(position);
            }

            if (!_grabReady && (target - position).magnitude <= _config.GrabSetupDistance)
                SetupGrab();

            if (PassedBehind(position, target, forward))
            {
                _flock?.Remove(this);
                Destroy(gameObject);
                return;
            }

            var acceleration = Steering(position, _velocity, target, forward);
            var nextPosition = position + _velocity * dt + acceleration * (0.5f * dt * dt);
            var nextAcceleration = Steering(nextPosition, _velocity + acceleration * dt, target, forward);

            _velocity += (acceleration + nextAcceleration) * (0.5f * dt);

            var maxSpeed = Mathf.Max(2f, Mathf.Max(0f, _config.AdvanceSpeed) + Mathf.Max(0f, _config.AltitudeSpeed));

            if (_velocity.sqrMagnitude > maxSpeed * maxSpeed)
                _velocity = _velocity.normalized * maxSpeed;

            transform.position = nextPosition;
            UpdateRotation();
            UpdateTrailLength();

            if (IsInAttackArc(position, target, forward) &&
                SegmentHitsSphere(position - previousTarget, nextPosition - target, Vector3.zero, _config.HitRadius))
            {
                ApplyImpact();
                BirdPopVfx.Spawn(transform.position, _config.BirdPopMaterial);
                _flock?.Remove(this);
                Destroy(gameObject);
                return;
            }

            var newDistance = (nextPosition - target).magnitude;

            if (_audioConfig != null && _whooshPlayed && newDistance > _audioConfig.WhooshAudibleDistance)
                _whooshPlayed = false;

            if (!_whooshPlayed && _audioConfig != null && _lastDistance >= 0f &&
                _lastDistance <= _audioConfig.WhooshAudibleDistance && newDistance > _lastDistance)
            {
                _whooshPlayed = true;
                _impactAudio?.PlayBirdWhoosh(transform.position, _lastDistance, _velocity.magnitude);
            }

            _lastDistance = newDistance;
        }

        private bool PassedBehind(Vector3 position, Vector3 target, Vector3 forward)
        {
            var offset = position - target;
            offset.y = 0f;

            return Vector3.Dot(offset, forward) < -Mathf.Max(0f, _config.DespawnBehindDistance);
        }

        private Vector3 Steering(Vector3 position, Vector3 velocity, Vector3 target, Vector3 forward)
        {
            var desired = AdvanceDesired(position, target, forward);
            var acceleration = (desired - velocity) * _config.AdvanceSteering;
            return Vector3.ClampMagnitude(acceleration, Mathf.Max(0f, _config.AdvanceMaxAcceleration));
        }

        private Vector3 AdvanceDesired(Vector3 position, Vector3 target, Vector3 forward)
        {
            var lane = ApproachPoint(target, forward) - position;

            if (lane.sqrMagnitude < 0.0001f)
                lane = forward;

            var direction = lane.normalized + BoidsDirection(position);

            if (direction.sqrMagnitude < 0.0001f)
                direction = forward;

            var desired = direction.normalized * Mathf.Max(0f, _config.AdvanceSpeed);
            desired.y = Mathf.Clamp(target.y - position.y, -1f, 1f) * Mathf.Max(0f, _config.AltitudeSpeed);

            return desired;
        }

        private Vector3 ApproachPoint(Vector3 target, Vector3 forward)
        {
            var right = Vector3.Cross(Vector3.up, forward);
            var clearance = Mathf.Max(0f, _config.CurtainClearance + _clearanceOffset);

            return target
                   + right * (_lateralOffset * Mathf.Clamp01(_config.AdvanceAimKeep))
                   + Vector3.up * (_attackSide * clearance);
        }

        private Vector3 BoidsDirection(Vector3 position)
        {
            if (_flock == null || _flock.Birds.Count <= 1 || _config.SeparationWeight <= 0f)
                return Vector3.zero;

            var neighborRadiusSquared = _config.NeighborRadius * _config.NeighborRadius;
            var separationRadiusSquared = _config.SeparationDistance * _config.SeparationDistance;
            var separation = Vector3.zero;

            for (var i = 0; i < _flock.Birds.Count; i++)
            {
                var other = _flock.Birds[i];

                if (other == null || other == this)
                    continue;

                var offset = position - other.transform.position;
                var squaredDistance = offset.sqrMagnitude;

                if (squaredDistance > neighborRadiusSquared || squaredDistance < 0.000001f)
                    continue;

                if (squaredDistance < separationRadiusSquared)
                    separation += offset / squaredDistance;
            }

            if (separation.sqrMagnitude < 0.000001f)
                return Vector3.zero;

            return separation.normalized * _config.SeparationWeight;
        }

        private void UpdateTrailLength()
        {
            if (_trail == null)
                return;

            var maxTime = Mathf.Max(0.05f, _config.TrailMaxTime);
            var minTime = Mathf.Clamp(_config.TrailMinTime, 0.05f, maxTime);
            var speed = Mathf.Max(0.1f, _velocity.magnitude);
            _trail.time = Mathf.Clamp(_config.TrailLength / speed, minTime, maxTime);
        }

        private void UpdateRotation()
        {
            if (_velocity.sqrMagnitude < 0.0001f)
                return;

            transform.rotation = Quaternion.LookRotation(_velocity, Vector3.up) * Quaternion.Euler(_config.FacingOffsetEuler);
        }

        private void SetupGrab()
        {
            _grabReady = true;

            var body = GetComponent<Rigidbody>();

            if (body == null)
            {
                body = gameObject.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                body.interpolation = RigidbodyInterpolation.None;
                body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            }

            _grabCollider = GetComponent<SphereCollider>();

            if (_grabCollider == null)
                _grabCollider = gameObject.AddComponent<SphereCollider>();

            var scale = Mathf.Max(0.0001f, transform.lossyScale.x);
            _grabCollider.radius = Mathf.Max(0.1f, _config.GrabRadius / scale);

            var grab = gameObject.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.throwOnDetach = false;
            grab.addDefaultGrabTransformers = false;
            grab.selectEntered.AddListener(OnGrabbed);

            IgnorePlayerCollisions();
        }

        private void OnGrabbed(SelectEnterEventArgs args)
        {
            _flock?.Remove(this);
            Destroy(gameObject);
        }

        private void IgnorePlayerCollisions()
        {
            var mine = _grabCollider;

            if (mine == null)
                return;

            var body = _player != null ? _player.GetComponentInParent<Rigidbody>() : null;

            if (body == null)
                return;

            var colliders = body.GetComponentsInChildren<Collider>(true);

            for (var i = 0; i < colliders.Length; i++)
            {
                var other = colliders[i];

                if (other != null && other != mine)
                    Physics.IgnoreCollision(mine, other);
            }
        }

        private void ApplyImpact()
        {
            var impactPosition = TargetPosition();
            _impactAudio?.PlayObstacleImpact(impactPosition, _velocity.magnitude);

            var body = _player.GetComponentInParent<Rigidbody>();

            if (body == null)
                return;

            var direction = _velocity.sqrMagnitude > 0.0001f ? _velocity.normalized : transform.forward;
            var localDirection = body.transform.InverseTransformDirection(direction);
            var side = localDirection.x;
            var forward = localDirection.z;
            var top = Mathf.Max(0f, -localDirection.y);

            _canoe?.Attitude.Destabilize(body, _config.DestabilizeDuration, _config.DestabilizeLevelScale);

            var pitch = forward * _config.SidePitchImpulse + Mathf.Abs(side) * _config.SidePitchImpulse * 0.5f + top * _config.TopPitchImpulse;
            var roll = -side * _config.SideRollImpulse;
            var randomSpin = new Vector3(
                UnityEngine.Random.Range(-1f, 1f),
                UnityEngine.Random.Range(-1f, 1f),
                UnityEngine.Random.Range(-1f, 1f)) * _config.RandomSpinImpulse;
            var impactScale = Mathf.Max(0f, _config.ImpactForceMultiplier);
            var angular = (new Vector3(pitch, -side * _config.YawSpinImpulse, roll) + randomSpin) * impactScale;
            var impulse = direction * _config.LinearImpulse + Vector3.down * (top * _config.TopDownImpulse);

            if (_canoe != null && _config.MaxImpactSpinDegrees > 0f)
                angular = Vector3.ClampMagnitude(angular, _canoe.Attitude.MaxImpactSpinRate(_config.MaxImpactSpinDegrees));

            var currentSpeed = body.linearVelocity.magnitude;
            body.angularVelocity += body.transform.TransformDirection(angular);
            body.linearVelocity = Vector3.ClampMagnitude(
                body.linearVelocity + impulse * impactScale,
                Mathf.Max(currentSpeed, _config.MaxImpactSpeed));
        }

        private Vector3 TargetPosition()
        {
            if (_player == null)
                return transform.position + transform.forward * 100f;

            return _player.Head != null ? _player.Head.position : _player.transform.position;
        }

        private Vector3 FlatForward()
        {
            var source = _playerBody != null
                ? _playerBody.transform.forward
                : (_player != null ? _player.transform.forward : transform.forward);
            var flat = new Vector3(source.x, 0f, source.z);
            return flat.sqrMagnitude > 0.0001f ? flat.normalized : Vector3.forward;
        }

        private bool IsInAttackArc(Vector3 position, Vector3 target, Vector3 forward)
        {
            var offset = position - target;
            offset.y = 0f;

            if (offset.sqrMagnitude < 0.0001f)
                return true;

            var arc = Mathf.Clamp(_config.AttackArcDegrees, 0f, 180f) * Mathf.Deg2Rad;
            return Vector3.Dot(offset.normalized, forward) >= Mathf.Cos(arc);
        }

        private static bool SegmentHitsSphere(Vector3 from, Vector3 to, Vector3 center, float radius)
        {
            var segment = to - from;
            var lengthSquared = segment.sqrMagnitude;

            if (lengthSquared < 0.0000001f)
                return (to - center).sqrMagnitude <= radius * radius;

            var t = Mathf.Clamp01(Vector3.Dot(center - from, segment) / lengthSquared);
            var closest = from + segment * t;
            return (closest - center).sqrMagnitude <= radius * radius;
        }
    }
}
