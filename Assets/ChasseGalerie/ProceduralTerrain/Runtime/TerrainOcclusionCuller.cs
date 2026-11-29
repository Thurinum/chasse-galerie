using System.Collections.Generic;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    public sealed class TerrainOcclusionCuller
    {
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

        readonly ProceduralTerrainWorld _world;

        public float NearDistance = 96f;
        public float Bias = 1.4f;
        public float Step = 6f;
        public int MaxSteps = 96;

        public TerrainOcclusionCuller(ProceduralTerrainWorld world)
        {
            _world = world;
        }

        public void Update(IReadOnlyList<TerrainTile> tiles, Plane[] planes, Vector3 cameraPosition)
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
