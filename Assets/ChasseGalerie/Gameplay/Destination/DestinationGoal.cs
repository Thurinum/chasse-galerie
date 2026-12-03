using ChasseGalerie.ProceduralTerrain;
using UnityEngine;
using UnityEngine.Rendering;
using Zenject;

namespace ChasseGalerie.Gameplay
{
    public sealed class DestinationGoal : MonoBehaviour
    {
        private const int SEED_SALT = 0x5EED;
        private const int MAX_ATTEMPTS = 32;

        [SerializeField] private ProceduralTerrainWorld world;
        [SerializeField] private Transform canoe;
        [SerializeField] private GameObject buildingPrefab;
        [SerializeField] private Material beaconMaterial;

        private DestinationConfig _config;
        private Vector3 _position;
        private bool _reached;

        public event System.Action Reached;

        public Vector3 Position => _position;

        [Inject]
        private void Construct(DestinationConfig config)
        {
            _config = config;
        }

        private void Start()
        {
            if (!TryPickPosition(out _position))
            {
                Debug.LogError("DestinationGoal: no valid destination found.", this);
                enabled = false;
                return;
            }

            SpawnBeacon();
            world.AddPointExclusion(_position, _config.TreeClearRadius, _config.OtherClearRadius);
        }

        private void Update()
        {
            if (_reached)
            {
                return;
            }

            Vector3 offset = canoe.position - _position;
            float height = offset.y;
            offset.y = 0f;

            if (offset.sqrMagnitude > _config.ArrivalRadius * _config.ArrivalRadius ||
                height > _config.ArrivalMaxHeight)
            {
                return;
            }

            _reached = true;
            Reached?.Invoke();
        }

        private bool TryPickPosition(out Vector3 position)
        {
            // Seeded from the world seed so the destination is stable for a given map
            System.Random random = new System.Random(world.seed ^ SEED_SALT);
            Vector3 origin = canoe.position;

            for (int i = 0; i < MAX_ATTEMPTS; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float distance = Mathf.Lerp(_config.MinDistance, _config.MaxDistance, (float)random.NextDouble());
                float x = origin.x + Mathf.Cos(angle) * distance;
                float z = origin.z + Mathf.Sin(angle) * distance;

                if (!world.HasData(x, z))
                {
                    continue;
                }

                position = new Vector3(x, world.SampleHeight(x, z), z);
                return true;
            }

            position = default;
            return false;
        }

        private void SpawnBeacon()
        {
            GameObject root = new GameObject("Destination Beacon");
            root.transform.SetParent(transform, false);
            root.transform.position = _position;

            if (buildingPrefab != null)
            {
                Instantiate(buildingPrefab, _position, Quaternion.identity, root.transform);
            }

            GameObject cone = new GameObject("Beacon Cone");
            cone.transform.SetParent(root.transform, false);
            cone.AddComponent<MeshFilter>().sharedMesh = BuildConeMesh(_config.BeaconHeight, _config.BeaconRadius, _config.BeaconSegments);
            MeshRenderer coneRenderer = cone.AddComponent<MeshRenderer>();
            coneRenderer.sharedMaterial = beaconMaterial;
            coneRenderer.shadowCastingMode = ShadowCastingMode.Off;
            coneRenderer.receiveShadows = false;

            GameObject lightObject = new GameObject("Beacon Light");
            lightObject.transform.SetParent(root.transform, false);
            lightObject.transform.localPosition = new Vector3(0f, _config.BeaconHeight, 0f);
            lightObject.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            Light beaconLight = lightObject.AddComponent<Light>();
            beaconLight.type = LightType.Spot;
            beaconLight.color = _config.LightColor;
            beaconLight.intensity = _config.LightIntensity;
            beaconLight.range = _config.BeaconHeight * 1.1f;
            beaconLight.spotAngle = Mathf.Clamp(2f * Mathf.Atan(_config.BeaconRadius / _config.BeaconHeight) * Mathf.Rad2Deg, 1f, 179f);
            beaconLight.shadows = LightShadows.None;
        }

        private static Mesh BuildConeMesh(float height, float radius, int segments)
        {
            Vector3[] vertices = new Vector3[segments + 1];
            int[] triangles = new int[segments * 3];

            vertices[0] = new Vector3(0f, height, 0f);
            for (int i = 0; i < segments; i++)
            {
                float angle = i / (float)segments * Mathf.PI * 2f;
                vertices[i + 1] = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            }

            for (int i = 0; i < segments; i++)
            {
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = 1 + (i + 1) % segments;
                triangles[i * 3 + 2] = 1 + i;
            }

            Mesh mesh = new Mesh { name = "Destination Beacon Cone" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
#if UNITY_EDITOR
        [ContextMenu("Debug/Teleport Canoe Near Destination")]
        private void DebugTeleportNear()
        {
            TeleportCanoe(_position + new Vector3(0f, 60f, -_config.BeaconRadius * 3f));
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
            Gizmos.DrawLine(_position, _position + Vector3.up * _config.BeaconHeight);
        }
#endif
    }
}