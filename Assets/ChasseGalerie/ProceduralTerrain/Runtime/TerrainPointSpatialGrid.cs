using System.Collections.Generic;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    public sealed class TerrainPointCell
    {
        public Vector2Int Coordinate;
        public Bounds WorldBounds;
        public bool HasBounds;
        public bool Occluded;
        public readonly List<int> PointIndices = new List<int>();

        public void Add(int pointIndex, Bounds bounds)
        {
            PointIndices.Add(pointIndex);
            if (!HasBounds)
            {
                WorldBounds = bounds;
                HasBounds = true;
            }
            else
            {
                WorldBounds.Encapsulate(bounds);
            }
        }

        public void Reset()
        {
            PointIndices.Clear();
            HasBounds = false;
            Occluded = false;
        }
    }

    public sealed class TerrainPointSpatialGrid
    {
        readonly Dictionary<Vector2Int, TerrainPointCell> _cells = new Dictionary<Vector2Int, TerrainPointCell>();
        readonly List<TerrainPointCell> _cellList = new List<TerrainPointCell>();

        public float CellSize { get; private set; }
        public IReadOnlyList<TerrainPointCell> Cells => _cellList;

        public void Build(IReadOnlyList<TerrainPoint> points, Vector3 tileOrigin, float cellSize)
        {
            Clear();
            CellSize = Mathf.Max(1f, cellSize);

            for (var i = 0; i < points.Count; i++)
            {
                var point = points[i];
                var world = point.Position;
                var coordinate = new Vector2Int(
                    Mathf.FloorToInt((world.x - tileOrigin.x) / CellSize),
                    Mathf.FloorToInt((world.z - tileOrigin.z) / CellSize));

                if (!_cells.TryGetValue(coordinate, out var cell))
                {
                    cell = new TerrainPointCell { Coordinate = coordinate };
                    _cells.Add(coordinate, cell);
                    _cellList.Add(cell);
                }

                cell.Add(i, point.GetWorldBounds());
            }
        }

        public bool TryGetCell(Vector2Int coordinate, out TerrainPointCell cell)
        {
            return _cells.TryGetValue(coordinate, out cell);
        }

        public void Clear()
        {
            for (var i = 0; i < _cellList.Count; i++)
                _cellList[i].Reset();

            _cells.Clear();
            _cellList.Clear();
        }
    }
}
