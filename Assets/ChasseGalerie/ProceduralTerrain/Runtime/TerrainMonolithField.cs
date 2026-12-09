using System.Collections.Generic;
using ChasseGalerie.Terrain;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    public struct TerrainMonolithSettings
    {
        public int seed;
        public float cellSize;
        public float chance;
        public float clusterRadiusMin;
        public float clusterRadiusMax;
        public int minPerCluster;
        public int maxPerCluster;
        public float minSpacing;

        public TerrainMonolithSettings Sanitized()
        {
            var settings = this;
            settings.cellSize = Mathf.Max(64f, cellSize);
            settings.chance = Mathf.Clamp01(chance);
            settings.clusterRadiusMin = Mathf.Max(8f, clusterRadiusMin);
            settings.clusterRadiusMax = Mathf.Max(settings.clusterRadiusMin, clusterRadiusMax);
            settings.minPerCluster = Mathf.Max(1, minPerCluster);
            settings.maxPerCluster = Mathf.Max(settings.minPerCluster, maxPerCluster);
            settings.minSpacing = Mathf.Max(0f, minSpacing);
            return settings;
        }
    }

    public sealed class TerrainMonolithField
    {
        const uint Salt = 0x4D4F4E4Bu;

        readonly ITerrainHeightSource _heightSource;
        readonly TerrainPointPalette _palette;
        readonly TerrainMonolithSettings _settings;
        readonly float _tileSize;
        readonly System.Func<Vector2, float, bool> _isBlocked;
        readonly List<TerrainPointDefinition> _definitions = new List<TerrainPointDefinition>();
        readonly List<Vector2> _placed = new List<Vector2>();
        readonly List<float> _placedFootprints = new List<float>();
        float _maxFootprintRadius;

        public TerrainMonolithField(
            ITerrainHeightSource heightSource,
            TerrainPointPalette palette,
            float tileSize,
            TerrainMonolithSettings settings,
            System.Func<Vector2, float, bool> isBlocked)
        {
            _heightSource = heightSource;
            _palette = palette;
            _tileSize = Mathf.Max(1f, tileSize);
            _settings = settings.Sanitized();
            _isBlocked = isBlocked;
            CollectDefinitions();
        }

        public bool HasDefinitions => _definitions.Count > 0;

        void CollectDefinitions()
        {
            _definitions.Clear();
            _maxFootprintRadius = 0f;

            if (_palette == null)
                return;

            for (var i = 0; i < _palette.DefinitionCount; i++)
            {
                var definition = _palette.GetDefinition(i);
                if (definition == null || definition.Type != TerrainPointType.Obstacle)
                    continue;
                if (definition.Mesh == null || definition.SpawnWeight <= 0f)
                    continue;

                _definitions.Add(definition);
                var footprint = definition.GetMeshFootprint().x * definition.MaxHeight / Mathf.Max(0.01f, definition.MeshHeight);
                _maxFootprintRadius = Mathf.Max(_maxFootprintRadius, footprint * 0.5f);
            }
        }

        public void Emit(
            List<TerrainPoint> points,
            Vector2Int coordinate,
            Vector3 origin,
            TerrainHeightMap heightMap,
            float skirtDepth)
        {
            if (_definitions.Count == 0 || heightMap == null)
                return;

            var margin = _settings.clusterRadiusMax + _maxFootprintRadius;
            var minCellX = Mathf.FloorToInt((origin.x - margin) / _settings.cellSize);
            var minCellZ = Mathf.FloorToInt((origin.z - margin) / _settings.cellSize);
            var maxCellX = Mathf.FloorToInt((origin.x + _tileSize + margin) / _settings.cellSize);
            var maxCellZ = Mathf.FloorToInt((origin.z + _tileSize + margin) / _settings.cellSize);

            for (var cellZ = minCellZ; cellZ <= maxCellZ; cellZ++)
            {
                for (var cellX = minCellX; cellX <= maxCellX; cellX++)
                    EmitCluster(points, coordinate, origin, heightMap, skirtDepth, cellX, cellZ);
            }
        }

        void EmitCluster(
            List<TerrainPoint> points,
            Vector2Int coordinate,
            Vector3 origin,
            TerrainHeightMap heightMap,
            float skirtDepth,
            int cellX,
            int cellZ)
        {
            var random = new DeterministicRandom(
                DeterministicRandom.Hash(cellX, cellZ, (uint)_settings.seed ^ Salt));

            if (random.NextFloat() > _settings.chance)
                return;

            var center = new Vector2(
                             (cellX + 0.5f) * _settings.cellSize,
                             (cellZ + 0.5f) * _settings.cellSize) +
                         random.InsideCircle() * (_settings.cellSize * 0.32f);
            var radius = random.Range(_settings.clusterRadiusMin, _settings.clusterRadiusMax);

            if (_heightSource != null && !_heightSource.HasData(center.x, center.y))
                return;

            if (_isBlocked != null && _isBlocked(center, radius))
                return;

            _placed.Clear();
            _placedFootprints.Clear();

            var count = random.Range(_settings.minPerCluster, _settings.maxPerCluster + 1);

            for (var i = 0; i < count; i++)
            {
                var definition = PickDefinition(ref random);
                if (definition == null)
                    return;

                var targetHeight = definition.PickHeight(random);
                var scale = definition.GetScale(targetHeight);
                var footprint = Mathf.Max(0.5f, definition.GetMeshFootprint().x * scale.x * 0.5f);
                var position = center;

                for (var attempt = 0; attempt < 12; attempt++)
                {
                    position = center + random.InsideCircle() * radius;
                    if (HasRoom(position, footprint))
                        break;
                }

                _placed.Add(position);
                _placedFootprints.Add(footprint);

                var rotationY = random.Range(0f, 360f);

                if (Mathf.FloorToInt(position.x / _tileSize) != coordinate.x ||
                    Mathf.FloorToInt(position.y / _tileSize) != coordinate.y)
                    continue;

                var localX = Mathf.Clamp(position.x - origin.x, 0f, _tileSize);
                var localZ = Mathf.Clamp(position.y - origin.z, 0f, _tileSize);
                var height = heightMap.SampleLocalHeight(localX, localZ) - skirtDepth * 0.02f;
                var pointPosition = origin + new Vector3(
                    localX,
                    height + definition.GroundOffset * scale.y - definition.GroundSink * targetHeight,
                    localZ);

                points.Add(new TerrainPoint(
                    definition,
                    pointPosition,
                    Quaternion.Euler(0f, rotationY, 0f),
                    scale));
            }
        }

        bool HasRoom(Vector2 position, float footprint)
        {
            for (var i = 0; i < _placed.Count; i++)
            {
                var minDistance = _placedFootprints[i] + footprint + _settings.minSpacing;
                if ((_placed[i] - position).sqrMagnitude < minDistance * minDistance)
                    return false;
            }

            return true;
        }

        TerrainPointDefinition PickDefinition(ref DeterministicRandom random)
        {
            var total = 0f;
            for (var i = 0; i < _definitions.Count; i++)
                total += _definitions[i].SpawnWeight;

            if (total <= 0.0001f)
                return _definitions[random.Range(0, _definitions.Count)];

            var choice = random.NextFloat() * total;
            for (var i = 0; i < _definitions.Count; i++)
            {
                choice -= _definitions[i].SpawnWeight;
                if (choice <= 0f)
                    return _definitions[i];
            }

            return _definitions[_definitions.Count - 1];
        }
    }
}
