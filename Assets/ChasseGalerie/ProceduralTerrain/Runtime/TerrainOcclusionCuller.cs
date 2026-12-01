using System.Collections.Generic;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    public sealed class TerrainOcclusionCuller
    {
        readonly ProceduralTerrainWorld _world;

        public float NearDistance = 96f;
        public float Bias = 1.4f;
        public float Hysteresis = 8f;
        public float StateDebounce = 0.15f;
        public float MaxDistance = 440f;
        public float Step = 6f;
        public int MaxSteps = 96;
        public float MaskStep = 16f;
        public float MaskRebuildInterval = 0.35f;

        float _lastMaskBuild;
        public TerrainOcclusionMode Mode = TerrainOcclusionMode.Precomputed;

        float[] _mask;
        int _maskRadius;
        int _maskCenterX;
        int _maskCenterZ;
        float _maskTileSize;
        int _maskRevision = -1;

        public TerrainOcclusionCuller(ProceduralTerrainWorld world)
        {
            _world = world;
        }

        public void Update(IReadOnlyList<TerrainTile> tiles, Plane[] planes, Vector3 cameraPosition)
        {
            if (Mode == TerrainOcclusionMode.RayMarched)
                UpdateRayMarched(tiles, planes, cameraPosition);
            else
                UpdatePrecomputed(tiles, planes, cameraPosition);
        }

        void UpdatePrecomputed(IReadOnlyList<TerrainTile> tiles, Plane[] planes, Vector3 cameraPosition)
        {
            var world = _world;
            if (world == null)
                return;

            var tileSize = Mathf.Max(8f, world.tileSize);
            var local = world.transform.InverseTransformPoint(cameraPosition);
            var centerX = Mathf.FloorToInt(local.x / tileSize);
            var centerZ = Mathf.FloorToInt(local.z / tileSize);
            var radius = Mathf.Max(1, world.ringRadius);
            EnsureMask(centerX, centerZ, radius, tileSize);

            var cameraY = local.y;
            var nearSquared = NearDistance * NearDistance;
            var maxSquared = MaxDistance > 0f ? MaxDistance * MaxDistance : float.PositiveInfinity;
            var size = radius * 2 + 1;
            var now = Time.realtimeSinceStartup;

            for (var i = 0; i < tiles.Count; i++)
            {
                var tile = tiles[i];
                if (tile == null)
                    continue;

                var cells = tile.PointGrid.Cells;

                if (!GeometryUtility.TestPlanesAABB(planes, tile.WorldBounds))
                {
                    tile.Occluded = false;
                    tile.OcclusionStableSince = now;
                    ResetCells(cells, false);
                    continue;
                }

                var bounds = tile.WorldBounds;
                var dx = bounds.center.x - local.x;
                var dz = bounds.center.z - local.z;
                var distanceSquared = dx * dx + dz * dz;

                var occluded = false;
                if (distanceSquared > nearSquared && distanceSquared <= maxSquared)
                {
                    var offsetX = tile.Coordinate.x - centerX;
                    var offsetZ = tile.Coordinate.y - centerZ;

                    if (_mask != null &&
                        offsetX >= -radius && offsetX <= radius &&
                        offsetZ >= -radius && offsetZ <= radius)
                    {
                        var threshold = _mask[(offsetZ + radius) * size + (offsetX + radius)];
                        var margin = tile.Occluded ? Hysteresis : -Hysteresis;
                        occluded = cameraY < threshold + margin;
                    }
                }

                if (occluded != tile.Occluded)
                {
                    if (now - tile.OcclusionStableSince >= StateDebounce)
                    {
                        tile.Occluded = occluded;
                        tile.OcclusionStableSince = now;
                    }
                    else
                    {
                        occluded = tile.Occluded;
                    }
                }
                else
                {
                    tile.OcclusionStableSince = now;
                }

                ResetCells(cells, occluded);
            }
        }

        void EnsureMask(int centerX, int centerZ, int radius, float tileSize)
        {
            var world = _world;
            var revision = world.TileRevision;
            var rebuild = _mask == null ||
                          _maskRadius != radius ||
                          _maskCenterX != centerX ||
                          _maskCenterZ != centerZ ||
                          !Mathf.Approximately(_maskTileSize, tileSize);

            if (!rebuild && _maskRevision != revision)
                rebuild = Time.realtimeSinceStartup - _lastMaskBuild >= MaskRebuildInterval;

            if (!rebuild)
                return;

            _lastMaskBuild = Time.realtimeSinceStartup;

            _maskRadius = radius;
            _maskCenterX = centerX;
            _maskCenterZ = centerZ;
            _maskTileSize = tileSize;
            _maskRevision = revision;

            var size = radius * 2 + 1;
            if (_mask == null || _mask.Length != size * size)
                _mask = new float[size * size];

            var originX = (centerX + 0.5f) * tileSize;
            var originZ = (centerZ + 0.5f) * tileSize;

            for (var offsetZ = -radius; offsetZ <= radius; offsetZ++)
            {
                for (var offsetX = -radius; offsetX <= radius; offsetX++)
                {
                    var index = (offsetZ + radius) * size + (offsetX + radius);
                    _mask[index] = ThresholdFor(centerX + offsetX, centerZ + offsetZ, originX, originZ);
                }
            }
        }

        float ThresholdFor(int targetX, int targetZ, float originX, float originZ)
        {
            var target = _world.GetTile(new Vector2Int(targetX, targetZ));
            if (target == null)
                return float.NegativeInfinity;

            var targetBounds = target.WorldBounds;
            var rayX = targetBounds.center.x - originX;
            var rayZ = targetBounds.center.z - originZ;
            var rayLength = Mathf.Sqrt(rayX * rayX + rayZ * rayZ);
            if (rayLength <= 0.01f)
                return float.NegativeInfinity;

            var targetTop = targetBounds.max.y;
            var best = float.NegativeInfinity;
            var steps = Mathf.Clamp(Mathf.CeilToInt(rayLength / Mathf.Max(4f, MaskStep)), 2, 128);

            for (var step = 1; step < steps; step++)
            {
                var fraction = step / (float)steps;
                if (fraction >= 0.98f)
                    break;

                var sampleX = originX + (targetBounds.center.x - originX) * fraction;
                var sampleZ = originZ + (targetBounds.center.z - originZ) * fraction;
                var world = _world.transform.TransformPoint(new Vector3(sampleX, 0f, sampleZ));

                if (!_world.TrySampleHeight(world.x, world.z, out var height))
                    continue;

                var denominator = 1f - fraction;
                var threshold = (height + Bias - fraction * targetTop) / denominator;
                if (threshold > best)
                    best = threshold;
            }

            return best;
        }

        void UpdateRayMarched(IReadOnlyList<TerrainTile> tiles, Plane[] planes, Vector3 cameraPosition)
        {
            for (var i = 0; i < tiles.Count; i++)
            {
                var tile = tiles[i];
                if (tile == null)
                    continue;

                tile.Occluded = false;
                var cells = tile.PointGrid.Cells;

                if (!GeometryUtility.TestPlanesAABB(planes, tile.WorldBounds))
                {
                    ResetCells(cells, false);
                    continue;
                }

                var distance = Vector3.Distance(cameraPosition, tile.WorldBounds.center);
                if (distance <= NearDistance)
                {
                    ResetCells(cells, false);
                    continue;
                }

                tile.Occluded = IsBoundsOccluded(cameraPosition, tile.WorldBounds, TileTargetOffsets);

                for (var c = 0; c < cells.Count; c++)
                {
                    var cell = cells[c];
                    cell.Occluded = tile.Occluded;
                    if (tile.Occluded || !cell.HasBounds)
                        continue;

                    var cellDistance = Vector3.Distance(cameraPosition, cell.WorldBounds.center);
                    if (cellDistance <= NearDistance || !GeometryUtility.TestPlanesAABB(planes, cell.WorldBounds))
                        continue;

                    cell.Occluded = IsBoundsOccluded(cameraPosition, cell.WorldBounds, CellTargetOffsets);
                }
            }
        }

        static readonly Vector3[] TileTargetOffsets =
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(-0.5f, 0f, -0.5f),
            new Vector3(0.5f, 0f, -0.5f),
            new Vector3(-0.5f, 0f, 0.5f),
            new Vector3(0.5f, 0f, 0.5f)
        };

        static readonly Vector3[] CellTargetOffsets =
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(-0.5f, 0f, 0f),
            new Vector3(0.5f, 0f, 0f)
        };

        static void ResetCells(IReadOnlyList<TerrainPointCell> cells, bool occluded)
        {
            for (var i = 0; i < cells.Count; i++)
                cells[i].Occluded = occluded;
        }

        bool IsBoundsOccluded(Vector3 cameraPosition, Bounds bounds, Vector3[] offsets)
        {
            var min = bounds.min;
            var max = bounds.max;
            var targetY = max.y;

            for (var i = 0; i < offsets.Length; i++)
            {
                var offset = offsets[i];
                var target = new Vector3(
                    Mathf.Lerp(min.x, max.x, offset.x + 0.5f),
                    targetY,
                    Mathf.Lerp(min.z, max.z, offset.z + 0.5f));

                if (!IsRayOccluded(cameraPosition, target))
                    return false;
            }

            return true;
        }

        bool IsRayOccluded(Vector3 from, Vector3 to)
        {
            var delta = to - from;
            var distance = delta.magnitude;
            if (distance <= NearDistance * 0.5f)
                return false;

            var steps = Mathf.Clamp(Mathf.CeilToInt(distance / Mathf.Max(1f, Step)), 4, MaxSteps);
            for (var i = 1; i < steps; i++)
            {
                var t = i / (float)steps;
                var point = from + delta * t;

                if (!_world.TrySampleHeight(point.x, point.z, out var terrainHeight))
                    return false;

                if (terrainHeight + Bias > point.y)
                    return true;
            }

            return false;
        }
    }
}
