using ChasseGalerie.ProceduralTerrain;
using UnityEngine;
using Zenject;

namespace ChasseGalerie.Gameplay
{
    public sealed class DestinationGoal : MonoBehaviour
    {
        private const int SEED_SALT = 0x5EED;
        private const int MAX_ATTEMPTS = 32;

        [Inject] private DestinationConfig _config;
        [Inject] private GameLoopService _loop;

        [SerializeField] private ProceduralTerrainWorld world;
        [SerializeField] private Transform canoe;
        [SerializeField] private Transform destinationCity;

        private Vector3 _position;
        private bool _reached;
        private GoalVolume _volume;
        private DestinationTrail _trail;

        public event System.Action Reached;

        public Vector3 Position => _position;

        private void Start()
        {
            if (!TryResolvePosition(out _position))
            {
                Debug.LogError("DestinationGoal: no valid destination found.", this);
                enabled = false;
                return;
            }

            transform.position = _position;

            ConfigureVolume();
            SpawnTree();
            SpawnTrail();

            if (world != null)
            {
                float buildingRadius = destinationCity != null ? 0f : _config.OtherClearRadius;
                world.AddPointExclusion(_position, _config.TreeClearRadius, buildingRadius);
            }
        }

        private void OnDestroy()
        {
            if (_volume != null)
                _volume.Landed -= OnLanded;
        }

        private bool TryResolvePosition(out Vector3 position)
        {
            if (destinationCity != null && world != null)
            {
                var center = destinationCity.position;
                position = new Vector3(center.x, world.SampleHeight(center.x, center.z), center.z);
                return true;
            }

            if (world == null || canoe == null)
            {
                position = default;
                return false;
            }

            System.Random random = new System.Random(world.seed ^ SEED_SALT);
            Vector3 origin = canoe.position;

            for (int i = 0; i < MAX_ATTEMPTS; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float distance = Mathf.Lerp(_config.MinDistance, _config.MaxDistance, (float)random.NextDouble());
                float x = origin.x + Mathf.Cos(angle) * distance;
                float z = origin.z + Mathf.Sin(angle) * distance;

                if (!world.HasData(x, z))
                    continue;

                position = new Vector3(x, world.SampleHeight(x, z), z);
                return true;
            }

            position = default;
            return false;
        }

        private void ConfigureVolume()
        {
            _volume = GetComponentInChildren<GoalVolume>(true);

            if (_volume == null)
            {
                var host = new GameObject("Goal Volume");
                host.transform.SetParent(transform, false);
                _volume = host.AddComponent<GoalVolume>();
            }

            _volume.transform.position = _position;

            Rigidbody body = canoe != null ? canoe.GetComponent<Rigidbody>() : null;
            _volume.Configure(body, world, _config, _loop);
            _volume.Landed += OnLanded;
        }

        private void SpawnTree()
        {
            var seed = world != null ? world.seed ^ SEED_SALT : SEED_SALT;
            GoalTree.Build(transform, _position, _config, seed);
        }

        private void SpawnTrail()
        {
            if (canoe == null)
                return;

            _trail = DestinationTrail.Create(canoe, _position, _config);
        }

        private void OnLanded()
        {
            if (_reached)
                return;

            _reached = true;

            if (_trail != null)
                _trail.gameObject.SetActive(false);

            Reached?.Invoke();
        }

#if UNITY_EDITOR
        [ContextMenu("Debug/Teleport Canoe Near Destination")]
        private void DebugTeleportNear()
        {
            TeleportCanoe(_position + new Vector3(0f, 60f, -_config.ArrivalRadius * 3f));
        }

        [ContextMenu("Debug/Teleport Canoe Onto Destination")]
        private void DebugTeleportOnto()
        {
            TeleportCanoe(_position + Vector3.up * 10f);
        }

        private void TeleportCanoe(Vector3 target)
        {
            if (!Application.isPlaying || canoe == null)
            {
                return;
            }

            canoe.position = target;

            Rigidbody body = canoe.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.linearVelocity = Vector3.zero;
            }

            Physics.SyncTransforms();
        }

        private void OnDrawGizmos()
        {
            if (!Application.isPlaying || _config == null)
            {
                return;
            }

            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(_position, _config.ArrivalRadius);
            Gizmos.DrawLine(_position, _position + Vector3.up * _config.TreeHeight);
        }
#endif
    }
}
