using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Splines;

namespace ChasseGalerie.ProceduralTerrain
{
    [Serializable]
    public struct TerrainAuthoredPlacement
    {
        public TerrainPointDefinition definition;
        public Vector2 offset;
        public float rotationY;
        [Tooltip("World height in metres; the mesh scales uniformly to match it.")]
        [Min(0.01f)] public float height;
    }

    [Serializable]
    public struct TerrainAuthoredScatterRule
    {
        public TerrainPointDefinition definition;
        [Min(0f)] public float minDistance;
        [Min(0f)] public float maxDistance;
        [Min(0f)] public float density;
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(SplineContainer))]
    [ExecuteAlways]
    public sealed class TerrainAuthoredLocation : MonoBehaviour
    {
        const int PolygonSamples = 96;
        const float VillageMargin = 24f;

        [SerializeField] TerrainAuthoredPlacement[] placements = new TerrainAuthoredPlacement[0];
        [SerializeField] TerrainAuthoredScatterRule[] insideScatter = new TerrainAuthoredScatterRule[0];
        [SerializeField] TerrainAuthoredScatterRule[] surroundingScatter = new TerrainAuthoredScatterRule[0];
        [SerializeField] bool blockDefaultScatter = true;
        [SerializeField] bool blockVillages = true;
        [Min(0)] [SerializeField] int maxPointsPerTile = 48;
        [SerializeField] int seed = 8675309;
        [SerializeField] bool paintStreet = true;
        [Min(0.5f)] [SerializeField] float streetWidth = 4f;
        [Min(0f)] [SerializeField] float streetInset = 18f;
        [Tooltip("Real world position of the site; the button in the inspector moves this object there.")]
        [SerializeField] double latitude;
        [SerializeField] double longitude;

        [NonSerialized] Vector2[][] _polygons;
        [NonSerialized] Vector2[] _placementPositions;
        [NonSerialized] float[] _placementRotations;
        [NonSerialized] Vector3[] _placementScales;
        [NonSerialized] float[] _placementRadii;
        [NonSerialized] Vector2 _boundsMin;
        [NonSerialized] Vector2 _boundsMax;
        [NonSerialized] float _surroundRadius;
        [NonSerialized] bool _prepared;
        [NonSerialized] Vector2 _streetStart;
        [NonSerialized] Vector2 _streetEnd;
        [NonSerialized] bool _hasStreet;
        [NonSerialized] bool _refreshPending;
        [NonSerialized] float _refreshAt;
        [NonSerialized] Vector3 _checkedPosition;
        [NonSerialized] Quaternion _checkedRotation;
        [NonSerialized] Vector3 _checkedScale;
        [NonSerialized] bool _hasTransformCheck;

        public TerrainAuthoredPlacement[] Placements => placements;
        public TerrainAuthoredScatterRule[] InsideScatter => insideScatter;
        public TerrainAuthoredScatterRule[] SurroundingScatter => surroundingScatter;
        public bool BlocksDefaultScatter => blockDefaultScatter;
        public bool BlocksVillages => blockVillages;
        public int MaxPointsPerTile => Mathf.Max(0, maxPointsPerTile);
        public double Latitude => latitude;
        public double Longitude => longitude;
        public bool IsPrepared => _prepared;
        public Vector2 BoundsMin => _boundsMin;
        public Vector2 BoundsMax => _boundsMax;

        public void SetContent(
            TerrainAuthoredPlacement[] newPlacements,
            TerrainAuthoredScatterRule[] inside,
            TerrainAuthoredScatterRule[] surrounding)
        {
            placements = newPlacements ?? new TerrainAuthoredPlacement[0];
            insideScatter = inside ?? new TerrainAuthoredScatterRule[0];
            surroundingScatter = surrounding ?? new TerrainAuthoredScatterRule[0];
            _prepared = false;
        }

        public void SetSeed(int value)
        {
            seed = value;
        }

        public void SetGeographic(double newLatitude, double newLongitude)
        {
            latitude = newLatitude;
            longitude = newLongitude;
        }

        void OnValidate()
        {
            Invalidate();
        }

        public void Invalidate()
        {
            _prepared = false;
            RequestRefresh();
        }

        void OnEnable()
        {
            SubscribeToSplines();
            _hasTransformCheck = false;
            Invalidate();
        }

        void OnDisable()
        {
            UnsubscribeFromSplines();
        }

        void Update()
        {
            if (!Application.isPlaying && HasTransformChanged())
                Invalidate();

            if (!_refreshPending || Time.realtimeSinceStartup < _refreshAt)
                return;

            _refreshPending = false;
            var world = FindFirstObjectByType<ProceduralTerrainWorld>();
            if (world != null && world.isActiveAndEnabled)
                world.RefreshAuthoredLocations();
        }

        void SubscribeToSplines()
        {
            var container = GetComponent<SplineContainer>();
            if (container == null)
                return;

            var splines = container.Splines;
            for (var i = 0; i < splines.Count; i++)
            {
                if (splines[i] != null)
                    splines[i].changed += OnSplineChanged;
            }
        }

        void UnsubscribeFromSplines()
        {
            var container = GetComponent<SplineContainer>();
            if (container == null)
                return;

            var splines = container.Splines;
            for (var i = 0; i < splines.Count; i++)
            {
                if (splines[i] != null)
                    splines[i].changed -= OnSplineChanged;
            }
        }

        void OnSplineChanged()
        {
            Invalidate();
        }

        bool HasTransformChanged()
        {
            var position = transform.position;
            var rotation = transform.rotation;
            var scale = transform.lossyScale;

            if (!_hasTransformCheck)
            {
                _checkedPosition = position;
                _checkedRotation = rotation;
                _checkedScale = scale;
                _hasTransformCheck = true;
                return false;
            }

            if ((_checkedPosition - position).sqrMagnitude < 0.0001f &&
                Quaternion.Angle(_checkedRotation, rotation) < 0.01f &&
                (_checkedScale - scale).sqrMagnitude < 0.000001f)
                return false;

            _checkedPosition = position;
            _checkedRotation = rotation;
            _checkedScale = scale;
            return true;
        }

        void RequestRefresh()
        {
            _refreshPending = true;
            _refreshAt = Time.realtimeSinceStartup + 0.35f;
        }

        public void Prepare(Transform terrainRoot)
        {
            _prepared = true;
            var container = GetComponent<SplineContainer>();
            var polygons = new List<Vector2[]>();

            if (container != null)
            {
                var splines = container.Splines;
                for (var i = 0; i < splines.Count; i++)
                {
                    var spline = splines[i];
                    if (spline == null || spline.Count < 3)
                        continue;

                    var points = new Vector2[PolygonSamples];
                    for (var s = 0; s < PolygonSamples; s++)
                    {
                        spline.Evaluate(s / (float)PolygonSamples, out var position, out _, out _);
                        var world = transform.TransformPoint(new Vector3(position.x, 0f, position.z));
                        var local = terrainRoot != null ? terrainRoot.InverseTransformPoint(world) : world;
                        points[s] = new Vector2(local.x, local.z);
                    }

                    polygons.Add(points);
                }
            }

            _polygons = polygons.ToArray();
            _hasStreet = paintStreet && TryComputeStreet(_polygons, Mathf.Max(0f, streetInset), out _streetStart, out _streetEnd);

            var count = placements != null ? placements.Length : 0;
            _placementPositions = new Vector2[count];
            _placementRotations = new float[count];
            _placementScales = new Vector3[count];
            _placementRadii = new float[count];

            var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            var hasBounds = false;

            for (var i = 0; i < _polygons.Length; i++)
            {
                var polygon = _polygons[i];
                for (var p = 0; p < polygon.Length; p++)
                {
                    min = Vector2.Min(min, polygon[p]);
                    max = Vector2.Max(max, polygon[p]);
                    hasBounds = true;
                }
            }

            var transformScale = Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z));
            var yaw = transform.eulerAngles.y;

            for (var i = 0; i < count; i++)
            {
                var placement = placements[i];
                var world = transform.TransformPoint(new Vector3(placement.offset.x, 0f, placement.offset.y));
                var local = terrainRoot != null ? terrainRoot.InverseTransformPoint(world) : world;
                var position = new Vector2(local.x, local.z);
                var height = placement.height > 0.01f
                    ? placement.height
                    : placement.definition != null ? placement.definition.MinHeight : 1f;
                var scale = placement.definition != null
                    ? placement.definition.GetScale(height) * Mathf.Max(0.0001f, transformScale)
                    : Vector3.one * Mathf.Max(0.0001f, transformScale);
                var radius = placement.definition != null
                    ? placement.definition.GetMeshFootprint().x * scale.x * 0.5f
                    : 0f;

                _placementPositions[i] = position;
                _placementRotations[i] = yaw + placement.rotationY;
                _placementScales[i] = scale;
                _placementRadii[i] = radius;

                min = Vector2.Min(min, position - new Vector2(radius, radius));
                max = Vector2.Max(max, position + new Vector2(radius, radius));
                hasBounds = true;
            }

            _surroundRadius = 0f;
            for (var i = 0; i < surroundingScatter.Length; i++)
                _surroundRadius = Mathf.Max(_surroundRadius, surroundingScatter[i].maxDistance);

            if (!hasBounds)
            {
                min = Vector2.zero;
                max = Vector2.zero;
            }

            _boundsMin = min - new Vector2(_surroundRadius, _surroundRadius);
            _boundsMax = max + new Vector2(_surroundRadius, _surroundRadius);
        }

        public bool OverlapsTile(Vector3 tileOrigin, float tileSize)
        {
            if (!_prepared)
                return false;

            var min = new Vector2(tileOrigin.x, tileOrigin.z);
            var max = min + new Vector2(tileSize, tileSize);
            return _boundsMin.x <= max.x && _boundsMax.x >= min.x && _boundsMin.y <= max.y && _boundsMax.y >= min.y;
        }

        public void CollectRoads(Vector2 min, Vector2 max, float padding, List<TerrainRoadSegment> results)
        {
            if (!_prepared || !_hasStreet)
                return;

            var road = new TerrainRoadSegment(_streetStart, _streetEnd, Mathf.Max(0.5f, streetWidth) * 0.5f);
            if (road.OverlapsRect(min, max, padding))
                results.Add(road);
        }

        static bool TryComputeStreet(Vector2[][] polygons, float inset, out Vector2 start, out Vector2 end)
        {
            start = default;
            end = default;
            if (polygons == null || polygons.Length == 0)
                return false;

            var centroid = Vector2.zero;
            var count = 0;
            for (var i = 0; i < polygons.Length; i++)
            {
                var polygon = polygons[i];
                for (var p = 0; p < polygon.Length; p++)
                {
                    centroid += polygon[p];
                    count++;
                }
            }

            if (count < 3)
                return false;

            centroid /= count;

            var cxx = 0f;
            var cxz = 0f;
            var czz = 0f;
            for (var i = 0; i < polygons.Length; i++)
            {
                var polygon = polygons[i];
                for (var p = 0; p < polygon.Length; p++)
                {
                    var delta = polygon[p] - centroid;
                    cxx += delta.x * delta.x;
                    cxz += delta.x * delta.y;
                    czz += delta.y * delta.y;
                }
            }

            var trace = cxx + czz;
            var determinant = cxx * czz - cxz * cxz;
            var lambda = trace * 0.5f + Mathf.Sqrt(Mathf.Max(0f, trace * trace * 0.25f - determinant));
            var axis = Mathf.Abs(cxz) > 0.0001f
                ? new Vector2(lambda - czz, cxz)
                : (cxx >= czz ? Vector2.right : Vector2.up);
            if (axis.sqrMagnitude < 0.0001f)
                return false;

            axis.Normalize();
            var min = float.PositiveInfinity;
            var max = float.NegativeInfinity;
            for (var i = 0; i < polygons.Length; i++)
            {
                var polygon = polygons[i];
                for (var p = 0; p < polygon.Length; p++)
                {
                    var t = Vector2.Dot(polygon[p] - centroid, axis);
                    min = Mathf.Min(min, t);
                    max = Mathf.Max(max, t);
                }
            }

            if (max - min <= inset * 2f + 2f)
                return false;

            start = centroid + axis * (min + inset);
            end = centroid + axis * (max - inset);
            return true;
        }

        public bool BlocksPoint(Vector2 local)
        {
            return blockDefaultScatter && _prepared && ContainsPoint(local);
        }

        public bool BlocksVillageSite(Vector2 center, float radius)
        {
            if (!blockVillages || !_prepared || _polygons.Length == 0)
                return false;

            return DistanceToBoundary(center) <= radius + VillageMargin;
        }

        public void CollectPoints(
            Vector3 tileOrigin,
            float tileSize,
            TerrainHeightMap heightMap,
            float skirtDepth,
            List<TerrainPoint> points,
            ref int budget)
        {
            if (!_prepared || budget <= 0 || heightMap == null)
                return;

            var tileMin = new Vector2(tileOrigin.x, tileOrigin.z);
            var tileMax = tileMin + new Vector2(tileSize, tileSize);
            if (_boundsMin.x > tileMax.x || _boundsMax.x < tileMin.x ||
                _boundsMin.y > tileMax.y || _boundsMax.y < tileMin.y)
                return;

            var localBudget = Mathf.Min(budget, MaxPointsPerTile);
            var start = localBudget;
            CollectPlacements(tileOrigin, tileSize, heightMap, skirtDepth, points, ref localBudget);
            CollectScatter(tileMin, tileMax, tileOrigin, tileSize, heightMap, skirtDepth, points, ref localBudget, insideScatter, true);
            CollectScatter(tileMin, tileMax, tileOrigin, tileSize, heightMap, skirtDepth, points, ref localBudget, surroundingScatter, false);
            budget -= start - localBudget;
        }

        void CollectPlacements(
            Vector3 tileOrigin,
            float tileSize,
            TerrainHeightMap heightMap,
            float skirtDepth,
            List<TerrainPoint> points,
            ref int budget)
        {
            for (var i = 0; i < placements.Length; i++)
            {
                if (budget <= 0)
                    return;

                var placement = placements[i];
                if (placement.definition == null)
                    continue;

                var position = _placementPositions[i];
                if (position.x < tileOrigin.x || position.x >= tileOrigin.x + tileSize ||
                    position.y < tileOrigin.z || position.y >= tileOrigin.z + tileSize)
                    continue;

                var scale = _placementScales[i];
                if (!TryEmit(
                        placement.definition,
                        position,
                        _placementRotations[i],
                        scale,
                        tileOrigin,
                        tileSize,
                        heightMap,
                        skirtDepth,
                        points))
                    continue;

                budget--;
            }
        }

        void CollectScatter(
            Vector2 tileMin,
            Vector2 tileMax,
            Vector3 tileOrigin,
            float tileSize,
            TerrainHeightMap heightMap,
            float skirtDepth,
            List<TerrainPoint> points,
            ref int budget,
            TerrainAuthoredScatterRule[] rules,
            bool inside)
        {
            if (rules == null)
                return;

            for (var ruleIndex = 0; ruleIndex < rules.Length; ruleIndex++)
            {
                if (budget <= 0)
                    return;

                var rule = rules[ruleIndex];
                if (rule.definition == null || rule.density <= 0.0001f)
                    continue;

                var cellSize = Mathf.Clamp(Mathf.Sqrt(100f / rule.density), 1.5f, 64f);
                var minX = Mathf.FloorToInt(tileMin.x / cellSize);
                var minZ = Mathf.FloorToInt(tileMin.y / cellSize);
                var maxX = Mathf.FloorToInt(tileMax.x / cellSize);
                var maxZ = Mathf.FloorToInt(tileMax.y / cellSize);

                for (var cellZ = minZ; cellZ <= maxZ; cellZ++)
                {
                    for (var cellX = minX; cellX <= maxX; cellX++)
                    {
                        if (budget <= 0)
                            return;

                        var hash = DeterministicRandom.Hash(
                            cellX + ruleIndex * 73856093,
                            cellZ + seed * 19349663,
                            (uint)(seed + ruleIndex * 83492791));
                        var random = new DeterministicRandom(hash);
                        var local = new Vector2(
                            (cellX + random.NextFloat()) * cellSize,
                            (cellZ + random.NextFloat()) * cellSize);

                        var distance = DistanceToBoundary(local);
                        var contains = ContainsPoint(local);
                        if (inside)
                        {
                            if (!contains || distance < rule.minDistance)
                                continue;
                            if (rule.maxDistance > 0f && distance > rule.maxDistance)
                                continue;
                        }
                        else
                        {
                            if (contains || distance < rule.minDistance)
                                continue;
                            if (rule.maxDistance > 0f && distance > rule.maxDistance)
                                continue;
                        }

                        if (IsNearPlacement(local))
                            continue;

                        var scale = rule.definition.GetScale(rule.definition.PickHeight(random));
                        var rotation = random.Range(0f, 360f);
                        if (!TryEmit(
                                rule.definition,
                                local,
                                rotation,
                                scale,
                                tileOrigin,
                                tileSize,
                                heightMap,
                                skirtDepth,
                                points))
                            continue;

                        budget--;
                    }
                }
            }
        }

        bool TryEmit(
            TerrainPointDefinition definition,
            Vector2 local,
            float rotationY,
            Vector3 scale,
            Vector3 tileOrigin,
            float tileSize,
            TerrainHeightMap heightMap,
            float skirtDepth,
            List<TerrainPoint> points)
        {
            var localX = local.x - tileOrigin.x;
            var localZ = local.y - tileOrigin.z;
            if (localX < 0f || localX >= tileSize || localZ < 0f || localZ >= tileSize)
                return false;

            var normal = heightMap.SampleLocalNormal(localX, localZ);
            if (definition.Type == TerrainPointType.Building && normal.y < 0.9f)
                return false;

            var height = heightMap.SampleLocalHeight(localX, localZ) - skirtDepth * 0.02f;
            var position = tileOrigin + new Vector3(
                localX,
                height + definition.GroundOffset * scale.y,
                localZ);

            points.Add(new TerrainPoint(definition, position, Quaternion.Euler(0f, rotationY, 0f), scale));
            return true;
        }

        bool IsNearPlacement(Vector2 local)
        {
            for (var i = 0; i < _placementPositions.Length; i++)
            {
                var radius = _placementRadii[i] + 1.5f;
                if ((_placementPositions[i] - local).sqrMagnitude < radius * radius)
                    return true;
            }

            return false;
        }

        public bool ContainsPoint(Vector2 local)
        {
            if (_polygons == null)
                return false;

            for (var i = 0; i < _polygons.Length; i++)
            {
                if (ContainsPoint(_polygons[i], local))
                    return true;
            }

            return false;
        }

        public float DistanceToBoundary(Vector2 local)
        {
            if (_polygons == null)
                return 0f;

            var distance = float.PositiveInfinity;
            for (var i = 0; i < _polygons.Length; i++)
                distance = Mathf.Min(distance, DistanceToPolygon(_polygons[i], local));

            return float.IsPositiveInfinity(distance) ? 0f : distance;
        }

        static bool ContainsPoint(Vector2[] polygon, Vector2 point)
        {
            var inside = false;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
            {
                var a = polygon[i];
                var b = polygon[j];
                if ((a.y > point.y) == (b.y > point.y))
                    continue;
                if (point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }

            return inside;
        }

        static float DistanceToPolygon(Vector2[] polygon, Vector2 point)
        {
            var best = float.PositiveInfinity;
            for (var i = 0; i < polygon.Length; i++)
            {
                var a = polygon[i];
                var b = polygon[(i + 1) % polygon.Length];
                var delta = b - a;
                var lengthSquared = delta.sqrMagnitude;
                var t = lengthSquared > 0.0001f
                    ? Mathf.Clamp01(Vector2.Dot(point - a, delta) / lengthSquared)
                    : 0f;
                var offset = a + delta * t - point;
                best = Mathf.Min(best, offset.sqrMagnitude);
            }

            return Mathf.Sqrt(best);
        }
    }
}

