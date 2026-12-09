using System.Collections.Generic;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    public sealed class TerrainAuthoredLocationRegistry
    {
        static readonly List<TerrainAuthoredLocation> None = new List<TerrainAuthoredLocation>();

        readonly Dictionary<Vector2Int, List<TerrainAuthoredLocation>> _tiles =
            new Dictionary<Vector2Int, List<TerrainAuthoredLocation>>();

        readonly List<TerrainAuthoredLocation> _all = new List<TerrainAuthoredLocation>();

        public IReadOnlyList<TerrainAuthoredLocation> All => _all;
        public int Count => _all.Count;

        public void Build(IReadOnlyList<TerrainAuthoredLocation> locations, Transform terrainRoot, float tileSize)
        {
            _tiles.Clear();
            _all.Clear();

            if (locations == null)
                return;

            tileSize = Mathf.Max(1f, tileSize);

            for (var i = 0; i < locations.Count; i++)
            {
                var location = locations[i];
                if (location == null)
                    continue;

                location.Prepare(terrainRoot);
                _all.Add(location);

                var min = location.BoundsMin;
                var max = location.BoundsMax;
                var minX = Mathf.FloorToInt(min.x / tileSize);
                var minZ = Mathf.FloorToInt(min.y / tileSize);
                var maxX = Mathf.FloorToInt(max.x / tileSize);
                var maxZ = Mathf.FloorToInt(max.y / tileSize);

                for (var z = minZ; z <= maxZ; z++)
                {
                    for (var x = minX; x <= maxX; x++)
                    {
                        var key = new Vector2Int(x, z);
                        if (!_tiles.TryGetValue(key, out var list))
                        {
                            list = new List<TerrainAuthoredLocation>();
                            _tiles.Add(key, list);
                        }

                        list.Add(location);
                    }
                }
            }
        }

        public void PrepareDirty(Transform terrainRoot)
        {
            for (var i = 0; i < _all.Count; i++)
            {
                var location = _all[i];
                if (location != null && !location.IsPrepared)
                    location.Prepare(terrainRoot);
            }
        }

        public List<TerrainAuthoredLocation> GetLocations(Vector2Int tile)
        {
            return _tiles.TryGetValue(tile, out var list) ? list : None;
        }

        public bool BlocksVillageSite(Vector2 center, float radius)
        {
            for (var i = 0; i < _all.Count; i++)
            {
                if (_all[i].BlocksVillageSite(center, radius))
                    return true;
            }

            return false;
        }
    }
}
