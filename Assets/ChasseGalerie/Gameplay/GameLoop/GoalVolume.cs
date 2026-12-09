using ChasseGalerie.ProceduralTerrain;
using UnityEngine;

namespace ChasseGalerie.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class GoalVolume : MonoBehaviour
    {
        [SerializeField] private Rigidbody canoeBody;
        [SerializeField] private ProceduralTerrainWorld terrain;

        private CapsuleCollider _volume;
        private DestinationConfig _config;
        private GameLoopService _loop;
        private CanoeDriver _driver;
        private CanoeTerrainCollision _terrainCollision;
        private CanoeObstacleCollision _obstacleCollision;
        private bool _approaching;

        public bool Reached { get; private set; }

        public event System.Action Landed;

        public void Configure(Rigidbody body, ProceduralTerrainWorld terrainWorld, DestinationConfig config, GameLoopService loop)
        {
            canoeBody = body;
            terrain = terrainWorld;
            _config = config;
            _loop = loop;

            if (canoeBody != null)
            {
                _driver = canoeBody.GetComponent<CanoeDriver>();
                _terrainCollision = canoeBody.GetComponent<CanoeTerrainCollision>();
                _obstacleCollision = canoeBody.GetComponent<CanoeObstacleCollision>();
            }

            ConfigureShape();
        }

        private void Awake()
        {
            ConfigureShape();
        }

        private void ConfigureShape()
        {
            if (_volume == null)
                _volume = GetComponent<CapsuleCollider>();

            if (_volume == null)
                _volume = gameObject.AddComponent<CapsuleCollider>();

            var radius = _config != null ? Mathf.Max(1f, _config.ArrivalRadius) : 40f;
            var height = _config != null ? Mathf.Max(radius * 2f, radius * 2f + _config.ArrivalMaxHeight) : radius * 2f;

            _volume.direction = 1;
            _volume.radius = radius;
            _volume.height = height;
            _volume.center = new Vector3(0f, height * 0.5f, 0f);
            _volume.isTrigger = true;
        }

        private void FixedUpdate()
        {
            if (Reached || canoeBody == null)
                return;

            if (_config == null)
                return;

            var position = canoeBody.position;

            if (!_approaching)
            {
                if (!Contains(position))
                    return;

                BeginApproach();
            }

            TickApproach();
        }

        private void BeginApproach()
        {
            _approaching = true;

            if (_driver != null)
                _driver.enabled = false;

            if (_terrainCollision != null)
                _terrainCollision.enabled = false;

            if (_obstacleCollision != null)
                _obstacleCollision.enabled = false;

            canoeBody.useGravity = false;
            canoeBody.linearDamping = 0f;
            canoeBody.angularDamping = 0f;
        }

        private void TickApproach()
        {
            var deltaTime = Time.fixedDeltaTime;
            var position = canoeBody.position;

            var offset = new Vector3(position.x - transform.position.x, 0f, position.z - transform.position.z);

            if (offset.sqrMagnitude < 0.25f)
                offset = transform.forward;

            offset.y = 0f;
            offset.Normalize();

            var clearance = Mathf.Max(10f, _config.TreeRadius + 6f);
            var restingSpot = transform.position + offset * clearance;
            var planar = Vector3.MoveTowards(
                new Vector3(position.x, 0f, position.z),
                new Vector3(restingSpot.x, 0f, restingSpot.z),
                6f * deltaTime);

            position = new Vector3(planar.x, position.y, planar.z);
            canoeBody.position = position;

            var ground = terrain != null ? terrain.SampleHeight(position.x, position.z) : 0f;
            var restHeight = ground + Mathf.Max(0f, _config.LandingRestHeight);
            var altitude = position.y - restHeight;

            var velocity = canoeBody.linearVelocity;
            var damping = Mathf.Exp(-2.5f * deltaTime);
            var horizontal = new Vector3(velocity.x * damping, 0f, velocity.z * damping);
            var settle = Mathf.Max(0.1f, _config.LandingSettleSeconds);
            var targetDescent = -Mathf.Clamp(altitude / settle, 0.4f, Mathf.Max(0.4f, _config.LandingDescentSpeed));
            var vertical = Mathf.MoveTowards(velocity.y, targetDescent, 40f * deltaTime);

            canoeBody.linearVelocity = new Vector3(horizontal.x, vertical, horizontal.z);

            var rotation = canoeBody.rotation;
            var upright = Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);
            canoeBody.MoveRotation(Quaternion.Slerp(rotation, upright, 1f - Mathf.Exp(-4f * deltaTime)));

            if (altitude > 0.08f)
                return;

            canoeBody.position = new Vector3(position.x, restHeight, position.z);
            canoeBody.linearVelocity = Vector3.zero;
            canoeBody.angularVelocity = Vector3.zero;

            Settle();
        }

        private void Settle()
        {
            if (Reached)
                return;

            Reached = true;

            if (_loop != null)
                _loop.NotifyGoalReached();

            Landed?.Invoke();
        }

        private bool Contains(Vector3 worldPosition)
        {
            if (_volume == null)
                return false;

            var local = transform.InverseTransformPoint(worldPosition);
            var center = _volume.center;
            var radius = _volume.radius;
            var half = Mathf.Max(0f, _volume.height * 0.5f - radius);
            var offsetY = local.y - center.y;
            var clampedY = Mathf.Clamp(offsetY, -half, half);

            var dx = local.x;
            var dy = offsetY - clampedY;
            var dz = local.z;

            return dx * dx + dy * dy + dz * dz <= radius * radius;
        }
    }
}
