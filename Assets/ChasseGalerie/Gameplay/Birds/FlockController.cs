using System.Collections.Generic;
using ChasseGalerie.Gameplay.Audio;
using ChasseGalerie.ProceduralTerrain;
using UnityEngine;
using Zenject;

namespace ChasseGalerie.Gameplay
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Chasse Galerie/Gameplay/Flock Controller")]
    public sealed class FlockController : MonoBehaviour
    {
        [Inject] private FlockConfig _config;
        [Inject] private AudioConfig _audioConfig;
        [Inject] private CanoeDriver _driver;
        [Inject] private PlayerCharacter _player;
        [Inject] private CanoeCrashSequence _crash;

        [SerializeField] private ProceduralTerrainWorld terrain;
        [SerializeField] private Camera viewer;

        private readonly List<FlockComponent> _flocks = new List<FlockComponent>();
        private readonly Plane[] _frustumPlanes = new Plane[6];
        private Camera _camera;
        private float _nextSpawnAt;
        private float _cameraRetryAt;

        public int ActiveFlocks => _flocks.Count;

        private void Start()
        {
            if (_config == null)
            {
                Debug.LogError("FlockController needs a FlockConfig in the config registry.", this);
                enabled = false;
                return;
            }

            if (terrain == null)
                terrain = FindFirstObjectByType<ProceduralTerrainWorld>();

            _camera = viewer != null ? viewer : Camera.main;
            _nextSpawnAt = Time.time + Mathf.Max(0f, _config.InitialDelay);
        }

        private void Update()
        {
            if (_config == null || _driver == null || _driver.Body == null)
                return;

            PruneFlocks();
            ResolveCamera();

            if (_camera != null)
                GeometryUtility.CalculateFrustumPlanes(_camera, _frustumPlanes);

            var dt = Time.deltaTime;
            for (var i = 0; i < _flocks.Count; i++)
            {
                var flock = _flocks[i];
                if (flock != null)
                    flock.Tick(dt, _camera, _camera != null ? _frustumPlanes : null);
            }

            if (Time.time < _nextSpawnAt)
                return;
            if (_crash != null && _crash.IsActive)
                return;
            if (_flocks.Count >= Mathf.Max(1, _config.MaxActiveFlocks))
                return;

            if (Spawn())
                _nextSpawnAt = Time.time + NextInterval();
            else
                _nextSpawnAt = Time.time + 1f;
        }

        [ContextMenu("Spawn Flock")]
        public void SpawnFlockNow()
        {
            if (_config == null || _driver == null || _driver.Body == null)
                return;

            Spawn();
        }

        private bool Spawn()
        {
            if (_config.BirdPrefab == null)
            {
                Debug.LogError("FlockConfig has no BirdPrefab assigned.", this);
                return false;
            }

            var body = _driver.Body;
            if (body == null)
                return false;

            var view = _camera != null ? _camera.transform.forward : _driver.transform.forward;
            if (Mathf.Abs(view.y) > 0.9f)
                view = _driver.transform.forward;
            view.y = 0f;
            if (view.sqrMagnitude < 0.01f)
                view = Vector3.forward;
            view.Normalize();
            var viewYaw = Mathf.Atan2(view.x, view.z);

            var path = FlockPath.Create(_config, body.position, terrain, viewYaw);
            if (path == null)
                return false;

            if (_config.PassLeadSeconds > 0f && _config.MaxPassLeadDistance > 0f)
            {
                var leadSeconds = Mathf.Min(_config.PassLeadSeconds, path.PassDistance / Mathf.Max(1f, path.Speed));
                var lead = body.linearVelocity * leadSeconds;
                var maximumLead = Mathf.Max(0f, _config.MaxPassLeadDistance);
                if (lead.sqrMagnitude > maximumLead * maximumLead)
                    lead = lead.normalized * maximumLead;

                if (lead.sqrMagnitude > 4f)
                {
                    var predicted = FlockPath.Create(_config, body.position + lead, terrain, viewYaw);
                    if (predicted != null)
                        path = predicted;
                }
            }

            var fogDistance = terrain != null ? terrain.FogCullDistance : _config.FallbackFogDistance;
            var renderDistance = fogDistance + Mathf.Max(0f, _config.RenderDistanceMargin);
            var minimum = Mathf.Clamp(Mathf.Min(_config.MinBirds, _config.MaxBirds), 1, 25);
            var maximum = Mathf.Clamp(Mathf.Max(_config.MinBirds, _config.MaxBirds), 1, 25);
            var birdCount = Random.Range(minimum, maximum + 1);

            var host = new GameObject(path.IsDangerous ? "Bird Flock (Dangerous)" : "Bird Flock");
            host.transform.SetPositionAndRotation(path.A, SafeLookRotation(path.TangentAtDistance(0f)));
            var flock = host.AddComponent<FlockComponent>();
            flock.Initialize(_config, path, body, birdCount, renderDistance);

            if (_audioConfig != null)
            {
                var listener = _camera != null
                    ? _camera.transform
                    : (_player != null && _player.Head != null ? _player.Head : null);
                host.AddComponent<FlockAudio>().Initialize(flock, _audioConfig, listener);
            }

            _flocks.Add(flock);
            return true;
        }

        private float NextInterval()
        {
            var minimum = Mathf.Max(0.5f, _config.MinInterval);
            var maximum = Mathf.Max(minimum, _config.MaxInterval);
            return Random.Range(minimum, maximum);
        }

        private void ResolveCamera()
        {
            if (_camera != null)
                return;

            if (Time.unscaledTime < _cameraRetryAt)
                return;

            _cameraRetryAt = Time.unscaledTime + 2f;
            _camera = viewer != null ? viewer : Camera.main;

            if (_camera == null && _player != null && _player.Head != null)
                _camera = _player.Head.GetComponent<Camera>();
        }

        private void PruneFlocks()
        {
            for (var i = _flocks.Count - 1; i >= 0; i--)
            {
                if (_flocks[i] == null)
                    _flocks.RemoveAt(i);
            }
        }

        private static Quaternion SafeLookRotation(Vector3 direction)
        {
            if (direction.sqrMagnitude < 0.0001f)
                return Quaternion.identity;

            direction.Normalize();
            var up = Mathf.Abs(Vector3.Dot(direction, Vector3.up)) > 0.99f ? Vector3.forward : Vector3.up;
            return Quaternion.LookRotation(direction, up);
        }

        private void OnDestroy()
        {
            for (var i = _flocks.Count - 1; i >= 0; i--)
            {
                var flock = _flocks[i];
                if (flock != null)
                    Destroy(flock.gameObject);
            }

            _flocks.Clear();
        }
    }
}
