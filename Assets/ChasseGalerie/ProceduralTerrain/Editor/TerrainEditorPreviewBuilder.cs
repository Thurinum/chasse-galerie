using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChasseGalerie.ProceduralTerrain.Editor
{
    [InitializeOnLoad]
    public static class TerrainEditorPreviewBuilder
    {
        public const string PreviewRootName = "[Procedural Terrain Preview]";

        static readonly List<TerrainTile> Tiles = new List<TerrainTile>();
        static readonly List<UnityEngine.Object> OwnedObjects = new List<UnityEngine.Object>();
        static GameObject _root;

        static TerrainEditorPreviewBuilder()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("Tools/Procedural Terrain/Generate Editor Preview")]
        public static void GenerateFromSelection()
        {
            var world = Selection.activeGameObject != null
                ? Selection.activeGameObject.GetComponent<ProceduralTerrainWorld>()
                : null;

            if (world == null)
                world = UnityEngine.Object.FindFirstObjectByType<ProceduralTerrainWorld>();

            if (world == null)
            {
                Debug.LogWarning("Procedural terrain: no ProceduralTerrainWorld found in the open scene.");
                return;
            }

            Generate(world);
        }

        [MenuItem("Tools/Procedural Terrain/Clear Editor Preview")]
        public static void ClearAll()
        {
            for (var i = 0; i < Tiles.Count; i++)
            {
                if (Tiles[i] != null)
                    Tiles[i].Dispose();
            }

            Tiles.Clear();

            for (var i = 0; i < OwnedObjects.Count; i++)
            {
                if (OwnedObjects[i] != null)
                    UnityEngine.Object.DestroyImmediate(OwnedObjects[i]);
            }

            OwnedObjects.Clear();

            if (_root != null)
                UnityEngine.Object.DestroyImmediate(_root);

            _root = null;

            var objects = Resources.FindObjectsOfTypeAll<GameObject>();
            for (var i = 0; i < objects.Length; i++)
            {
                var candidate = objects[i];
                if (candidate == null || candidate.name != PreviewRootName || EditorUtility.IsPersistent(candidate))
                    continue;

                UnityEngine.Object.DestroyImmediate(candidate);
            }
        }

        public static void Generate(ProceduralTerrainWorld world)
        {
            if (world == null)
                return;

            if (EditorApplication.isPlaying || Application.isPlaying)
            {
                Debug.LogWarning("Procedural terrain: editor preview can only be generated outside Play Mode.");
                return;
            }

            ClearAll();

            var radius = Mathf.Clamp(world.editorPreviewRadius, 1, 6);
            var resolution = Mathf.Clamp(world.editorPreviewResolution, 8, 128);
            var tileSize = world.tileSize;
            var skirtDepth = Mathf.Max(0.5f, tileSize * 0.025f);
            var center = ResolveCenter(world);
            var centerX = Mathf.FloorToInt(center.x / tileSize);
            var centerZ = Mathf.FloorToInt(center.z / tileSize);

            var heightField = new TerrainHeightField(
                world.seed,
                world.heightFrequency,
                world.heightAmplitude,
                world.baseHeight,
                world.heightOctaves,
                world.heightLacunarity,
                world.heightPersistence,
                world.ridgeStrength,
                world.warpStrength);

            Shader.SetGlobalVector("_TerrainHeightRange", new Vector4(heightField.MinHeight, heightField.MaxHeight, 0f, 0f));

            _root = new GameObject(PreviewRootName) { hideFlags = HideFlags.DontSave };
            _root.layer = world.gameObject.layer;

            var material = world.terrainMaterial;
            if (material == null)
            {
                var shader = Shader.Find("ChasseGalerie/Procedural/Terrain");
                if (shader != null)
                {
                    material = new Material(shader)
                    {
                        name = "Procedural Terrain Preview Material",
                        hideFlags = HideFlags.DontSave
                    };
                    OwnedObjects.Add(material);
                }
            }

            var tessellator = world.tessellator != null
                ? world.tessellator
                : Resources.Load<ComputeShader>("TerrainTessellator");

            if (tessellator == null || material == null)
            {
                Debug.LogError("Procedural terrain: editor preview needs a terrain material and the tessellator compute shader.");
                ClearAll();
                return;
            }

            var meshBuilder = new TerrainMeshBuilder(tessellator, 1);
            var palette = world.palette;
            var generator = world.editorPreviewPoints && palette != null
                ? new TerrainPointGenerator(
                    palette,
                    world.pointsPerTile,
                    tileSize,
                    world.seed,
                    world.clearTreesAroundBuildings,
                    2f)
                : null;

            var pointBatches = new Dictionary<TerrainPointDefinition, List<CombineInstance>>();

            try
            {
                for (var z = -radius; z <= radius; z++)
                {
                    for (var x = -radius; x <= radius; x++)
                    {
                        var coordinate = new Vector2Int(centerX + x, centerZ + z);
                        var tile = TerrainTile.Create(coordinate, tileSize, _root.transform, material);
                        tile.GameObject.hideFlags = HideFlags.DontSave;
                        tile.GameObject.layer = _root.layer;

                        var heightMap = TerrainHeightMap.Build(heightField, coordinate, tileSize, world.heightMapSegments);
                        tile.SetHeightMap(heightMap, tileSize, skirtDepth);
                        tile.SetVisuals(TerrainTileVisuals.Create(coordinate, world.seed));

                        var tileResolution = Mathf.Clamp(resolution, 4, heightMap.Segments);
                        var mesh = meshBuilder.BuildSynchronous(tile, tileResolution);
                        if (mesh != null)
                        {
                            tile.AssignMesh(mesh, tileResolution);
                            tile.SetVisible(true);
                        }

                        Tiles.Add(tile);

                        if (generator == null)
                            continue;

                        var points = generator.Generate(coordinate, heightMap, skirtDepth);
                        for (var i = 0; i < points.Count; i++)
                        {
                            var point = points[i];
                            if (!pointBatches.TryGetValue(point.Definition, out var batch))
                            {
                                batch = new List<CombineInstance>();
                                pointBatches.Add(point.Definition, batch);
                            }

                            batch.Add(new CombineInstance
                            {
                                mesh = point.Definition.Mesh,
                                transform = point.GetMatrix(),
                                subMeshIndex = 0
                            });
                        }
                    }
                }

                BuildPointPreviews(pointBatches);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                ClearAll();
                return;
            }

            meshBuilder.Dispose();
            SceneView.RepaintAll();
            Debug.Log($"Procedural terrain: editor preview generated around {center} with {Tiles.Count} tiles.");
        }

        static void BuildPointPreviews(Dictionary<TerrainPointDefinition, List<CombineInstance>> pointBatches)
        {
            foreach (var pair in pointBatches)
            {
                var definition = pair.Key;
                var instances = pair.Value;
                if (definition == null || definition.Mesh == null || instances.Count == 0)
                    continue;

                var material = definition.Material;
                if (material == null)
                {
                    var shader = Shader.Find("Universal Render Pipeline/Lit");
                    if (shader == null)
                        shader = Shader.Find("Standard");
                    if (shader == null)
                        continue;

                    material = new Material(shader)
                    {
                        name = $"Preview {definition.name}",
                        hideFlags = HideFlags.DontSave
                    };

                    if (material.HasProperty("_BaseColor"))
                        material.SetColor("_BaseColor", TerrainPointColors.GetColor(definition.Type));
                    else if (material.HasProperty("_Color"))
                        material.SetColor("_Color", TerrainPointColors.GetColor(definition.Type));

                    OwnedObjects.Add(material);
                }

                var pointsObject = new GameObject($"Preview Points - {definition.name}")
                {
                    hideFlags = HideFlags.DontSave,
                    layer = _root.layer
                };
                pointsObject.transform.SetParent(_root.transform, false);

                if (!definition.Mesh.isReadable)
                {
                    for (var i = 0; i < instances.Count; i++)
                    {
                        var instance = instances[i];
                        var pointObject = new GameObject(definition.name) { hideFlags = HideFlags.DontSave };
                        pointObject.transform.SetParent(pointsObject.transform, false);
                        var position = instance.transform.GetColumn(3);
                        pointObject.transform.SetPositionAndRotation(
                            new Vector3(position.x, position.y, position.z),
                            instance.transform.rotation);
                        pointObject.transform.localScale = instance.transform.lossyScale;

                        var pointFilter = pointObject.AddComponent<MeshFilter>();
                        pointFilter.sharedMesh = definition.Mesh;
                        var renderer = pointObject.AddComponent<MeshRenderer>();
                        renderer.sharedMaterial = material;
                        renderer.shadowCastingMode = ShadowCastingMode.On;
                        renderer.receiveShadows = true;
                    }

                    continue;
                }

                var combined = new Mesh
                {
                    name = $"Preview {definition.name}",
                    hideFlags = HideFlags.DontSave,
                    indexFormat = IndexFormat.UInt32
                };
                combined.CombineMeshes(instances.ToArray(), true, true);
                combined.RecalculateBounds();

                var combinedFilter = pointsObject.AddComponent<MeshFilter>();
                combinedFilter.sharedMesh = combined;
                var meshRenderer = pointsObject.AddComponent<MeshRenderer>();
                meshRenderer.sharedMaterial = material;
                meshRenderer.shadowCastingMode = ShadowCastingMode.On;
                meshRenderer.receiveShadows = true;
                OwnedObjects.Add(combined);
            }
        }

        static Vector3 ResolveCenter(ProceduralTerrainWorld world)
        {
            if (world.viewer != null)
                return world.viewer.position;

            var camera = Camera.main;
            if (camera != null)
                return camera.transform.position;

            return world.transform.position;
        }

        static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.EnteredEditMode)
                ClearAll();
        }
    }
}
