using ChasseGalerie.Gameplay.Audio;
using UnityEngine;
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

        private Animator _animator;
        private AudioSource _crowSource;
        private Vector3 _velocity;
        private Vector3 _previousTargetPosition;
        private Vector3 _targetVelocity;
        private bool _hasTargetSample;
        private bool _launched;
        private bool _crowPlayed;
        private bool _whooshPlayed;
        private float _lastDistance = -1f;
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
            _crowPlayed = false;
            _whooshPlayed = false;
            _lastDistance = -1f;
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

            if (_age >= _config.Lifetime)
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

                _velocity = direction.normalized * _config.Speed;
                _launched = true;
            }

            if (!_crowPlayed)
                PlayCrow();

            var position = transform.position;
            var acceleration = Steering(position, _velocity, target, _targetVelocity);
            var nextPosition = position + _velocity * dt + acceleration * (0.5f * dt * dt);
            var nextAcceleration = Steering(nextPosition, _velocity + acceleration * dt, target, _targetVelocity);

            _velocity += (acceleration + nextAcceleration) * (0.5f * dt);

            if (_velocity.sqrMagnitude > _config.Speed * _config.Speed)
                _velocity = _velocity.normalized * _config.Speed;

            transform.position = nextPosition;

            if (_velocity.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(_velocity, Vector3.up) * Quaternion.Euler(_config.FacingOffsetEuler);

            var distance = (nextPosition - target).magnitude;

            if (distance * distance <= _config.HitRadius * _config.HitRadius)
            {
                ApplyImpact();
                Destroy(gameObject);
                return;
            }

            if (!_whooshPlayed && _audioConfig != null && _lastDistance >= 0f &&
                _lastDistance <= _audioConfig.WhooshAudibleDistance && distance > _lastDistance)
            {
                _whooshPlayed = true;
                PlayWhoosh(transform.position, _lastDistance, _velocity.magnitude);
            }

            _lastDistance = distance;
        }

        private void ApplyImpact()
        {
            var impactPosition = _player.Head != null ? _player.Head.position : _player.transform.position;
            _impactAudio?.PlayObstacleImpact(impactPosition, _velocity.magnitude);

            var body = _player.GetComponentInParent<Rigidbody>();

            if (body == null)
                return;

            var direction = _velocity.sqrMagnitude > 0.0001f ? _velocity.normalized : transform.forward;
            var localDirection = body.transform.InverseTransformDirection(direction);
            var side = localDirection.x;
            var forward = localDirection.z;
            var top = Mathf.Max(0f, -localDirection.y);

            var pitch = forward * _config.SidePitchImpulse + Mathf.Abs(side) * _config.SidePitchImpulse * 0.5f + top * _config.TopPitchImpulse;
            var roll = -side * _config.SideRollImpulse;
            var angular = new Vector3(pitch, 0f, roll);
            var impulse = direction * _config.LinearImpulse + Vector3.down * (top * _config.TopDownImpulse);

            body.angularVelocity += body.transform.TransformDirection(angular);
            body.linearVelocity += impulse;
        }

        private void PlayCrow()
        {
            _crowPlayed = true;

            if (_audioConfig == null)
                return;

            if (_crowSource == null)
                _crowSource = CreateCrowSource();

            if (_crowSource == null)
                return;

            var clip = _audioConfig.CrowClip;

            if (clip == null)
                return;

            var pitchJitter = Mathf.Clamp(_audioConfig.CrowPitchJitter, 0f, 0.5f);

            _crowSource.clip = clip;
            _crowSource.pitch = 1f + UnityEngine.Random.Range(-pitchJitter, pitchJitter);
            _crowSource.volume = Mathf.Clamp01(_audioConfig.CrowVolume) * UnityEngine.Random.Range(0.9f, 1f);
            _crowSource.Play();
        }

        private AudioSource CreateCrowSource()
        {
            if (_audioConfig.CrowClip == null)
                return null;

            var host = new GameObject("Crow Voice");
            host.transform.SetParent(transform, false);

            var source = host.AddComponent<AudioSource>();
            ConfigureSpatial(source, 12f, _audioConfig.CrowAudibleDistance);
            return source;
        }

        private void PlayWhoosh(Vector3 position, float missDistance, float speed)
        {
            var clip = SelectWhooshClip(speed);

            if (clip == null)
                return;

            var strength = WhooshStrength(missDistance);

            if (strength <= 0f)
                return;

            var host = new GameObject("Bird Whoosh");
            host.transform.position = position;

            var source = host.AddComponent<AudioSource>();
            ConfigureSpatial(source, _audioConfig.WhooshMinMissDistance, _audioConfig.WhooshAudibleDistance);

            source.clip = clip;
            source.pitch = UnityEngine.Random.Range(_audioConfig.WhooshPitchMin, _audioConfig.WhooshPitchMax);
            source.volume = Mathf.Clamp01(_audioConfig.WhooshVolume * strength);
            source.Play();

            Destroy(host, clip.length / Mathf.Max(0.01f, source.pitch) + 0.1f);
        }

        private float WhooshStrength(float missDistance)
        {
            var min = Mathf.Max(0f, _audioConfig.WhooshMinMissDistance);
            var mid = Mathf.Max(min, _audioConfig.WhooshMidMissDistance);
            var max = Mathf.Max(mid, _audioConfig.WhooshMaxMissDistance);

            if (missDistance <= min)
                return 1f;

            if (missDistance <= mid)
                return Mathf.Lerp(1f, 0.65f, Mathf.InverseLerp(min, mid, missDistance));

            if (missDistance <= max)
                return Mathf.Lerp(0.65f, 0f, Mathf.InverseLerp(mid, max, missDistance));

            return 0f;
        }

        private AudioClip SelectWhooshClip(float speed)
        {
            var minSpeed = Mathf.Max(0.01f, _audioConfig.WhooshSpeedMin);
            var maxSpeed = Mathf.Max(minSpeed, _audioConfig.WhooshSpeedMax);
            var t = Mathf.InverseLerp(minSpeed, maxSpeed, speed);

            if (t < 0.34f && _audioConfig.WhooshLowerClip != null)
                return _audioConfig.WhooshLowerClip;

            if (t < 0.67f && _audioConfig.WhooshLowClip != null)
                return _audioConfig.WhooshLowClip;

            if (_audioConfig.WhooshHighClip != null)
                return _audioConfig.WhooshHighClip;

            return _audioConfig.WhooshLowClip != null ? _audioConfig.WhooshLowClip : _audioConfig.WhooshLowerClip;
        }

        private static void ConfigureSpatial(AudioSource source, float minDistance, float maxDistance)
        {
            source.playOnAwake = false;
            source.loop = false;
            source.spatialize = true;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = Mathf.Max(0.1f, minDistance);
            source.maxDistance = Mathf.Max(source.minDistance, maxDistance);
            source.priority = 60;
            source.volume = 0f;
        }

        private Vector3 Steering(Vector3 position, Vector3 velocity, Vector3 target, Vector3 targetVelocity)
        {
            var aim = AimPoint(position, velocity, target, targetVelocity);
            var desired = (aim - position).normalized * _config.Speed;
            var acceleration = (desired - velocity) * _config.SteeringResponsiveness;

            return Vector3.ClampMagnitude(acceleration, _config.MaxAcceleration);
        }

        private Vector3 AimPoint(Vector3 position, Vector3 velocity, Vector3 target, Vector3 targetVelocity)
        {
            var relativePosition = target - position;
            var relativeVelocity = targetVelocity - velocity;
            var a = Vector3.Dot(relativeVelocity, relativeVelocity) - _config.Speed * _config.Speed;
            var b = 2f * Vector3.Dot(relativePosition, relativeVelocity);
            var c = Vector3.Dot(relativePosition, relativePosition);
            var time = PositiveIntercept(a, b, c);

            if (time <= 0f)
                time = Mathf.Sqrt(c) / Mathf.Max(_config.Speed, 0.01f);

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
