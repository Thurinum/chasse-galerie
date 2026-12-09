using System.Collections.Generic;
using ChasseGalerie.ProceduralTerrain;
using ChasseGalerie.Terrain;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Splines;

namespace ChasseGalerie.ProceduralTerrain.Editor
{
    public static class TerrainCityFactory
    {
        const string RootName = "Cities";
        const float BlockSize = 220f;
        const float HouseSpacing = 14f;

        static readonly (double latitude, double longitude)[] IslandOutline =
        {
            (45.4030, -73.9540),
            (45.4300, -73.9200),
            (45.4600, -73.9000),
            (45.4950, -73.8800),
            (45.5250, -73.8400),
            (45.5450, -73.8000),
            (45.5700, -73.7500),
            (45.5950, -73.6950),
            (45.6200, -73.6350),
            (45.6480, -73.5700),
            (45.6450, -73.5250),
            (45.6250, -73.4850),
            (45.6000, -73.4950),
            (45.5650, -73.5050),
            (45.5300, -73.5400),
            (45.5010, -73.5470),
            (45.4780, -73.5500),
            (45.4520, -73.5610),
            (45.4250, -73.6150),
            (45.4150, -73.6800),
            (45.4150, -73.7400),
            (45.4250, -73.8000),
            (45.4200, -73.8600),
            (45.4080, -73.9200)
        };

        static readonly (double latitude, double longitude)[] SouthShoreOutline =
        {
            (45.5280, -73.5240),
            (45.5480, -73.5100),
            (45.5700, -73.4900),
            (45.5950, -73.4650),
            (45.6150, -73.4400),
            (45.6320, -73.4150),
            (45.6120, -73.3900),
            (45.5850, -73.3950),
            (45.5600, -73.4050),
            (45.5300, -73.4000),
            (45.5000, -73.4100),
            (45.4750, -73.4300),
            (45.4550, -73.4550),
            (45.4400, -73.4900),
            (45.4330, -73.5250),
            (45.4930, -73.5400)
        };

        [MenuItem("Tools/Chasse Galerie/Terrain/Build Montreal City")]
        public static void BuildMontreal()
        {
            var world = Object.FindFirstObjectByType<ProceduralTerrainWorld>();
            if (world == null)
            {
                Debug.LogError("The city needs a ProceduralTerrainWorld in the open scene.");
                return;
            }

            var pack = world.heightmapSource as TerrainPack;
            if (pack == null)
            {
                Debug.LogError("The city needs a terrain pack with a geographic origin.");
                return;
            }

            var island = ToWorld(world, pack, IslandOutline);
            var southShore = ToWorld(world, pack, SouthShoreOutline);

            if (island.Count < 3 || southShore.Count < 3)
            {
                Debug.LogError("The Montreal outlines do not resolve inside the terrain pack.");
                return;
            }

            var halfWidth = Mathf.Max(0.5f, world.villageRoadWidth) * 0.5f;
            CreateCity(world, "Montreal Island", island, 45.5000, -73.5670, 1973, halfWidth);
            CreateCity(world, "Montreal South Shore", southShore, 45.5100, -73.4700, 5501, halfWidth);

            EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
            Debug.Log("Montreal city built under '" + RootName + "'.");
        }

        static void CreateCity(
            ProceduralTerrainWorld world,
            string name,
            List<Vector3> worldPoints,
            double latitude,
            double longitude,
            int seed,
            float roadHalfWidth)
        {
            var root = GameObject.Find(RootName);
            if (root == null)
                root = new GameObject(RootName);

            var existing = root.transform.Find(name);
            var go = existing != null ? existing.gameObject : new GameObject(name);
            go.transform.SetParent(root.transform, false);

            var centroid = Vector3.zero;
            for (var i = 0; i < worldPoints.Count; i++)
                centroid += worldPoints[i];
            centroid /= worldPoints.Count;
            centroid.y = world.SampleWorldHeight(centroid.x, centroid.z);
            go.transform.position = centroid;

            var local = new Vector2[worldPoints.Count];
            for (var i = 0; i < worldPoints.Count; i++)
            {
                var point = go.transform.InverseTransformPoint(worldPoints[i]);
                local[i] = new Vector2(point.x, point.z);
            }

            var container = go.GetComponent<SplineContainer>();
            if (container == null)
                container = go.AddComponent<SplineContainer>();
            container.Spline = BuildClosedSpline(local);

            var city = go.GetComponent<TerrainCity>();
            if (city == null)
                city = go.AddComponent<TerrainCity>();

            city.SetGeographic(latitude, longitude);
            city.SetLayout(BlockSize, HouseSpacing, seed);
            city.Prepare(world.transform, roadHalfWidth);

            EditorUtility.SetDirty(go);
            EditorUtility.SetDirty(city);
        }

        static List<Vector3> ToWorld(
            ProceduralTerrainWorld world,
            TerrainPack pack,
            (double latitude, double longitude)[] outline)
        {
            var points = new List<Vector3>(outline.Length);
            for (var i = 0; i < outline.Length; i++)
            {
                if (!TryLocal(pack, outline[i].latitude, outline[i].longitude, out var local))
                    continue;

                points.Add(world.transform.TransformPoint(new Vector3(local.x, 0f, local.y)));
            }

            return points;
        }

        static Spline BuildClosedSpline(Vector2[] points)
        {
            var count = points.Length;
            var knots = new BezierKnot[count];

            for (var i = 0; i < count; i++)
            {
                var previous = points[(i - 1 + count) % count];
                var next = points[(i + 1) % count];
                var tangent = (next - previous) / 6f;
                knots[i] = new BezierKnot(
                    new Unity.Mathematics.float3(points[i].x, 0f, points[i].y),
                    new Unity.Mathematics.float3(-tangent.x, 0f, -tangent.y),
                    new Unity.Mathematics.float3(tangent.x, 0f, tangent.y));
            }

            return new Spline(knots, true);
        }

        static bool TryLocal(TerrainPack pack, double latitude, double longitude, out Vector2 local)
        {
            TerrainGeoProjection.Project(latitude, longitude, out var east, out var north);
            var offset = pack.Origin;
            local = new Vector2(
                (float)(east - pack.OriginEast) + offset.x,
                (float)(north - pack.OriginNorth) + offset.y);
            return pack.HasData(local.x, local.y);
        }
    }
}
