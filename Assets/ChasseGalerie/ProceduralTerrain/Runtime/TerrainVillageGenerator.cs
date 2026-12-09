using System.Collections.Generic;
using ChasseGalerie.Terrain;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    public struct TerrainVillageSettings
    {
        public int seed;
        public float cellSize;
        public float chance;
        public float minRadius;
        public float maxRadius;
        public float roadWidth;
        public float houseSpacing;
        public float houseSetback;
        public float houseSkipChance;
        public float landmarkChance;
        public float maxReliefRatio;
        public float roadTreeClearance;
        public int maxRoadSegments;
    }

    public sealed class TerrainVillageGenerator
    {
        readonly ITerrainHeightSource _heightSource;
        readonly TerrainWaterTiles _water;
        readonly TerrainVillageSettings _settings;
        readonly System.Func<Vector2, float, bool> _isBlocked;
        readonly Dictionary<Vector2Int, TerrainVillage> _cache = new Dictionary<Vector2Int, TerrainVillage>();
        readonly List<TerrainVillageRegion> _regions = new List<TerrainVillageRegion>();
        readonly List<Dictionary<Vector2Int, TerrainVillage>> _regionCaches = new List<Dictionary<Vector2Int, TerrainVillage>>();
        readonly List<TerrainPointDefinition> _houses = new List<TerrainPointDefinition>();
        readonly List<TerrainPointDefinition> _landmarks = new List<TerrainPointDefinition>();
        readonly List<TerrainRoadSegment> _roads = new List<TerrainRoadSegment>();
        readonly List<TerrainVillagePlot> _plots = new List<TerrainVillagePlot>();

        public TerrainVillageGenerator(
            ITerrainHeightSource heightSource,
            TerrainWaterTiles water,
            TerrainPointPalette palette,
            TerrainVillageSettings settings,
            System.Func<Vector2, float, bool> isBlocked,
            IReadOnlyList<TerrainVillageRegion> regions = null)
        {
            _heightSource = heightSource;
            _water = water;
            _settings = Sanitize(settings);
            _isBlocked = isBlocked;
            CollectDefinitions(palette);
            SetRegions(regions);
        }

        public void SetRegions(IReadOnlyList<TerrainVillageRegion> regions)
        {
            _regions.Clear();
            _regionCaches.Clear();

            if (regions == null)
                return;

            for (var i = 0; i < regions.Count; i++)
            {
                var region = regions[i];
                if (region == null || !region.IsValid)
                    continue;

                _regions.Add(region);
                _regionCaches.Add(new Dictionary<Vector2Int, TerrainVillage>());
            }
        }

        public int RegionCount => _regions.Count;

        public bool ContainsRegionPoint(Vector2 point)
        {
            for (var i = 0; i < _regions.Count; i++)
            {
                var region = _regions[i];
                if (point.x < region.Min.x || point.x > region.Max.x ||
                    point.y < region.Min.y || point.y > region.Max.y)
                    continue;

                if (region.Contains(point))
                    return true;
            }

            return false;
        }

        public bool HasDefinitions => _houses.Count > 0 || _landmarks.Count > 0;

        public float RoadHalfWidth => _settings.roadWidth * 0.5f;

        public float RoadTreeClearance => _settings.roadTreeClearance;

        public int MaxRoadSegments => _settings.maxRoadSegments;

        public void GetVillages(float minX, float minZ, float maxX, float maxZ, List<TerrainVillage> results)
        {
            results.Clear();

            if (!HasDefinitions)
                return;

            var cellSize = _settings.cellSize;
            var minCellX = Mathf.FloorToInt(minX / cellSize);
            var minCellZ = Mathf.FloorToInt(minZ / cellSize);
            var maxCellX = Mathf.FloorToInt(maxX / cellSize);
            var maxCellZ = Mathf.FloorToInt(maxZ / cellSize);
            var min = new Vector2(minX, minZ);
            var max = new Vector2(maxX, maxZ);

            for (var cellZ = minCellZ; cellZ <= maxCellZ; cellZ++)
            {
                for (var cellX = minCellX; cellX <= maxCellX; cellX++)
                {
                    var village = GetVillage(new Vector2Int(cellX, cellZ));
                    if (village != null && village.OverlapsRect(min, max))
                        results.Add(village);
                }
            }

            for (var regionIndex = 0; regionIndex < _regions.Count; regionIndex++)
                CollectRegionVillages(regionIndex, min, max, results);
        }

        void CollectRegionVillages(int regionIndex, Vector2 min, Vector2 max, List<TerrainVillage> results)
        {
            var region = _regions[regionIndex];
            if (region.Max.x < min.x || region.Min.x > max.x || region.Max.y < min.y || region.Min.y > max.y)
                return;

            var blockSize = region.BlockSize;
            var minCellX = Mathf.FloorToInt(Mathf.Max(min.x, region.Min.x) / blockSize);
            var minCellZ = Mathf.FloorToInt(Mathf.Max(min.y, region.Min.y) / blockSize);
            var maxCellX = Mathf.FloorToInt(Mathf.Min(max.x, region.Max.x) / blockSize);
            var maxCellZ = Mathf.FloorToInt(Mathf.Min(max.y, region.Max.y) / blockSize);
            var cache = _regionCaches[regionIndex];

            for (var cellZ = minCellZ; cellZ <= maxCellZ; cellZ++)
            {
                for (var cellX = minCellX; cellX <= maxCellX; cellX++)
                {
                    var cell = new Vector2Int(cellX, cellZ);
                    if (!cache.TryGetValue(cell, out var village))
                    {
                        if (cache.Count > 4096)
                            cache.Clear();

                        village = BuildCityBlock(region, cell);
                        cache.Add(cell, village);
                    }

                    if (village != null && village.OverlapsRect(min, max))
                        results.Add(village);
                }
            }
        }

        public bool IsInsideRoadClearing(List<TerrainVillage> villages, float x, float z)
        {
            var limit = RoadHalfWidth + _settings.roadTreeClearance;
            var point = new Vector2(x, z);

            for (var i = 0; i < villages.Count; i++)
            {
                if (villages[i].DistanceToRoad(point) <= limit)
                    return true;
            }

            return false;
        }

        TerrainVillage GetVillage(Vector2Int cell)
        {
            if (_cache.TryGetValue(cell, out var cached))
                return cached;

            if (_cache.Count > 40000)
                _cache.Clear();

            var village = BuildVillage(cell);
            _cache.Add(cell, village);
            return village;
        }

        TerrainVillage BuildVillage(Vector2Int cell)
        {
            var seed = DeterministicRandom.Hash(cell.x, cell.y, (uint)_settings.seed ^ 0x56494C4Cu);
            var random = new DeterministicRandom(seed);

            if (random.NextFloat() > _settings.chance)
                return null;

            var center = new Vector2(
                             (cell.x + 0.5f) * _settings.cellSize,
                             (cell.y + 0.5f) * _settings.cellSize) +
                         random.InsideCircle() * (_settings.cellSize * 0.3f);
            var radius = random.Range(_settings.minRadius, _settings.maxRadius);

            if ((_isBlocked != null && _isBlocked(center, radius)) || !IsSiteSuitable(center, radius))
                return null;

            _roads.Clear();
            _plots.Clear();

            var mainAngle = random.Range(0f, Mathf.PI * 2f);
            var mainDirection = new Vector2(Mathf.Cos(mainAngle), Mathf.Sin(mainAngle));
            var mainHalfLength = radius * random.Range(0.55f, 0.8f);
            var bend = random.Range(-0.18f, 0.18f);
            var forwardHalf = Rotate(mainDirection, bend) * mainHalfLength;
            var backwardHalf = Rotate(mainDirection, -bend) * -mainHalfLength;

            AddRoad(center + backwardHalf, center);
            AddRoad(center, center + forwardHalf);

            var branchCount = random.Range(2, 5);
            for (var i = 0; i < branchCount; i++)
            {
                if (_roads.Count >= _settings.maxRoadSegments)
                    break;

                var half = random.NextFloat() < 0.5f ? forwardHalf : backwardHalf;
                var origin = center + half * random.Range(0.25f, 0.85f);
                var outward = half.normalized;
                var side = random.NextFloat() < 0.5f ? -1f : 1f;
                var direction = Rotate(outward, side * random.Range(0.75f, 1.45f));
                var length = radius * random.Range(0.28f, 0.5f);
                var end = origin + direction * length;
                var fromCenter = end - center;
                var limit = radius * 0.95f;

                if (fromCenter.magnitude > limit)
                    end = center + fromCenter.normalized * limit;

                if ((end - origin).magnitude < 12f)
                    continue;

                AddRoad(origin, end);
            }

            AddLandmark(center, radius, mainDirection, mainHalfLength, ref random);

            var roadNormalStep = _settings.houseSpacing;
            for (var r = 0; r < _roads.Count; r++)
            {
                var road = _roads[r];
                var direction = road.Direction;
                var normal = new Vector2(-direction.y, direction.x);
                var slots = Mathf.Max(1, Mathf.FloorToInt(road.Length / roadNormalStep));

                for (var slot = 0; slot < slots; slot++)
                {
                    var point = Vector2.Lerp(road.Start, road.End, (slot + 0.5f) / slots);

                    for (var sideIndex = 0; sideIndex < 2; sideIndex++)
                    {
                        var side = sideIndex == 0 ? -1f : 1f;
                        if (random.NextFloat() < _settings.houseSkipChance)
                            continue;

                        var definition = PickDefinition(_houses, ref random);
                        if (definition == null)
                            continue;

                        var scale = definition.GetScale(definition.PickHeight(random));
                        var footprint = FootprintRadius(definition, scale);
                        var offset = road.HalfWidth + _settings.houseSetback + footprint + random.Range(0f, 2.5f);
                        var position = point + normal * (side * offset);

                        if ((position - center).sqrMagnitude > radius * radius)
                            continue;
                        if (OverlapsExistingPlot(position, footprint))
                            continue;

                        AddPlot(position, YawFromDirection(-normal * side), scale, definition, footprint, false);
                    }
                }
            }

            return new TerrainVillage(center, radius, _roads.ToArray(), _plots.ToArray());
        }

        TerrainVillage BuildCityBlock(TerrainVillageRegion region, Vector2Int cell)
        {
            var blockSize = region.BlockSize;
            var origin = new Vector2(cell.x * blockSize, cell.y * blockSize);
            var end = origin + new Vector2(blockSize, blockSize);
            var center = (origin + end) * 0.5f;

            if (!region.Contains(center))
                return null;

            if (!IsCityBlockSuitable(region, center, blockSize))
                return null;

            var random = new DeterministicRandom(
                DeterministicRandom.Hash(cell.x, cell.y, (uint)(_settings.seed ^ region.Seed)));

            _roads.Clear();
            _plots.Clear();

            var avenueX = origin.x + blockSize * 0.5f + HashOffset(cell.x, region.Seed ^ 0x1F3D5B79) * blockSize;
            var avenueZ = origin.y + blockSize * 0.5f + HashOffset(cell.y, region.Seed ^ 0x2C9277B5) * blockSize;

            var northSouth = new TerrainRoadSegment(
                new Vector2(avenueX, origin.y),
                new Vector2(avenueX, end.y),
                region.RoadHalfWidth);
            var eastWest = new TerrainRoadSegment(
                new Vector2(origin.x, avenueZ),
                new Vector2(end.x, avenueZ),
                region.RoadHalfWidth);

            _roads.Add(northSouth);
            _roads.Add(eastWest);

            AddCityHouses(region, northSouth, origin, end, ref random);
            AddCityHouses(region, eastWest, origin, end, ref random);
            AddCityLandmark(region, center, avenueX, avenueZ, origin, end, ref random);

            return new TerrainVillage(center, blockSize * 0.5f, _roads.ToArray(), _plots.ToArray());
        }

        void AddCityHouses(
            TerrainVillageRegion region,
            TerrainRoadSegment road,
            Vector2 blockMin,
            Vector2 blockMax,
            ref DeterministicRandom random)
        {
            var direction = road.Direction;
            var normal = new Vector2(-direction.y, direction.x);
            var inset = Mathf.Min(region.BlockInset, region.BlockSize * 0.15f);
            var start = road.Start + direction * inset;
            var finish = road.End - direction * inset;
            var span = (finish - start).magnitude;
            var slots = Mathf.Max(1, Mathf.FloorToInt(span / region.HouseSpacing));

            for (var slot = 0; slot < slots; slot++)
            {
                var point = Vector2.Lerp(start, finish, (slot + 0.5f) / slots);

                for (var sideIndex = 0; sideIndex < 2; sideIndex++)
                {
                    var side = sideIndex == 0 ? -1f : 1f;
                    if (random.NextFloat() < region.HouseSkipChance)
                        continue;
                    if (random.NextFloat() < 0.04f)
                        continue;

                    var definition = PickDefinition(_houses, ref random);
                    if (definition == null)
                        continue;

                    var scale = definition.GetScale(definition.PickHeight(random));
                    var footprint = FootprintRadius(definition, scale);
                    var offset = road.HalfWidth + _settings.houseSetback + footprint + random.Range(0f, 1.5f);
                    var position = point + normal * (side * offset);

                    if (position.x < blockMin.x || position.x > blockMax.x ||
                        position.y < blockMin.y || position.y > blockMax.y)
                        continue;
                    if (!region.Contains(position))
                        continue;
                    if (!IsGroundSuitable(position))
                        continue;
                    if (OverlapsExistingPlot(position, footprint))
                        continue;

                    AddPlot(position, YawFromDirection(-normal * side), scale, definition, footprint, false);
                }
            }
        }

        void AddCityLandmark(
            TerrainVillageRegion region,
            Vector2 center,
            float avenueX,
            float avenueZ,
            Vector2 blockMin,
            Vector2 blockMax,
            ref DeterministicRandom random)
        {
            if (_landmarks.Count == 0 || random.NextFloat() > region.LandmarkChance)
                return;

            var definition = PickDefinition(_landmarks, ref random);
            if (definition == null)
                return;

            var scale = definition.GetScale(definition.PickHeight(random));
            var footprint = FootprintRadius(definition, scale);
            var corner = random.NextFloat() < 0.5f ? -1f : 1f;
            var along = random.Range(-0.18f, 0.18f) * region.BlockSize;
            var offset = region.RoadHalfWidth + _settings.houseSetback + footprint + random.Range(4f, 12f);
            var position = new Vector2(avenueX + along, avenueZ + corner * offset);

            if (position.x < blockMin.x || position.x > blockMax.x ||
                position.y < blockMin.y || position.y > blockMax.y)
                return;
            if (!region.Contains(position) || !IsGroundSuitable(position))
                return;
            if (OverlapsExistingPlot(position, footprint))
                return;

            AddPlot(position, random.Range(0f, 360f), scale, definition, footprint, true);
        }

        bool IsCityBlockSuitable(TerrainVillageRegion region, Vector2 center, float blockSize)
        {
            var step = blockSize * 0.4f;
            var minHeight = float.PositiveInfinity;
            var maxHeight = float.NegativeInfinity;

            for (var gz = -1; gz <= 1; gz++)
            {
                for (var gx = -1; gx <= 1; gx++)
                {
                    var x = center.x + gx * step;
                    var z = center.y + gz * step;

                    if (!_heightSource.HasData(x, z))
                        return false;

                    var height = _heightSource.SampleHeight(x, z);
                    minHeight = Mathf.Min(minHeight, height);
                    maxHeight = Mathf.Max(maxHeight, height);

                    if (_water == null || !_water.TrySample(x, z, out var level))
                        continue;

                    if (_water.HasMask && _water.SampleCoverage(x, z) > 0.1f)
                        return false;
                    if (height < level + 1.5f)
                        return false;
                }
            }

            return maxHeight - minHeight <= blockSize * region.MaxReliefRatio;
        }

        bool IsGroundSuitable(Vector2 point)
        {
            if (!_heightSource.HasData(point.x, point.y))
                return false;

            if (_water == null || !_water.TrySample(point.x, point.y, out var level))
                return true;

            if (_water.HasMask && _water.SampleCoverage(point.x, point.y) > 0.1f)
                return false;

            return _heightSource.SampleHeight(point.x, point.y) >= level + 1.5f;
        }

        static float HashOffset(int index, int seed)
        {
            var random = new DeterministicRandom(
                DeterministicRandom.Hash(index, seed * 31, (uint)(seed ^ 0x51ED270B)));
            return random.Range(-0.06f, 0.06f);
        }

        void AddLandmark(Vector2 center, float radius, Vector2 mainDirection, float mainHalfLength, ref DeterministicRandom random)
        {
            if (_landmarks.Count == 0 || random.NextFloat() > _settings.landmarkChance)
                return;

            var definition = PickDefinition(_landmarks, ref random);
            if (definition == null)
                return;

            var scale = definition.GetScale(definition.PickHeight(random));
            var footprint = FootprintRadius(definition, scale);
            var normal = new Vector2(-mainDirection.y, mainDirection.x);
            var side = random.NextFloat() < 0.5f ? -1f : 1f;
            var along = center + mainDirection * (mainHalfLength * random.Range(0.15f, 0.4f));
            var offset = RoadHalfWidth + _settings.houseSetback + footprint + random.Range(1f, 4f);
            var position = along + normal * (side * offset);

            if ((position - center).sqrMagnitude > radius * radius)
                return;
            if (OverlapsExistingPlot(position, footprint))
                return;

            AddPlot(position, YawFromDirection(-normal * side), scale, definition, footprint, true);
        }

        void AddRoad(Vector2 start, Vector2 end)
        {
            if (_roads.Count >= _settings.maxRoadSegments)
                return;

            var length = (end - start).magnitude;
            if (length < 8f)
                return;

            _roads.Add(new TerrainRoadSegment(start, end, RoadHalfWidth));
        }

        void AddPlot(
            Vector2 position,
            float rotationY,
            Vector3 scale,
            TerrainPointDefinition definition,
            float footprint,
            bool landmark)
        {
            _plots.Add(new TerrainVillagePlot(position, rotationY, scale, definition, footprint, landmark));
        }

        bool OverlapsExistingPlot(Vector2 position, float footprint)
        {
            for (var i = 0; i < _plots.Count; i++)
            {
                var other = _plots[i];
                var minDistance = footprint + other.FootprintRadius + 1f;
                if ((other.Position - position).sqrMagnitude < minDistance * minDistance)
                    return true;
            }

            return false;
        }

        bool IsSiteSuitable(Vector2 center, float radius)
        {
            var step = radius * 0.45f;
            var minHeight = float.PositiveInfinity;
            var maxHeight = float.NegativeInfinity;

            for (var gz = -2; gz <= 2; gz++)
            {
                for (var gx = -2; gx <= 2; gx++)
                {
                    var x = center.x + gx * step;
                    var z = center.y + gz * step;

                    if (!_heightSource.HasData(x, z))
                        return false;

                    var height = _heightSource.SampleHeight(x, z);
                    minHeight = Mathf.Min(minHeight, height);
                    maxHeight = Mathf.Max(maxHeight, height);

                    if (_water == null || !_water.TrySample(x, z, out var level))
                        continue;

                    if (_water.HasMask && _water.SampleCoverage(x, z) > 0.1f)
                        return false;
                    if (height < level + 1.5f)
                        return false;
                }
            }

            return maxHeight - minHeight <= radius * _settings.maxReliefRatio;
        }

        void CollectDefinitions(TerrainPointPalette palette)
        {
            _houses.Clear();
            _landmarks.Clear();

            if (palette == null)
                return;

            for (var i = 0; i < palette.DefinitionCount; i++)
            {
                var definition = palette.GetDefinition(i);
                if (definition == null || definition.Type != TerrainPointType.Building)
                    continue;
                if (definition.Mesh == null || !definition.RandomSpawn || definition.SpawnWeight <= 0f)
                    continue;

                var role = definition.VillageRole;
                if (role != TerrainVillageRole.Landmark)
                    _houses.Add(definition);
                if (role != TerrainVillageRole.House)
                    _landmarks.Add(definition);
            }
        }

        static TerrainPointDefinition PickDefinition(List<TerrainPointDefinition> pool, ref DeterministicRandom random)
        {
            if (pool.Count == 0)
                return null;

            var total = 0f;
            for (var i = 0; i < pool.Count; i++)
                total += pool[i].SpawnWeight;

            if (total <= 0.0001f)
                return pool[random.Range(0, pool.Count)];

            var choice = random.NextFloat() * total;
            for (var i = 0; i < pool.Count; i++)
            {
                choice -= pool[i].SpawnWeight;
                if (choice <= 0f)
                    return pool[i];
            }

            return pool[pool.Count - 1];
        }

        static float FootprintRadius(TerrainPointDefinition definition, Vector3 scale)
        {
            var footprint = definition.GetMeshFootprint().x;
            var horizontal = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            return Mathf.Max(0.5f, footprint * horizontal * 0.5f);
        }

        static float YawFromDirection(Vector2 direction)
        {
            return Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;
        }

        static Vector2 Rotate(Vector2 direction, float radians)
        {
            var cos = Mathf.Cos(radians);
            var sin = Mathf.Sin(radians);
            return new Vector2(direction.x * cos - direction.y * sin, direction.x * sin + direction.y * cos);
        }

        static TerrainVillageSettings Sanitize(TerrainVillageSettings settings)
        {
            settings.cellSize = Mathf.Max(64f, settings.cellSize);
            settings.chance = Mathf.Clamp01(settings.chance);
            settings.minRadius = Mathf.Max(20f, Mathf.Min(settings.minRadius, settings.maxRadius));
            settings.maxRadius = Mathf.Max(settings.minRadius, settings.maxRadius);
            settings.roadWidth = Mathf.Max(0.5f, settings.roadWidth);
            settings.houseSpacing = Mathf.Max(4f, settings.houseSpacing);
            settings.houseSetback = Mathf.Max(0f, settings.houseSetback);
            settings.houseSkipChance = Mathf.Clamp01(settings.houseSkipChance);
            settings.landmarkChance = Mathf.Clamp01(settings.landmarkChance);
            settings.maxReliefRatio = Mathf.Clamp(settings.maxReliefRatio, 0.02f, 0.6f);
            settings.roadTreeClearance = Mathf.Max(0f, settings.roadTreeClearance);
            settings.maxRoadSegments = Mathf.Clamp(settings.maxRoadSegments, 2, TerrainVillage.MaxRoads);
            return settings;
        }
    }
}

