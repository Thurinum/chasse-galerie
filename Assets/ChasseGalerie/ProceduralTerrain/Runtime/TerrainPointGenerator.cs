using System.Collections.Generic;
using ChasseGalerie.Terrain;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    public sealed class TerrainPointGenerator
    {
        public static readonly TerrainPointType[] Types =
        {
            TerrainPointType.Tree,
            TerrainPointType.Rock,
            TerrainPointType.Building,
            TerrainPointType.Obstacle,
            TerrainPointType.Grass,
            TerrainPointType.Brush
        };

        readonly TerrainPointPalette _palette;
        readonly TerrainForestPack _forest;
        readonly TerrainVillageGenerator _villages;
        readonly TerrainAuthoredLocationRegistry _authoredLocations;
        readonly int _maxVillageBuildingsPerTile;
        readonly int _pointsPerTile;
        readonly int _grassPointsPerTile;
        readonly float _grassPatchFrequency;
        readonly float _grassPatchThreshold;
        readonly int _brushPointsPerTile;
        readonly float _brushPatchFrequency;
        readonly float _brushPatchThreshold;
        readonly float _tileSize;
        readonly int _seed;
        readonly bool _clearTreesAroundBuildings;
        readonly float _pointMargin;
        readonly float _buildingClearanceMin;
        readonly float _buildingClearancePadding;
        readonly TerrainMonolithField _monoliths;
        readonly List<TerrainVillage> _monolithVillages = new List<TerrainVillage>();
        readonly List<TerrainPointDefinition> _definitions = new List<TerrainPointDefinition>();
        readonly Dictionary<TerrainTreeSpecies, TerrainPointDefinition> _treeDefinitions =
            new Dictionary<TerrainTreeSpecies, TerrainPointDefinition>();
        readonly float[] _baseProbabilities = new float[Types.Length];
        readonly TerrainPointTypeRule[] _rules = new TerrainPointTypeRule[Types.Length];
        readonly int[] _typeCounts = new int[Types.Length];
        readonly int[] _cooldowns = new int[Types.Length];
        readonly float[] _weights = new float[Types.Length];
        readonly List<TerrainVillage> _villagesInTile = new List<TerrainVillage>();
        readonly List<TerrainAuthoredLocation> _authoredInTile = new List<TerrainAuthoredLocation>();

        public TerrainPointGenerator(
            TerrainPointPalette palette,
            TerrainForestPack forest,
            int pointsPerTile,
            float tileSize,
            int seed,
            bool clearTreesAroundBuildings,
            float pointMargin,
            float buildingClearanceMin,
            float buildingClearancePadding,
            TerrainVillageGenerator villages,
            TerrainAuthoredLocationRegistry authoredLocations,
            int maxVillageBuildingsPerTile,
            int grassPointsPerTile,
            float grassPatchFrequency,
            float grassPatchThreshold,
            int brushPointsPerTile,
            float brushPatchFrequency,
            float brushPatchThreshold,
            ITerrainHeightSource heightSource,
            TerrainMonolithSettings monolithSettings)
        {
            _palette = palette;
            _forest = forest;
            _villages = villages;
            _authoredLocations = authoredLocations;
            _maxVillageBuildingsPerTile = Mathf.Max(0, maxVillageBuildingsPerTile);
            _pointsPerTile = Mathf.Max(0, pointsPerTile);
            _grassPointsPerTile = Mathf.Max(0, grassPointsPerTile);
            _grassPatchFrequency = Mathf.Max(0.0001f, grassPatchFrequency);
            _grassPatchThreshold = Mathf.Clamp01(grassPatchThreshold);
            _brushPointsPerTile = Mathf.Max(0, brushPointsPerTile);
            _brushPatchFrequency = Mathf.Max(0.0001f, brushPatchFrequency);
            _brushPatchThreshold = Mathf.Clamp01(brushPatchThreshold);
            _tileSize = tileSize;
            _seed = seed;
            _clearTreesAroundBuildings = clearTreesAroundBuildings;
            _pointMargin = Mathf.Max(0.5f, pointMargin);
            _buildingClearanceMin = Mathf.Max(0f, buildingClearanceMin);
            _buildingClearancePadding = Mathf.Max(0f, buildingClearancePadding);
            _monoliths = new TerrainMonolithField(
                heightSource,
                palette,
                tileSize,
                monolithSettings,
                MonolithSiteBlocked);
            BuildTypeTables();
        }

        void BuildTypeTables()
        {
            var total = 0f;
            for (var i = 0; i < Types.Length; i++)
            {
                var type = Types[i];
                _rules[i] = _palette != null && _palette.TryGetRule(type, out var rule)
                    ? rule
                    : TerrainPointTypeRule.CreateDefault(type);
                _baseProbabilities[i] = _palette != null
                    ? Mathf.Max(0f, _rules[i].baseProbability)
                    : TerrainPointTypeRule.CreateDefault(type).baseProbability;

                if (_palette != null && !_palette.HasRandomSpawnDefinition(type))
                    _baseProbabilities[i] = 0f;

                if (_villages != null && _villages.HasDefinitions && type == TerrainPointType.Building)
                    _baseProbabilities[i] = 0f;

                total += _baseProbabilities[i];
            }

            if (total <= 0.0001f)
                return;

            for (var i = 0; i < _baseProbabilities.Length; i++)
                _baseProbabilities[i] /= total;

            _treeDefinitions.Clear();
            for (var i = 0; i < _palette.DefinitionCount; i++)
            {
                var definition = _palette.GetDefinition(i);
                if (definition == null || definition.Type != TerrainPointType.Tree || definition.Species == TerrainTreeSpecies.None)
                    continue;

                if (!_treeDefinitions.ContainsKey(definition.Species))
                    _treeDefinitions.Add(definition.Species, definition);
            }
        }

        public List<TerrainPoint> Generate(Vector2Int coordinate, TerrainHeightMap heightMap, float skirtDepth)
        {
            var points = new List<TerrainPoint>(_pointsPerTile + 8);
            if (_palette == null)
                return points;

            var origin = new Vector3(coordinate.x * _tileSize, 0f, coordinate.y * _tileSize);

            if (_pointsPerTile > 0)
                GenerateScatterPoints(points, coordinate, origin, heightMap, skirtDepth);

            var coverStart = points.Count;
            if (_grassPointsPerTile > 0)
                GenerateGrassPoints(points, coordinate, origin, heightMap, skirtDepth);

            if (_brushPointsPerTile > 0)
                GenerateBrushPoints(points, coordinate, origin, heightMap, skirtDepth);

            RemoveCoverNearTrees(points, coverStart);

            if (_monoliths.HasDefinitions)
                _monoliths.Emit(points, coordinate, origin, heightMap, skirtDepth);

            CollectAuthoredLocations(coordinate);
            RemovePointsInAuthoredAreas(points);
            RemovePointsInCityRegions(points);

            AppendVillagePoints(points, origin, heightMap, skirtDepth);
            RemoveTreesNearRoads(points);
            AppendAuthoredPoints(points, origin, heightMap, skirtDepth);

            if (_clearTreesAroundBuildings)
                RemoveTreesNearBuildings(points, points);

            return points;
        }

        void CollectAuthoredLocations(Vector2Int coordinate)
        {
            _authoredInTile.Clear();
            if (_authoredLocations == null)
                return;

            var locations = _authoredLocations.GetLocations(coordinate);
            for (var i = 0; i < locations.Count; i++)
                _authoredInTile.Add(locations[i]);
        }

        void RemovePointsInAuthoredAreas(List<TerrainPoint> points)
        {
            if (_authoredInTile.Count == 0)
                return;

            for (var i = points.Count - 1; i >= 0; i--)
            {
                var position = points[i].Position;
                for (var locationIndex = 0; locationIndex < _authoredInTile.Count; locationIndex++)
                {
                    if (!_authoredInTile[locationIndex].BlocksPoint(new Vector2(position.x, position.z)))
                        continue;

                    points.RemoveAt(i);
                    break;
                }
            }
        }

        void RemovePointsInCityRegions(List<TerrainPoint> points)
        {
            if (_villages == null || _villages.RegionCount == 0)
                return;

            for (var i = points.Count - 1; i >= 0; i--)
            {
                var point = points[i];
                if (point.Definition != null && point.Definition.Type == TerrainPointType.Tree)
                    continue;

                if (_villages.ContainsRegionPoint(new Vector2(point.Position.x, point.Position.z)))
                    points.RemoveAt(i);
            }
        }

        bool MonolithSiteBlocked(Vector2 center, float radius)
        {
            if (_villages == null)
                return false;

            if (_villages.ContainsRegionPoint(center))
                return true;

            _villages.GetVillages(
                center.x - radius,
                center.y - radius,
                center.x + radius,
                center.y + radius,
                _monolithVillages);

            for (var i = 0; i < _monolithVillages.Count; i++)
            {
                var village = _monolithVillages[i];
                var limit = radius + village.Radius + 24f;
                if ((village.Center - center).sqrMagnitude < limit * limit)
                    return true;
            }

            return false;
        }

        void AppendAuthoredPoints(List<TerrainPoint> points, Vector3 origin, TerrainHeightMap heightMap, float skirtDepth)
        {
            if (_authoredInTile.Count == 0)
                return;

            var budget = 72;
            for (var i = 0; i < _authoredInTile.Count && budget > 0; i++)
                _authoredInTile[i].CollectPoints(origin, _tileSize, heightMap, skirtDepth, points, ref budget);
        }

        void GenerateScatterPoints(
            List<TerrainPoint> points,
            Vector2Int coordinate,
            Vector3 origin,
            TerrainHeightMap heightMap,
            float skirtDepth)
        {
            var random = new DeterministicRandom(DeterministicRandom.Hash(coordinate.x, coordinate.y, (uint)_seed));
            var pointCount = Mathf.Max(1, Mathf.RoundToInt(_pointsPerTile * random.Range(0.85f, 1.15f)));

            for (var i = 0; i < _typeCounts.Length; i++)
            {
                _typeCounts[i] = 0;
                _cooldowns[i] = 0;
            }

            var hasLastType = false;
            var lastType = TerrainPointType.Tree;
            var clusterAnchor = Vector3.zero;

            for (var i = 0; i < pointCount; i++)
            {
                var type = PickType(ref random, hasLastType, lastType);

                if (hasLastType && type != lastType)
                {
                    var previousIndex = IndexOf(lastType);
                    _cooldowns[previousIndex] = Mathf.Max(0, _rules[previousIndex].cooldownPoints);
                    clusterAnchor = Vector3.zero;
                }

                for (var c = 0; c < _cooldowns.Length; c++)
                    _cooldowns[c] = Mathf.Max(0, _cooldowns[c] - 1);

                if (!TryPlacePoint(ref random, origin, heightMap, type, hasLastType && type == lastType, clusterAnchor, skirtDepth, out var point))
                    continue;

                points.Add(point);
                _typeCounts[IndexOf(type)]++;

                if (!hasLastType || type != lastType)
                    clusterAnchor = point.Position;

                lastType = type;
                hasLastType = true;
            }
        }

        void GenerateGrassPoints(
            List<TerrainPoint> points,
            Vector2Int coordinate,
            Vector3 origin,
            TerrainHeightMap heightMap,
            float skirtDepth)
        {
            var random = new DeterministicRandom(
                DeterministicRandom.Hash(coordinate.x, coordinate.y, (uint)_seed ^ 0x51ED2701u));

            for (var i = 0; i < _grassPointsPerTile; i++)
            {
                var localX = random.Range(_pointMargin, _tileSize - _pointMargin);
                var localZ = random.Range(_pointMargin, _tileSize - _pointMargin);
                var worldX = origin.x + localX;
                var worldZ = origin.z + localZ;

                var patch = Mathf.PerlinNoise(
                    worldX * _grassPatchFrequency + 17.31f,
                    worldZ * _grassPatchFrequency + 41.77f);
                if (patch < _grassPatchThreshold)
                    continue;

                var normal = heightMap.SampleLocalNormal(localX, localZ);
                if (normal.y < 0.86f)
                    continue;

                if (_forest != null && _forest.Sample(worldX, worldZ, out var forest) && forest.Density > 0.02f)
                    continue;

                if (!TryGetDefinition(TerrainPointType.Grass, ref random, out var definition))
                    return;

                var targetHeight = definition.PickHeight(random);
                var scale = definition.GetScale(targetHeight);
                var height = heightMap.SampleLocalHeight(localX, localZ) - skirtDepth * 0.02f;
                var position = origin + new Vector3(
                    localX,
                    height + definition.GroundOffset * scale.y - definition.GroundSink * targetHeight,
                    localZ);

                points.Add(new TerrainPoint(
                    definition,
                    position,
                    Quaternion.Euler(0f, random.Range(0f, 360f), 0f),
                    scale));
            }
        }

        void GenerateBrushPoints(
            List<TerrainPoint> points,
            Vector2Int coordinate,
            Vector3 origin,
            TerrainHeightMap heightMap,
            float skirtDepth)
        {
            var random = new DeterministicRandom(
                DeterministicRandom.Hash(coordinate.x, coordinate.y, (uint)_seed ^ 0x2F1B7C3Du));

            for (var i = 0; i < _brushPointsPerTile; i++)
            {
                var localX = random.Range(_pointMargin, _tileSize - _pointMargin);
                var localZ = random.Range(_pointMargin, _tileSize - _pointMargin);
                var worldX = origin.x + localX;
                var worldZ = origin.z + localZ;

                var patchA = Mathf.PerlinNoise(
                    worldX * _brushPatchFrequency + 3.71f,
                    worldZ * _brushPatchFrequency + 9.13f);
                var patchB = Mathf.PerlinNoise(
                    worldX * _brushPatchFrequency * 3.37f + 51.7f,
                    worldZ * _brushPatchFrequency * 3.37f + 27.3f);
                var patch = patchA * 0.7f + patchB * 0.3f;
                if (patch < _brushPatchThreshold)
                    continue;

                var normal = heightMap.SampleLocalNormal(localX, localZ);
                if (normal.y < 0.8f)
                    continue;

                if (_forest != null && _forest.Sample(worldX, worldZ, out var forest) && forest.Density > 0.02f)
                    continue;

                if (!TryGetDefinition(TerrainPointType.Brush, ref random, out var definition))
                    return;

                var targetHeight = definition.PickHeight(random);
                var scale = definition.GetScale(targetHeight);
                var height = heightMap.SampleLocalHeight(localX, localZ) - skirtDepth * 0.02f;
                var position = origin + new Vector3(
                    localX,
                    height + definition.GroundOffset * scale.y - definition.GroundSink * targetHeight,
                    localZ);

                points.Add(new TerrainPoint(
                    definition,
                    position,
                    Quaternion.Euler(0f, random.Range(0f, 360f), 0f),
                    scale));
            }
        }

        void RemoveCoverNearTrees(List<TerrainPoint> points, int coverStart)
        {
            if (coverStart >= points.Count)
                return;

            const float clearance = 3.5f;
            var clearanceSq = clearance * clearance;

            for (var i = points.Count - 1; i >= coverStart; i--)
            {
                var position = points[i].Position;
                for (var t = 0; t < coverStart; t++)
                {
                    if (points[t].Definition.Type != TerrainPointType.Tree)
                        continue;

                    var tree = points[t].Position;
                    var dx = position.x - tree.x;
                    var dz = position.z - tree.z;
                    if (dx * dx + dz * dz >= clearanceSq)
                        continue;

                    points.RemoveAt(i);
                    break;
                }
            }
        }

        void AppendVillagePoints(List<TerrainPoint> points, Vector3 origin, TerrainHeightMap heightMap, float skirtDepth)
        {
            if (_villages == null)
                return;

            var clearance = _villages.RoadHalfWidth + _villages.RoadTreeClearance + 4f;
            _villages.GetVillages(
                origin.x - clearance,
                origin.z - clearance,
                origin.x + _tileSize + clearance,
                origin.z + _tileSize + clearance,
                _villagesInTile);

            if (_maxVillageBuildingsPerTile <= 0)
                return;

            var added = 0;
            for (var villageIndex = 0; villageIndex < _villagesInTile.Count; villageIndex++)
            {
                var plots = _villagesInTile[villageIndex].Plots;
                for (var i = 0; i < plots.Length; i++)
                {
                    if (added >= _maxVillageBuildingsPerTile)
                        return;

                    var plot = plots[i];
                    var localX = plot.Position.x - origin.x;
                    var localZ = plot.Position.y - origin.z;

                    if (localX < 0f || localX > _tileSize || localZ < 0f || localZ > _tileSize)
                        continue;

                    var normal = heightMap.SampleLocalNormal(localX, localZ);
                    if (!IsSlopeAllowed(TerrainPointType.Building, normal.y))
                        continue;

                    var height = heightMap.SampleLocalHeight(localX, localZ) - skirtDepth * 0.02f;
                    var sink = plot.Definition.GroundSink * plot.Scale.y * plot.Definition.MeshHeight;
                    var position = origin + new Vector3(
                        localX,
                        height + plot.Definition.GroundOffset * plot.Scale.y - sink,
                        localZ);

                    points.Add(new TerrainPoint(
                        plot.Definition,
                        position,
                        Quaternion.Euler(0f, plot.RotationY, 0f),
                        plot.Scale));
                    added++;
                }
            }
        }

        void RemoveTreesNearRoads(List<TerrainPoint> points)
        {
            if (_villages == null || _villagesInTile.Count == 0)
                return;

            for (var i = points.Count - 1; i >= 0; i--)
            {
                var point = points[i];
                if (point.Definition.Type != TerrainPointType.Tree)
                    continue;

                if (_villages.IsInsideRoadClearing(_villagesInTile, point.Position.x, point.Position.z))
                    points.RemoveAt(i);
            }
        }

        TerrainPointType PickType(ref DeterministicRandom random, bool hasLastType, TerrainPointType lastType)
        {
            var totalWeight = 0f;
            var lastIndex = hasLastType ? IndexOf(lastType) : -1;

            for (var i = 0; i < Types.Length; i++)
            {
                var baseWeight = _baseProbabilities[i];
                if (baseWeight <= 0f)
                {
                    _weights[i] = 0f;
                    continue;
                }

                var weight = baseWeight;
                if (i == lastIndex)
                {
                    var rule = _rules[i];
                    weight *= 1f + rule.clusterStrength / (1f + _typeCounts[i] * rule.clusterDecay);
                }

                if (_cooldowns[i] > 0 && i != lastIndex)
                    weight *= 0.02f;

                _weights[i] = weight;
                totalWeight += weight;
            }

            if (totalWeight <= 0.0001f)
                return TerrainPointType.Tree;

            var choice = random.NextFloat() * totalWeight;
            for (var i = 0; i < _weights.Length; i++)
            {
                choice -= _weights[i];
                if (choice <= 0f)
                    return Types[i];
            }

            for (var i = _weights.Length - 1; i >= 0; i--)
            {
                if (_weights[i] > 0f)
                    return Types[i];
            }

            return TerrainPointType.Tree;
        }

        bool TryPlacePoint(
            ref DeterministicRandom random,
            Vector3 origin,
            TerrainHeightMap heightMap,
            TerrainPointType type,
            bool keepCluster,
            Vector3 clusterAnchor,
            float skirtDepth,
            out TerrainPoint point)
        {
            point = default;
            var rule = _rules[IndexOf(type)];
            var attempts = 8;
            var localX = 0f;
            var localZ = 0f;

            for (var attempt = 0; attempt < attempts; attempt++)
            {
                if (keepCluster && rule.clusterRadius > 0.01f)
                {
                    var offset = random.InsideCircle() * rule.clusterRadius;
                    localX = clusterAnchor.x - origin.x + offset.x;
                    localZ = clusterAnchor.z - origin.z + offset.y;
                }
                else
                {
                    localX = random.Range(_pointMargin, _tileSize - _pointMargin);
                    localZ = random.Range(_pointMargin, _tileSize - _pointMargin);
                }

                if (localX < _pointMargin || localX > _tileSize - _pointMargin ||
                    localZ < _pointMargin || localZ > _tileSize - _pointMargin)
                    continue;

                var normal = heightMap.SampleLocalNormal(localX, localZ);
                if (!IsSlopeAllowed(type, normal.y))
                    continue;

                break;
            }

            localX = Mathf.Clamp(localX, _pointMargin, _tileSize - _pointMargin);
            localZ = Mathf.Clamp(localZ, _pointMargin, _tileSize - _pointMargin);

            TerrainPointDefinition definition;
            var species = TerrainTreeSpecies.None;
            var standHeight = 0f;

            if (type == TerrainPointType.Tree && _forest != null)
            {
                if (!_forest.Sample(origin.x + localX, origin.z + localZ, out var forest))
                    return false;

                if (forest.Density <= 0f || random.NextFloat() > forest.Density)
                    return false;

                species = forest.PickSpecies(random.NextFloat());
                standHeight = forest.Height;

                if (species == TerrainTreeSpecies.None || !_treeDefinitions.TryGetValue(species, out definition))
                {
                    if (!TryGetDefinition(type, ref random, out definition))
                        return false;
                }
            }
            else if (!TryGetDefinition(type, ref random, out definition))
            {
                return false;
            }

            var height = heightMap.SampleLocalHeight(localX, localZ) - skirtDepth * 0.02f;
            var rotation = Quaternion.Euler(0f, random.Range(0f, 360f), 0f);
            var targetHeight = standHeight > 0.1f
                ? Mathf.Clamp(
                    standHeight * random.Range(0.85f, 1.15f),
                    definition.MinHeight,
                    definition.MaxHeight)
                : definition.PickHeight(random);
            var scale = definition.GetScale(targetHeight);

            var position = origin + new Vector3(
                localX,
                height + definition.GroundOffset * scale.y - definition.GroundSink * targetHeight,
                localZ);
            point = new TerrainPoint(definition, position, rotation, scale);
            return true;
        }

        static bool IsSlopeAllowed(TerrainPointType type, float normalY)
        {
            switch (type)
            {
                case TerrainPointType.Building:
                    return normalY >= 0.9f;
                case TerrainPointType.Tree:
                    return normalY >= 0.72f;
                case TerrainPointType.Grass:
                    return normalY >= 0.86f;
                case TerrainPointType.Brush:
                    return normalY >= 0.8f;
                case TerrainPointType.Obstacle:
                    return normalY >= 0.5f;
                default:
                    return normalY >= 0.5f;
            }
        }

        bool TryGetDefinition(TerrainPointType type, ref DeterministicRandom random, out TerrainPointDefinition definition)
        {
            _definitions.Clear();
            var totalWeight = 0f;

            for (var i = 0; i < _palette.DefinitionCount; i++)
            {
                var candidate = _palette.GetDefinition(i);
                if (candidate == null || candidate.Mesh == null || candidate.Type != type || !candidate.RandomSpawn || candidate.SpawnWeight <= 0f)
                    continue;

                _definitions.Add(candidate);
                totalWeight += candidate.SpawnWeight;
            }

            if (_definitions.Count == 0 || totalWeight <= 0.0001f)
            {
                definition = null;
                return false;
            }

            var choice = random.NextFloat() * totalWeight;
            for (var i = 0; i < _definitions.Count; i++)
            {
                choice -= _definitions[i].SpawnWeight;
                if (choice <= 0f)
                {
                    definition = _definitions[i];
                    return true;
                }
            }

            definition = _definitions[_definitions.Count - 1];
            return true;
        }

        public bool RemoveTreesNearBuildings(List<TerrainPoint> trees, List<TerrainPoint> buildings)
        {
            bool removed = false;

            for (int i = trees.Count - 1; i >= 0; i--)
            {
                TerrainPoint point = trees[i];
                if (point.Definition.Type != TerrainPointType.Tree)
                {
                    continue;
                }

                for (int b = 0; b < buildings.Count; b++)
                {
                    TerrainPoint building = buildings[b];
                    if (building.Definition.Type != TerrainPointType.Building)
                    {
                        continue;
                    }

                    Vector2 footprint = building.Definition.GetMeshFootprint();
                    float horizontalScale = Mathf.Max(building.Scale.x, building.Scale.z);
                    float clearance = Mathf.Max(_buildingClearanceMin, footprint.x * horizontalScale * 0.5f + _buildingClearancePadding);
                    Vector3 center = building.Position + building.Rotation * Vector3.Scale(building.Definition.MeshCenter, building.Scale);
                    float dx = point.Position.x - center.x;
                    float dz = point.Position.z - center.z;
                    if (dx * dx + dz * dz >= clearance * clearance)
                    {
                        continue;
                    }

                    trees.RemoveAt(i);
                    removed = true;
                    break;
                }
            }

            return removed;
        }

        static int IndexOf(TerrainPointType type)
        {
            for (var i = 0; i < Types.Length; i++)
            {
                if (Types[i] == type)
                    return i;
            }

            return 0;
        }
    }
}
