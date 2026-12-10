using System.Collections.Generic;
using ChasseGalerie.ProceduralTerrain;
using ChasseGalerie.Terrain;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Splines;

namespace ChasseGalerie.ProceduralTerrain.Editor
{
    public static class TerrainAuthoredLocationFactory
    {
        const string RootName = "Authored Locations";

        const double CampLatitude = 45.8600;
        const double CampLongitude = -75.9200;
        const double LavaltrieLatitude = 45.88457;
        const double LavaltrieLongitude = -73.27796;

        public static void BuildAll()
        {
            var world = Object.FindFirstObjectByType<ProceduralTerrainWorld>();
            if (world == null)
            {
                Debug.LogError("Authored locations need a ProceduralTerrainWorld in the open scene.");
                return;
            }

            var pack = world.heightmapSource as TerrainPack;
            if (pack == null)
            {
                Debug.LogError("Authored locations need a terrain pack with a geographic origin.");
                return;
            }

            var house = LoadPoint("Building_House");
            var church = LoadPoint("Building_Church");
            var stump = LoadProp("Prop_Stump");
            var logPile = LoadProp("Prop_LogPile");
            var crate = LoadProp("Prop_Crate");
            var barrel = LoadProp("Prop_Barrel");
            var campfire = LoadProp("Prop_Campfire");
            var lantern = LoadProp("Prop_Lantern");

            if (house == null || church == null || stump == null || logPile == null ||
                crate == null || barrel == null || campfire == null || lantern == null)
            {
                Debug.LogError("Missing point or prop definitions; run Generate Props first.");
                return;
            }

            BuildLumberCamp(world, pack, house, logPile, campfire, lantern, stump);
            BuildLavaltrie(world, pack, house, church, crate, barrel, lantern);
            EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
            Debug.Log("Authored locations built under '" + RootName + "'.");
        }

        static void BuildLumberCamp(
            ProceduralTerrainWorld world,
            TerrainPack pack,
            TerrainPointDefinition house,
            TerrainPointDefinition logPile,
            TerrainPointDefinition campfire,
            TerrainPointDefinition lantern,
            TerrainPointDefinition stump)
        {
            var site = FindFlatSite(pack, CampLatitude, CampLongitude, 70f);
            var area = new[]
            {
                new Vector2(-52f, -34f),
                new Vector2(18f, -44f),
                new Vector2(58f, -14f),
                new Vector2(46f, 30f),
                new Vector2(2f, 44f),
                new Vector2(-46f, 28f)
            };

            var placements = new List<TerrainAuthoredPlacement>
            {
                Placement(house, new Vector2(-20f, -6f), 25f, 7.5f),
                Placement(house, new Vector2(14f, 16f), -60f, 7.0f),
                Placement(logPile, new Vector2(2f, -14f), 15f, 0.8f),
                Placement(logPile, new Vector2(9f, 22f), -25f, 0.75f),
                Placement(campfire, new Vector2(-2f, 4f), 0f, 0.5f),
                Placement(lantern, new Vector2(-12f, 2f), 0f, 2.4f)
            };

            var surrounding = new[]
            {
                Rule(stump, 22f, 150f, 0.3f)
            };

            CreateLocation(
                world,
                pack,
                "Lumber Camp",
                site.latitude,
                site.longitude,
                area,
                placements.ToArray(),
                new TerrainAuthoredScatterRule[0],
                surrounding,
                1907);
        }

        static void BuildLavaltrie(
            ProceduralTerrainWorld world,
            TerrainPack pack,
            TerrainPointDefinition house,
            TerrainPointDefinition church,
            TerrainPointDefinition crate,
            TerrainPointDefinition barrel,
            TerrainPointDefinition lantern)
        {
            if (!TryLocal(pack, LavaltrieLatitude, LavaltrieLongitude, out _) ||
                !TryLocal(pack, 45.8740, -73.3000, out var roadStart) ||
                !TryLocal(pack, 45.8920, -73.2640, out var roadEnd))
            {
                Debug.LogError("Lavaltrie does not resolve inside the terrain pack.");
                return;
            }

            var direction = roadEnd - roadStart;
            if (direction.sqrMagnitude < 1f)
                direction = Vector2.right;

            direction.Normalize();
            var normal = new Vector2(-direction.y, direction.x);
            var halfLength = 230f;
            var halfWidth = 55f;

            var area = new[]
            {
                -direction * halfLength - normal * halfWidth,
                direction * (halfLength * 0.35f) - normal * (halfWidth * 1.06f),
                direction * halfLength - normal * halfWidth,
                direction * halfLength + normal * halfWidth,
                direction * (halfLength * 0.35f) + normal * (halfWidth * 1.06f),
                -direction * halfLength + normal * halfWidth
            };

            var placements = new List<TerrainAuthoredPlacement>();
            var slotSpacing = 34f;
            var slots = Mathf.FloorToInt(halfLength * 2f / slotSpacing);

            for (var slot = 0; slot <= slots; slot++)
            {
                var along = -halfLength + slot * slotSpacing;
                if (Mathf.Abs(along) < 30f)
                    continue;

                for (var sideIndex = 0; sideIndex < 2; sideIndex++)
                {
                    if ((slot + sideIndex * 2) % 7 == 3)
                        continue;

                    var side = sideIndex == 0 ? -1f : 1f;
                    var offset = direction * along + normal * (side * 17f);
                    var forward = -normal * side;
                    var yaw = Mathf.Atan2(forward.x, forward.y) * Mathf.Rad2Deg;
                    placements.Add(Placement(house, offset, yaw, 7.5f));
                }
            }

            var churchOffset = normal * 26f;
            placements.Add(Placement(church, churchOffset, Mathf.Atan2(-normal.x, -normal.y) * Mathf.Rad2Deg, 40f));

            for (var slot = 0; slot <= slots; slot += 2)
            {
                var along = -halfLength + slot * slotSpacing;
                var side = slot % 4 == 0 ? 1f : -1f;
                placements.Add(Placement(lantern, direction * along + normal * (side * 9f), 0f, 2.4f));
            }

            var inside = new[]
            {
                Rule(crate, 0f, 0f, 0.03f),
                Rule(barrel, 0f, 0f, 0.02f)
            };

            CreateLocation(
                world,
                pack,
                "Lavaltrie",
                LavaltrieLatitude,
                LavaltrieLongitude,
                area,
                placements.ToArray(),
                inside,
                new TerrainAuthoredScatterRule[0],
                1647);
        }

