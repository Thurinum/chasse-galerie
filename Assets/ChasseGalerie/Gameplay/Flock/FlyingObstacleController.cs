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
        [Inject] private ProceduralTerrainWorld _terrain;
        [Inject] private GlowBirdConfig _config;

        private readonly List<BirdFlock> _flocks = new List<BirdFlock>();
        private float _nextFlockTime;
        private float _lastFlockAngle;
        private bool _hasLastFlockAngle;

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
            SpawnFlock(_terrain.FogClipSphere);
        }

        public FlyingObstacle SpawnOnSphere(ClipSphere sphere)
        {
            if (!TryGetHead(out var head) || AvailableBirds() <= 0)
                return null;

            var flock = CreateFlock();
            _flocks.Add(flock);

            GetHeightRange(head, out var minY, out var maxY);
            var angle = Random.Range(0f, Mathf.PI * 2f);
            var bird = SpawnAt(sphere, angle, Random.Range(minY, maxY), head);

            if (bird != null)
            {
                bird.Configure(
                    flock,
                    Random.value < 0.5f ? 1f : -1f,
                    Random.Range(-_config.RushClearanceJitter, _config.RushClearanceJitter),
                    0f);
            }

            return bird;
        }

        public void SpawnFlock(ClipSphere sphere)
        {
            if (!TryGetHead(out var head))
                return;

            var capacity = AvailableBirds();

            if (capacity <= 0)
                return;

            var minCount = Mathf.Max(1, _config.MinFlockSize);
            var maxCount = Mathf.Max(minCount, _config.MaxFlockSize);
            var count = Mathf.Min(Random.Range(minCount, maxCount + 1), capacity);

            var flock = CreateFlock();
            _flocks.Add(flock);

            var centerAngle = NextFlockAngle();
            var spacingAngle = Mathf.Max(0f, _config.FlockSpacing) / Mathf.Max(1f, sphere.Radius);
            GetHeightRange(head, out var minY, out var maxY);

            for (var i = 0; i < count; i++)
            {
                var offset = i - (count - 1) * 0.5f + Random.Range(-0.1f, 0.1f);
                var angle = centerAngle + offset * spacingAngle;

                var y = count > 1
                    ? Mathf.Lerp(minY, maxY, Mathf.Clamp01((i + 0.5f + Random.Range(-0.35f, 0.35f)) / count))
                    : Random.Range(minY, maxY);

                var bird = SpawnAt(sphere, angle, y, head);

                if (bird == null)
                    continue;

                bird.Configure(
                    flock,
                    (i & 1) == 0 ? 1f : -1f,
                    Random.Range(-_config.RushClearanceJitter, _config.RushClearanceJitter),
                    Random.Range(-_config.FlockSpacing * 0.5f, _config.FlockSpacing * 0.5f));
            }
        }

        int AvailableBirds()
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

        static bool IsDestroyed(FlyingObstacle bird)
        {
            return bird == null;
        }

        BirdFlock CreateFlock()
        {
            return new BirdFlock();
        }

        FlyingObstacle SpawnAt(ClipSphere sphere, float angle, float y, Vector3 head)
        {
            var position = new Vector3(
                sphere.Center.x + Mathf.Cos(angle) * sphere.Radius,
                y,
                sphere.Center.z + Mathf.Sin(angle) * sphere.Radius);

            var toPlayer = head - position;
            var rotation = toPlayer.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(toPlayer, Vector3.up) * Quaternion.Euler(_config.FacingOffsetEuler)
                : Quaternion.identity;

            return _container.InstantiatePrefabForComponent<FlyingObstacle>(
                _config.Prefab,
                position,
                rotation,
                null);
        }

        float NextFlockAngle()
        {
            if (!_hasLastFlockAngle)
            {
                _hasLastFlockAngle = true;
                _lastFlockAngle = Random.Range(0f, Mathf.PI * 2f);
                return _lastFlockAngle;
            }

            var minChange = Mathf.Clamp(_config.MinDirectionChange, 0f, 180f) * Mathf.Deg2Rad;
            var maxChange = Mathf.PI * 2f - minChange;
            var change = maxChange > minChange ? Random.Range(minChange, maxChange) : minChange;
            var sign = Random.value < 0.5f ? -1f : 1f;
            _lastFlockAngle = Mathf.Repeat(_lastFlockAngle + sign * change, Mathf.PI * 2f);
            return _lastFlockAngle;
        }

        void ScheduleNextFlock()
        {
            var min = Mathf.Max(0f, _config.MinSpawnInterval);
            var max = Mathf.Max(min, _config.MaxSpawnInterval);
            _nextFlockTime = Time.time + Random.Range(min, max);
        }

        bool TryGetHead(out Vector3 head)
        {
            head = Vector3.zero;

            if (_player == null || _config == null || _config.Prefab == null)
                return false;

            head = _player.Head != null ? _player.Head.position : _player.transform.position;
            return true;
        }

        void GetHeightRange(Vector3 head, out float minY, out float maxY)
        {
            var ground = _terrain != null ? _terrain.SampleWorldHeight(head.x, head.z) : head.y;
            minY = ground + Mathf.Max(0f, _config.CanopyHeight);
            maxY = Mathf.Max(minY, head.y + Mathf.Max(0f, _config.MaxSpawnHeightAbovePlayer));
        }
    }
}
