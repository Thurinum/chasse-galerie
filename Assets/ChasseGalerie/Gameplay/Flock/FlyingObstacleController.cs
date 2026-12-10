using System.Collections.Generic;
using ChasseGalerie.ProceduralTerrain;
using UnityEngine;
using Zenject;

namespace ChasseGalerie.Gameplay.Flock
{
    public sealed class FlyingObstacleController : IInitializable, ITickable
    {
        [Inject] private DiContainer _container;
        [Inject] private PlayerCharacter _player;
        [Inject] private CanoeDriver _canoe;
        [Inject] private ProceduralTerrainWorld _terrain;
        [Inject] private GlowBirdConfig _config;

        private readonly List<BirdFlock> _flocks = new List<BirdFlock>();
        private float _nextFlockTime;

        public void Initialize()
        {
            if (_config == null)
                return;

            ScheduleNextFlock();
        }

        public void Tick()
        {
            if (Time.time < _nextFlockTime || _terrain == null)
                return;

            ScheduleNextFlock();
            SpawnFlock();
        }

        public void SpawnFlock()
        {
            if (!TryGetHead(out var head) || _config.Prefab == null)
                return;

            var capacity = AvailableBirds();

            if (capacity <= 0)
                return;

            var minCount = Mathf.Max(1, _config.MinFlockSize);
            var maxCount = Mathf.Max(minCount, _config.MaxFlockSize);
            var count = Mathf.Min(Random.Range(minCount, maxCount + 1), capacity);

            var flock = CreateFlock();
            _flocks.Add(flock);

            for (var i = 0; i < count; i++)
                SpawnOne(flock, head);
        }

        public FlyingObstacle SpawnOnSphere(ClipSphere sphere)
        {
            if (!TryGetHead(out var head) || AvailableBirds() <= 0)
                return null;

            var flock = CreateFlock();
            _flocks.Add(flock);

            return SpawnOne(flock, head);
        }

        private FlyingObstacle SpawnOne(BirdFlock flock, Vector3 head)
        {
            var halfWidth = Mathf.Max(0f, _config.CurtainHalfWidth);
            var spread = Mathf.Max(0f, _config.SpawnHeightSpread);
            var lane = Random.Range(-halfWidth, halfWidth);
            var clearance = Random.Range(-_config.CurtainClearanceJitter, _config.CurtainClearanceJitter);
            var distance = SpawnDistance() * Random.Range(0.8f, 1.25f);
            var forward = FlatForward();
            var right = Vector3.Cross(Vector3.up, forward);

            var position = head + forward * distance + right * lane;
            var ground = _terrain != null ? _terrain.SampleWorldHeight(position.x, position.z) : head.y;
            position.y = Mathf.Max(ground + Mathf.Max(0f, _config.MinHeightAboveGround), head.y + Random.Range(-spread, spread));

            var toPlayer = head - position;
            var rotation = toPlayer.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(toPlayer, Vector3.up) * Quaternion.Euler(_config.FacingOffsetEuler)
                : Quaternion.identity;

            var bird = _container.InstantiatePrefabForComponent<FlyingObstacle>(
                _config.Prefab,
                position,
                rotation,
                null);

            if (bird == null)
                return null;

            bird.Configure(
                flock,
                Random.value < 0.5f ? 1f : -1f,
                clearance,
                lane);

            return bird;
        }

        private Vector3 FlatForward()
        {
            var source = _canoe != null && _canoe.Body != null
                ? _canoe.Body.transform.forward
                : (_player != null ? _player.transform.forward : Vector3.forward);
            var flat = new Vector3(source.x, 0f, source.z);
            return flat.sqrMagnitude > 0.0001f ? flat.normalized : Vector3.forward;
        }

        private float SpawnDistance()
        {
            if (_config.SpawnDistance > 0f)
                return _config.SpawnDistance;

            return _terrain != null ? Mathf.Max(1f, _terrain.FogClipSphere.Radius) : 150f;
        }

        private int AvailableBirds()
        {
            var alive = 0;

            for (var i = _flocks.Count - 1; i >= 0; i--)
            {
                var flock = _flocks[i];
                flock.Birds.RemoveAll(IsDestroyed);

                if (flock.Birds.Count == 0)
                {
                    _flocks.RemoveAt(i);
                    continue;
                }

                alive += flock.Birds.Count;
            }

            return Mathf.Max(0, _config.MaxBirds - alive);
        }

        private static bool IsDestroyed(FlyingObstacle bird)
        {
            return bird == null;
        }

        private BirdFlock CreateFlock()
        {
            return new BirdFlock();
        }

        private void ScheduleNextFlock()
        {
            var min = Mathf.Max(0f, _config.MinSpawnInterval);
            var max = Mathf.Max(min, _config.MaxSpawnInterval);
            _nextFlockTime = Time.time + Random.Range(min, max);
        }

        private bool TryGetHead(out Vector3 head)
        {
            head = Vector3.zero;

            if (_player == null || _config == null || _config.Prefab == null)
                return false;

            head = _player.Head != null ? _player.Head.position : _player.transform.position;
            return true;
        }
    }
}