        static TerrainAuthoredPlacement Placement(
            TerrainPointDefinition definition,
            Vector2 offset,
            float rotationY,
            float height)
        {
            return new TerrainAuthoredPlacement
            {
                definition = definition,
                offset = offset,
                rotationY = rotationY,
                height = height
            };
        }

        static TerrainAuthoredScatterRule Rule(
            TerrainPointDefinition definition,
            float minDistance,
            float maxDistance,
            float density)
        {
            return new TerrainAuthoredScatterRule
            {
                definition = definition,
                minDistance = minDistance,
                maxDistance = maxDistance,
                density = density
            };
        }

        static void CreateLocation(
            ProceduralTerrainWorld world,
            TerrainPack pack,
            string name,
            double latitude,
            double longitude,
            Vector2[] area,
            TerrainAuthoredPlacement[] placements,
            TerrainAuthoredScatterRule[] inside,
            TerrainAuthoredScatterRule[] surrounding,
            int seed)
        {
            var root = GameObject.Find(RootName);
            if (root == null)
                root = new GameObject(RootName);

            var existing = root.transform.Find(name);
            var go = existing != null ? existing.gameObject : new GameObject(name);
            go.transform.SetParent(root.transform, false);

            var container = go.GetComponent<SplineContainer>();
            if (container == null)
                container = go.AddComponent<SplineContainer>();

            if (container.Spline == null || container.Spline.Count < 3)
                container.Spline = BuildClosedSpline(area);

            var location = go.GetComponent<TerrainAuthoredLocation>();
            if (location == null)
                location = go.AddComponent<TerrainAuthoredLocation>();

            location.SetGeographic(latitude, longitude);
            location.SetSeed(seed);
            location.SetContent(placements, inside, surrounding);

            if (TryLocal(pack, latitude, longitude, out var local))
            {
                var worldPosition = world.transform.TransformPoint(new Vector3(local.x, 0f, local.y));
                worldPosition.y = world.SampleWorldHeight(worldPosition.x, worldPosition.z);
                go.transform.position = worldPosition;
            }
            else
            {
                Debug.LogWarning($"Authored location '{name}' is outside the terrain pack.", go);
            }

            location.Prepare(world.transform);
            EditorUtility.SetDirty(go);
            EditorUtility.SetDirty(location);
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

        static (double latitude, double longitude) FindFlatSite(
            TerrainPack pack,
            double latitude,
            double longitude,
            float radius)
        {
            var best = (latitude, longitude);
            var bestRelief = float.MaxValue;

            for (var dz = -3; dz <= 3; dz++)
            {
                for (var dx = -3; dx <= 3; dx++)
                {
                    var candidateLat = latitude + dz * 0.0014;
                    var candidateLon = longitude + dx * 0.0020;
                    if (!TryLocal(pack, candidateLat, candidateLon, out var local))
                        continue;

                    var min = float.PositiveInfinity;
                    var max = float.NegativeInfinity;
                    for (var gz = -2; gz <= 2; gz++)
                    {
                        for (var gx = -2; gx <= 2; gx++)
                        {
                            var height = pack.SampleHeight(
                                local.x + gx * radius * 0.5f,
                                local.y + gz * radius * 0.5f);
                            min = Mathf.Min(min, height);
                            max = Mathf.Max(max, height);
                        }
                    }

                    var relief = max - min;
                    if (relief >= bestRelief)
                        continue;

                    bestRelief = relief;
                    best = (candidateLat, candidateLon);
                }
            }

            return best;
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

        static TerrainPointDefinition LoadPoint(string name)
        {
            return FindDefinition(name, "Assets/_ChasseGalerie/Environment");
        }

        static TerrainPointDefinition LoadProp(string name)
        {
            var prop = FindDefinition(name, "Assets/_ChasseGalerie/Environment/Props");
            return prop != null ? prop : LoadPoint(name);
        }

        static TerrainPointDefinition FindDefinition(string name, string folder)
        {
            var guids = AssetDatabase.FindAssets("t:TerrainPointDefinition " + name, new[] { folder });
            for (var i = 0; i < guids.Length; i++)
            {
                var path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var file = path.Substring(path.LastIndexOf('/') + 1);
                if (file == name + ".asset")
                    return AssetDatabase.LoadAssetAtPath<TerrainPointDefinition>(path);
            }

            return null;
        }
    }
}

