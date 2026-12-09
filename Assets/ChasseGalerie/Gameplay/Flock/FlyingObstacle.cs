using UnityEngine;
using Zenject;

namespace ChasseGalerie.Gameplay.Flock
{
    [RequireComponent(typeof(Animator))]
    public sealed class FlyingObstacle : MonoBehaviour
    {
        [Inject] private PlayerCharacter _player;

        [Header("Flight")]
        [SerializeField, Min(0f)] private float _speed = 22f;
        [SerializeField, Min(0f)] private float _maxAcceleration = 120f;
        [SerializeField, Min(0.01f)] private float _steeringResponsiveness = 8f;
        [SerializeField, Min(0f)] private float _lifetime = 15f;
        [SerializeField, Min(0f)] private float _hitRadius = 1.5f;
        [SerializeField] private Vector3 _facingOffsetEuler;

        [Header("Impact")]
        [SerializeField, Min(0f)] private float _sideRollImpulse = 2.4f;
        [SerializeField, Min(0f)] private float _sidePitchImpulse = 1.2f;
        [SerializeField, Min(0f)] private float _topPitchImpulse = 1.8f;
        [SerializeField, Min(0f)] private float _linearImpulse = 6f;
        [SerializeField, Min(0f)] private float _topDownImpulse = 3f;

        private Animator _animator;
        private Vector3 _velocity;
        private Vector3 _previousTargetPosition;
        private Vector3 _targetVelocity;
        private bool _hasTargetSample;
        private bool _launched;
        private float _age;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
        }

        private void OnEnable()
        {
            _age = 0f;
            _launched = false;
            _hasTargetSample = false;
            _targetVelocity = Vector3.zero;

            if (_animator != null)
                _animator.Play("Fly", 0, 0f);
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

            _age += dt;

            if (_age >= _lifetime)
            {
                Destroy(gameObject);
                return;
            }

            var target = _player.Head != null ? _player.Head.position : _player.transform.position;

            if (!_hasTargetSample)
            {
                _previousTargetPosition = target;
                _hasTargetSample = true;
            }

            _targetVelocity = (target - _previousTargetPosition) / dt;
            _previousTargetPosition = target;

            if (!_launched)
            {
                var direction = target + _targetVelocity * 0.25f - transform.position;

                if (direction.sqrMagnitude < 0.0001f)
                    direction = transform.forward;

                _velocity = direction.normalized * _speed;
                _launched = true;
            }

            var position = transform.position;
            var acceleration = Steering(position, _velocity, target, _targetVelocity);
            var nextPosition = position + _velocity * dt + acceleration * (0.5f * dt * dt);
            var nextAcceleration = Steering(nextPosition, _velocity + acceleration * dt, target, _targetVelocity);

            _velocity += (acceleration + nextAcceleration) * (0.5f * dt);

            if (_velocity.sqrMagnitude > _speed * _speed)
                _velocity = _velocity.normalized * _speed;

            transform.position = nextPosition;

            if (_velocity.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(_velocity, Vector3.up) * Quaternion.Euler(_facingOffsetEuler);

            if ((nextPosition - target).sqrMagnitude <= _hitRadius * _hitRadius)
            {
                ApplyImpact();
                Destroy(gameObject);
            }
        }

        private void ApplyImpact()
        {
            var body = _player.GetComponentInParent<Rigidbody>();

            if (body == null)
                return;

            var direction = _velocity.sqrMagnitude > 0.0001f ? _velocity.normalized : transform.forward;
            var localDirection = body.transform.InverseTransformDirection(direction);
            var side = localDirection.x;
            var forward = localDirection.z;
            var top = Mathf.Max(0f, -localDirection.y);

            var pitch = forward * _sidePitchImpulse + Mathf.Abs(side) * _sidePitchImpulse * 0.5f + top * _topPitchImpulse;
            var roll = -side * _sideRollImpulse;
            var angular = new Vector3(pitch, 0f, roll);
            var impulse = direction * _linearImpulse + Vector3.down * (top * _topDownImpulse);

            body.angularVelocity += body.transform.TransformDirection(angular);
            body.linearVelocity += impulse;
        }

        private Vector3 Steering(Vector3 position, Vector3 velocity, Vector3 target, Vector3 targetVelocity)
        {
            var aim = AimPoint(position, velocity, target, targetVelocity);
            var desired = (aim - position).normalized * _speed;
            var acceleration = (desired - velocity) * _steeringResponsiveness;

            return Vector3.ClampMagnitude(acceleration, _maxAcceleration);
        }

        private Vector3 AimPoint(Vector3 position, Vector3 velocity, Vector3 target, Vector3 targetVelocity)
        {
            var relativePosition = target - position;
            var relativeVelocity = targetVelocity - velocity;
            var a = Vector3.Dot(relativeVelocity, relativeVelocity) - _speed * _speed;
            var b = 2f * Vector3.Dot(relativePosition, relativeVelocity);
            var c = Vector3.Dot(relativePosition, relativePosition);
            var time = PositiveIntercept(a, b, c);

            if (time <= 0f)
                time = Mathf.Sqrt(c) / Mathf.Max(_speed, 0.01f);

            return target + targetVelocity * time;
        }

        private static float PositiveIntercept(float a, float b, float c)
        {
            if (Mathf.Abs(a) < 0.0001f)
            {
                if (Mathf.Abs(b) < 0.0001f)
                    return -1f;

                float linear = -c / b;

                return linear > 0f ? linear : -1f;
            }

            float discriminant = b * b - 4f * a * c;

            if (discriminant < 0f)
                return -1f;

            float root = Mathf.Sqrt(discriminant);
            float first = (-b - root) / (2f * a);
            float second = (-b + root) / (2f * a);
            bool firstPositive = first > 0f;
            bool secondPositive = second > 0f;

            if (firstPositive && secondPositive)
                return Mathf.Min(first, second);

            if (firstPositive)
                return first;

            if (secondPositive)
                return second;

            return -1f;
        }
    }
}
