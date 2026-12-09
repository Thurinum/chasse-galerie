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
        private bool _launched;
        private bool _crowPlayed;
        private bool _whooshPlayed;
        private bool _grabReady;
        private bool _braking;
        private float _lastDistance = -1f;
        private float _currentSpeed;
        private float _brakeUntil;
        private float _attackSide = 1f;
        private float _clearanceOffset;
        private float _lateralOffset;
        private float _stateLead;
        private float _brakeAltitude;
        private Vector3 _brakeDirection = Vector3.forward;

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
            _launched = false;
            _hasTargetSample = false;
            _crowPlayed = false;
            _whooshPlayed = false;
            _grabReady = false;
            _braking = false;
            _brakeUntil = 0f;
            _lastDistance = -1f;
            _targetVelocity = Vector3.zero;
            _playerBody = null;
            _currentSpeed = 0f;
            _attackSide = 1f;
            _clearanceOffset = 0f;
            _lateralOffset = 0f;
            _stateLead = 0f;
            _brakeAltitude = 0f;
            _brakeDirection = Vector3.forward;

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

            var target = TargetPosition();
            var jitter = Mathf.Max(0f, _config.StateLeadJitter);
            _stateLead = Mathf.Max(0f, _config.StateLeadDistance + Random.Range(-jitter, jitter));
            _braking = !IsBehind(transform.position, target);

            if (_braking)
                BeginBrake(target);

            if (flock != null && !flock.Birds.Contains(this))
                flock.Birds.Add(this);
        }

        public void Launch(Vector3 initialVelocity)
        {
            _velocity = initialVelocity;
            _launched = true;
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

            if (!_hasTargetSample)
            {
                _previousTargetPosition = target;
                _hasTargetSample = true;
            }

            _targetVelocity = (target - _previousTargetPosition) / dt;
            _previousTargetPosition = target;

            if (_playerBody == null)
                _playerBody = _player.GetComponentInParent<Rigidbody>();

            if (!_launched)
            {
                var direction = target - transform.position;

                if (direction.sqrMagnitude < 0.0001f)
                    direction = transform.forward;

                _velocity = direction.normalized * _config.Speed;
                _launched = true;
            }

            if (!_crowPlayed)
            {
                _crowPlayed = true;
                _impactAudio?.PlayBirdCrow(transform.position);
            }

            var position = transform.position;
            var distance = (target - position).magnitude;

            if (!_grabReady && distance <= _config.GrabSetupDistance)
                SetupGrab();

            UpdateAttackState(position, target);

            var targetSpeed = ResolveSpeed();
            _currentSpeed = _currentSpeed <= 0f
                ? targetSpeed
                : Mathf.MoveTowards(_currentSpeed, targetSpeed, _config.MaxAcceleration * dt);

            var acceleration = Steering(position, _velocity, target, _currentSpeed);
            var nextPosition = position + _velocity * dt + acceleration * (0.5f * dt * dt);
            var nextAcceleration = Steering(nextPosition, _velocity + acceleration * dt, target, _currentSpeed);

            _velocity += (acceleration + nextAcceleration) * (0.5f * dt);

            if (_velocity.sqrMagnitude > _currentSpeed * _currentSpeed)
                _velocity = _velocity.normalized * _currentSpeed;

            transform.position = nextPosition;

            if (_velocity.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(_velocity, Vector3.up) * Quaternion.Euler(_config.FacingOffsetEuler);

            UpdateTrailLength();

            if (IsInAttackArc(position, target) &&
                SegmentHitsSphere(position, nextPosition, target, _config.HitRadius))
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

        private void UpdateTrailLength()
        {
            if (_trail == null)
                return;

            var maxTime = Mathf.Max(0.05f, _config.TrailMaxTime);
            var minTime = Mathf.Clamp(_config.TrailMinTime, 0.05f, maxTime);
            var speed = Mathf.Max(0.1f, _velocity.magnitude);
            _trail.time = Mathf.Clamp(_config.TrailLength / speed, minTime, maxTime);
        }

        private void UpdateAttackState(Vector3 position, Vector3 target)
        {
            var ahead = AheadDistance(position, target);

            if (_braking)
            {
                if (Time.time >= _brakeUntil && ahead < -_config.StateTrailDistance)
                    _braking = false;
                return;
            }

            if (ahead <= _stateLead)
                return;

            BeginBrake(target);
        }

        private void BeginBrake(Vector3 target)
        {
            _braking = true;
            _brakeUntil = Time.time + Mathf.Max(0f, _config.BrakeHoldTime);
            _brakeDirection = FlatForward();
            _brakeAltitude = target.y + _attackSide * Mathf.Max(0f, _config.BrakeClearance);
        }

        private float ResolveSpeed()
        {
            var playerSpeed = _playerBody != null ? _playerBody.linearVelocity.magnitude : _targetVelocity.magnitude;

            if (_braking)
                return Mathf.Max(_config.MinBrakeSpeed, playerSpeed * _config.BrakeSpeedMultiplier);

            return Mathf.Max(_config.Speed, playerSpeed * _config.RushSpeedMultiplier + _config.RushSpeedBonus);
        }

        private Vector3 Steering(Vector3 position, Vector3 velocity, Vector3 target, float speed)
        {
            var desired = _braking
                ? BrakeDesired(position, velocity, speed)
                : RushDesired(position, velocity, target, speed);
            var acceleration = (desired - velocity) * _config.SteeringResponsiveness;
            return Vector3.ClampMagnitude(acceleration, _config.MaxAcceleration);
        }

        private Vector3 RushDesired(Vector3 position, Vector3 velocity, Vector3 target, float speed)
        {
            var forward = FlatForward();
            var right = Vector3.Cross(Vector3.up, forward);
            var clearance = Mathf.Max(_config.BrakeClearance, _config.RushClearance + _clearanceOffset);
            var aim = target
                + forward * _config.RushLeadDistance
                + right * _lateralOffset
                + Vector3.up * (_attackSide * clearance);

            var toAim = aim - position;
            var distance = toAim.magnitude;
            var arrive = Mathf.Max(1f, _config.ArriveRadius);
            var arriveSpeed = speed * Mathf.Clamp01(distance / arrive);
            var direction = distance > 0.001f ? toAim / distance : velocity.normalized;
            direction += BoidsDirection(position);

            if (direction.sqrMagnitude < 0.0001f)
                direction = velocity.sqrMagnitude > 0.0001f ? velocity.normalized : forward;

            var playerVelocity = _playerBody != null ? _playerBody.linearVelocity : _targetVelocity;
            var desired = playerVelocity + direction.normalized * arriveSpeed;

            if (desired.sqrMagnitude > speed * speed)
                desired = desired.normalized * speed;

            return desired;
        }

        private Vector3 BrakeDesired(Vector3 position, Vector3 velocity, float speed)
        {
            var lookAhead = Mathf.Max(1f, _config.BrakeLeadDistance);
            var aim = new Vector3(
                position.x + _brakeDirection.x * lookAhead,
                _brakeAltitude,
                position.z + _brakeDirection.z * lookAhead);

            var direction = aim - position;
            direction += BoidsDirection(position);

            if (direction.sqrMagnitude < 0.0001f)
                direction = velocity.sqrMagnitude > 0.0001f ? velocity.normalized : _brakeDirection;

            return direction.normalized * speed;
        }

        private Vector3 BoidsDirection(Vector3 position)
        {
            if (_flock == null || _flock.Birds.Count <= 1)
                return Vector3.zero;

            var neighborRadiusSquared = _config.NeighborRadius * _config.NeighborRadius;
            var separationRadiusSquared = _config.SeparationDistance * _config.SeparationDistance;
            var separation = Vector3.zero;
            var alignment = Vector3.zero;
            var cohesion = Vector3.zero;
            var count = 0;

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
                    separation += offset / Mathf.Sqrt(squaredDistance);

                alignment += other.Velocity;
                cohesion += other.transform.position;
                count++;
            }

            if (count == 0)
                return Vector3.zero;

            var direction = Vector3.zero;

            if (separation.sqrMagnitude > 0.000001f)
                direction += separation.normalized * _config.SeparationWeight;

            var averageVelocity = alignment / count;

            if (averageVelocity.sqrMagnitude > 0.000001f)
                direction += averageVelocity.normalized * _config.AlignmentWeight;

            var cohesionDirection = cohesion / count - position;

            if (cohesionDirection.sqrMagnitude > 0.000001f)
                direction += cohesionDirection.normalized * _config.CohesionWeight;

            return direction;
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
            var angular = new Vector3(pitch, -side * _config.YawSpinImpulse, roll) + randomSpin;
            var impulse = direction * _config.LinearImpulse + Vector3.down * (top * _config.TopDownImpulse);
            var impactScale = Mathf.Max(0f, _config.ImpactForceMultiplier);

            var currentSpeed = body.linearVelocity.magnitude;
            body.angularVelocity += body.transform.TransformDirection(angular) * impactScale;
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

        private bool IsBehind(Vector3 position, Vector3 target)
        {
            return AheadDistance(position, target) < 0f;
        }

        private float AheadDistance(Vector3 position, Vector3 target)
        {
            var offset = position - target;
            offset.y = 0f;
            return Vector3.Dot(offset, FlatForward());
        }

        private bool IsInAttackArc(Vector3 position, Vector3 target)
        {
            var offset = position - target;
            offset.y = 0f;

            if (offset.sqrMagnitude < 0.0001f)
                return true;

            var arc = Mathf.Clamp(_config.AttackArcDegrees, 0f, 180f) * Mathf.Deg2Rad;
            return Vector3.Dot(offset.normalized, FlatForward()) >= Mathf.Cos(arc);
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
