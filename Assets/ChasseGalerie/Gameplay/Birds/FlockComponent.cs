using UnityEngine;
using UnityEngine.Rendering;

namespace ChasseGalerie.Gameplay
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Chasse Galerie/Gameplay/Flock")]
    public sealed class FlockComponent : MonoBehaviour
    {
        private const float MaximumStep = 0.05f;
        private const float GoldenAngle = 2.399963f;

        private struct Bird
        {
            public Transform Transform;
            public Animator Animator;
            public SkinnedMeshRenderer Renderer;
            public Vector3 Position;
            public Vector3 Velocity;
            public Vector3 PreviousDirection;
            public float Phase;
        }

        private FlockConfig _config;
        private FlockPath _path;
        private Rigidbody _canoe;
        private Bird[] _birds;
        private float _distance;
        private float _speed;
        private float _elapsed;
        private float _renderDistance;
        private float _boundsRadius;
        private float _despawnAt = -1f;
        private bool _dangerous;
        private bool _hasStruck;
        private bool _rendering;
        private bool _animating;
        private Vector3 _anchor;

        public int BirdCount => _birds != null ? _birds.Length : 0;
        public bool IsDangerous => _dangerous;
        public bool HasStruck => _hasStruck;
        public float MissDistance => _path != null ? _path.MissDistance : 0f;
        public float PathLength => _path != null ? _path.Length : 0f;
        public float DistanceTravelled => _distance;
        public Vector3 Anchor => _anchor;

        internal void Initialize(FlockConfig config, FlockPath path, Rigidbody canoe, int birdCount, float renderDistance)
        {
            _config = config;
            _path = path;
            _canoe = canoe;
            _dangerous = path.IsDangerous;
            _speed = path.Speed;
            _renderDistance = Mathf.Max(1f, renderDistance);
            _distance = 0f;
            _elapsed = 0f;
            _anchor = path.A;

            var count = Mathf.Clamp(birdCount, 1, 25);
            _birds = new Bird[count];

            var tangent = path.TangentAtDistance(0f);
            var flat = new Vector3(tangent.x, 0f, tangent.z);
            if (flat.sqrMagnitude < 0.0001f)
                flat = Vector3.forward;
            flat.Normalize();

            var side = Vector3.Cross(Vector3.up, flat);
            side.Normalize();

            var spawnRadius = config.SeparationRadius * Mathf.Sqrt(count) * 0.7f;
            if (_dangerous)
                spawnRadius *= config.DangerousFormationScale;
            var longitudinalSpread = Mathf.Max(1f, spawnRadius * 0.35f);
            var verticalJitter = Mathf.Max(0.25f, config.BirdScale * 0.1f);

            for (var i = 0; i < count; i++)
            {
                var radius = Mathf.Sqrt((i + 0.5f) / count) * spawnRadius;
                var angle = i * GoldenAngle;
                var offset = side * (Mathf.Cos(angle) * radius + Random.Range(-0.3f, 0.3f))
                             + flat * (Mathf.Sin(angle) * radius + Random.Range(-longitudinalSpread, longitudinalSpread))
                             + Vector3.up * Random.Range(-verticalJitter, verticalJitter);
                var position = path.A + offset;
                var rotation = SafeLookRotation(-tangent, Vector3.up);
                var instance = Instantiate(config.BirdPrefab, position, rotation, transform);
                instance.name = "Bird";
                instance.transform.localScale = Vector3.one * (config.BirdScale * Random.Range(0.92f, 1.08f));

                var animator = instance.GetComponentInChildren<Animator>(true);
                var skinnedRenderer = instance.GetComponentInChildren<SkinnedMeshRenderer>(true);

                if (animator != null && animator.runtimeAnimatorController != null)
                {
                    animator.enabled = true;
                    animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                    animator.speed = Random.Range(0.9f, 1.12f);
                    animator.Play(0, 0, Random.value);
                    animator.Update(0f);
                }

                if (skinnedRenderer != null)
                {
                    skinnedRenderer.shadowCastingMode = ShadowCastingMode.Off;
                    skinnedRenderer.receiveShadows = false;
                    skinnedRenderer.skinnedMotionVectors = false;
                    skinnedRenderer.updateWhenOffscreen = false;
                    skinnedRenderer.allowOcclusionWhenDynamic = false;
                }

                _birds[i] = new Bird
                {
                    Transform = instance.transform,
                    Animator = animator,
                    Renderer = skinnedRenderer,
                    Position = position,
                    Velocity = tangent * _speed + Random.insideUnitSphere * 0.75f,
                    PreviousDirection = tangent,
                    Phase = Random.value * Mathf.PI * 2f
                };
            }

            _boundsRadius = Mathf.Max(16f, config.MaxAnchorLag + spawnRadius * 0.5f);
            _rendering = true;
            _animating = true;
            SetVisibility(false, false);
        }

        internal void Tick(float dt, Camera viewCamera, Plane[] frustumPlanes)
        {
            if (_config == null || _path == null || _birds == null)
                return;

            dt = Mathf.Min(dt, MaximumStep);
            if (dt <= 0f)
                return;

            _elapsed += dt;
            _distance = Mathf.Min(_path.Length, _distance + _speed * dt);
            _anchor = _path.SampleAtDistance(_distance);
            var tangent = _path.TangentAtDistance(_distance);

            var playerPosition = _canoe != null ? _canoe.position : _anchor;
            var playerDistance = Vector3.Distance(_anchor, playerPosition);
            var graceRadius = Mathf.Max(1f, _config.GraceRadius);
            var graceFade = Mathf.Max(1f, _config.GraceFade);
            var grace = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(graceRadius, graceRadius + graceFade, playerDistance));

            var formation = Mathf.Lerp(1f, _config.GraceFormationScale, grace);
            if (_dangerous)
                formation = Mathf.Min(formation, _config.DangerousFormationScale);

            Simulate(dt, tangent, grace, formation);
            ApplyTransforms(dt, grace);
            CheckImpact(tangent, playerPosition);
            UpdateVisibility(viewCamera, frustumPlanes);
            UpdateLifetime();
        }

        private void Simulate(float dt, Vector3 tangent, float grace, float formation)
        {
            var separationRadius = Mathf.Max(0.4f, _config.SeparationRadius * formation);
            var neighborRadius = Mathf.Max(separationRadius, _config.NeighborRadius * formation);
            var separationRadiusSquared = separationRadius * separationRadius;
            var neighborRadiusSquared = neighborRadius * neighborRadius;
            var maximumSpeed = Mathf.Max(_config.MaxSpeed, _config.MinSpeed);
            var maximumAcceleration = Mathf.Max(0.1f, _config.MaxAcceleration);
            var minimumSpeed = Mathf.Max(0.1f, _config.MinSpeed);
            var anchorLag = Mathf.Max(1f, _config.MaxAnchorLag);
            var jitter = _config.Jitter * (1f - grace);

            for (var i = 0; i < _birds.Length; i++)
            {
                ref var bird = ref _birds[i];
                var separation = Vector3.zero;
                var alignment = Vector3.zero;
                var cohesion = Vector3.zero;
                var neighbors = 0;

                for (var j = 0; j < _birds.Length; j++)
                {
                    if (i == j)
                        continue;

                    var neighbor = _birds[j];
                    var delta = bird.Position - neighbor.Position;
                    var squaredDistance = delta.sqrMagnitude;

                    if (squaredDistance > neighborRadiusSquared)
                        continue;

                    if (squaredDistance < separationRadiusSquared && squaredDistance > 0.0001f)
                    {
                        var distance = Mathf.Sqrt(squaredDistance);
                        separation += delta * ((1f - distance / separationRadius) / squaredDistance);
                    }

                    alignment += neighbor.Velocity;
                    cohesion += neighbor.Position;
                    neighbors++;
                }

                if (neighbors > 0)
                {
                    alignment = alignment / neighbors - bird.Velocity;
                    cohesion = cohesion / neighbors - bird.Position;
                }

                var toAnchor = _anchor - bird.Position;
                var desiredVelocity = tangent * _speed + Vector3.ClampMagnitude(toAnchor * 1.6f, maximumSpeed);
                var seek = Vector3.ClampMagnitude(desiredVelocity - bird.Velocity, maximumSpeed);

                var wobble = Vector3.zero;
                if (jitter > 0f)
                {
                    wobble = new Vector3(
                        Mathf.Sin(_elapsed * 1.7f + bird.Phase),
                        Mathf.Sin(_elapsed * 1.3f + bird.Phase * 1.7f),
                        Mathf.Sin(_elapsed * 2.1f + bird.Phase * 2.3f)) * jitter;
                }

                var acceleration = seek * _config.SeekWeight
                                   + separation * _config.SeparationWeight
                                   + alignment * _config.AlignmentWeight
                                   + cohesion * _config.CohesionWeight
                                   + wobble;

                bird.Velocity += Vector3.ClampMagnitude(acceleration, maximumAcceleration) * dt;

                var speed = bird.Velocity.magnitude;
                if (speed > maximumSpeed)
                    bird.Velocity *= maximumSpeed / speed;
                else if (speed < minimumSpeed && speed > 0.0001f)
                    bird.Velocity *= minimumSpeed / speed;

                bird.Position += bird.Velocity * dt;

                var lag = bird.Position - _anchor;
                var lagDistance = lag.magnitude;
                if (lagDistance <= anchorLag)
                    continue;

                var direction = lag / lagDistance;
                bird.Position = _anchor + direction * anchorLag;
                var outwardSpeed = Vector3.Dot(bird.Velocity, direction);
                if (outwardSpeed > 0f)
                    bird.Velocity -= direction * outwardSpeed;
            }
        }

        private void ApplyTransforms(float dt, float grace)
        {
            var rotationBlend = 1f - Mathf.Exp(-_config.RotationSmoothing * dt);

            for (var i = 0; i < _birds.Length; i++)
            {
                ref var bird = ref _birds[i];
                var direction = bird.Velocity;
                if (direction.sqrMagnitude < 0.0001f)
                    direction = _path.TangentAtDistance(_distance);
                direction.Normalize();

                var turn = Vector3.SignedAngle(bird.PreviousDirection, direction, Vector3.up);
                var bank = -turn / Mathf.Max(dt, 0.0001f) * _config.BankPerTurnRate;
                bank = Mathf.Clamp(bank, -_config.MaxBank, _config.MaxBank);
                bank += Mathf.Sin(_elapsed * 3.4f + bird.Phase) * _config.BankWobble * (1f - grace);

                var heading = SafeLookRotation(-direction, Vector3.up);
                var target = Quaternion.AngleAxis(bank, direction) * heading;
                var rotation = Quaternion.Slerp(bird.Transform.rotation, target, rotationBlend);
                bird.Transform.SetPositionAndRotation(bird.Position, rotation);
                bird.PreviousDirection = direction;
            }
        }

        private void CheckImpact(Vector3 tangent, Vector3 playerPosition)
        {
            if (_hasStruck || _canoe == null)
                return;

            var hitRadius = Mathf.Max(0f, _config.HitRadius);
            var searchRadius = hitRadius + _boundsRadius;
            if ((_anchor - playerPosition).sqrMagnitude > searchRadius * searchRadius)
                return;

            var hitRadiusSquared = hitRadius * hitRadius;
            for (var i = 0; i < _birds.Length; i++)
            {
                var bird = _birds[i];
                if ((bird.Position - playerPosition).sqrMagnitude > hitRadiusSquared)
                    continue;

                ApplyStrike(bird.Position, tangent);
                return;
            }
        }

        private void ApplyStrike(Vector3 birdPosition, Vector3 tangent)
        {
            if (_canoe == null || _canoe.isKinematic)
                return;

            _hasStruck = true;

            var canoe = _canoe.transform;
            var forward = canoe.forward;
            var right = canoe.right;
            var up = canoe.up;
            var local = canoe.InverseTransformPoint(birdPosition);
            var sizeScale = Mathf.Lerp(1f, 1f + _config.ImpactSizeBonus, Mathf.InverseLerp(1f, 25f, _birds.Length));

            var rollSign = local.x >= 0f ? -1f : 1f;
            var pitchSign = local.y >= 0f ? 1f : -1f;
            var yawSign = local.x >= 0f ? -1f : 1f;

            _canoe.AddTorque(forward * (_config.ImpactRoll * sizeScale * rollSign), ForceMode.VelocityChange);
            _canoe.AddTorque(right * (_config.ImpactPitch * sizeScale * pitchSign), ForceMode.VelocityChange);
            _canoe.AddTorque(up * (_config.ImpactYaw * sizeScale * yawSign), ForceMode.VelocityChange);
            _canoe.AddForce(tangent * (_config.ImpactSpeed * sizeScale), ForceMode.VelocityChange);
        }

        private void UpdateVisibility(Camera viewCamera, Plane[] frustumPlanes)
        {
            var render = true;
            var animate = true;

            if (viewCamera != null)
            {
                var offset = viewCamera.transform.position - _anchor;
                var squaredDistance = offset.sqrMagnitude;
                render = squaredDistance <= _renderDistance * _renderDistance;

                if (render && frustumPlanes != null)
                {
                    var bounds = new Bounds(_anchor, Vector3.one * (_boundsRadius * 2f));
                    render = GeometryUtility.TestPlanesAABB(frustumPlanes, bounds);
                }

                var animationDistance = Mathf.Max(0f, _config.AnimationDistance);
                animate = render && squaredDistance <= animationDistance * animationDistance;
            }

            SetVisibility(render, animate);
        }

        private void SetVisibility(bool render, bool animate)
        {
            if (render != _rendering)
            {
                _rendering = render;
                for (var i = 0; i < _birds.Length; i++)
                {
                    var skinnedRenderer = _birds[i].Renderer;
                    if (skinnedRenderer != null)
                        skinnedRenderer.enabled = render;
                }
            }

            if (animate == _animating)
                return;

            _animating = animate;
            for (var i = 0; i < _birds.Length; i++)
            {
                var animator = _birds[i].Animator;
                if (animator != null)
                    animator.enabled = animate;
            }
        }

        private void UpdateLifetime()
        {
            if (_distance < _path.Length)
                return;

            if (_despawnAt < 0f)
                _despawnAt = Time.time + Mathf.Max(0f, _config.DespawnDelay);
            else if (Time.time >= _despawnAt)
                Destroy(gameObject);
        }

        private static Quaternion SafeLookRotation(Vector3 direction, Vector3 up)
        {
            if (direction.sqrMagnitude < 0.0001f)
                return Quaternion.identity;

            direction.Normalize();
            if (Mathf.Abs(Vector3.Dot(direction, up)) > 0.99f)
                up = Vector3.forward;

            return Quaternion.LookRotation(direction, up);
        }

        private void OnDrawGizmosSelected()
        {
            if (_path == null)
                return;

            Gizmos.color = new Color(0.2f, 0.85f, 1f, 0.8f);
            Gizmos.DrawLine(_path.A, _path.C);
            Gizmos.DrawWireSphere(_path.A, 3f);
            Gizmos.DrawWireSphere(_path.B, 2f);
            Gizmos.DrawWireSphere(_path.C, 3f);

            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.9f);
            var samples = 64;
            var previous = _path.A;
            for (var i = 1; i <= samples; i++)
            {
                var current = _path.SampleAtDistance(_path.Length * i / samples);
                Gizmos.DrawLine(previous, current);
                previous = current;
            }

            if (_birds == null)
                return;

            Gizmos.color = new Color(1f, 0.4f, 0.15f, 0.9f);
            for (var i = 0; i < _birds.Length; i++)
                Gizmos.DrawWireSphere(_birds[i].Position, 0.8f);
        }
    }
}
