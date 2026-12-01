using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChasseGalerie.ProceduralTerrain
{
    public sealed class TerrainPointRenderer
    {
        sealed class DefinitionBatch
        {
            public TerrainPointDefinition Definition;
            public Material NearMaterial;
            public Material ImpostorMaterial;
            public bool OwnsNearMaterial;
            public readonly List<Matrix4x4> NearMatrices = new List<Matrix4x4>();
            public readonly List<Matrix4x4> MidMatrices = new List<Matrix4x4>();
            public readonly List<Matrix4x4> ImpostorMatrices = new List<Matrix4x4>();
            public Bounds NearBounds;
            public Bounds MidBounds;
            public Bounds ImpostorBounds;
            public bool HasNear;
            public bool HasMid;
            public bool HasImpostor;
        }

        readonly Dictionary<TerrainPointDefinition, DefinitionBatch> _batches =
            new Dictionary<TerrainPointDefinition, DefinitionBatch>();

        readonly Shader _impostorShader;
        readonly int _layer;
        readonly List<DefinitionBatch> _batchList = new List<DefinitionBatch>();
        readonly List<TerrainPoint> _litPoints = new List<TerrainPoint>();
        readonly TerrainPointLightPool _lightPool;
        readonly float _pointLightDistanceSq;
        Mesh _impostorQuad;

        public TerrainPointRenderer(Shader impostorShader, int layer, int maxPointLights, float pointLightDistance)
        {
            _impostorShader = impostorShader;
            _layer = layer;
            _impostorQuad = CreateImpostorQuad();
            _lightPool = new TerrainPointLightPool(maxPointLights);
            _pointLightDistanceSq = pointLightDistance * pointLightDistance;
        }

        public void Render(Camera camera, Plane[] planes, IReadOnlyList<TerrainTile> tiles, float meshRenderDistance)
        {
            _litPoints.Clear();

            if (camera == null)
            {
                _lightPool.Begin();
                _lightPool.End();
                return;
            }

            ClearBatches();
            var impostorDistanceSq = meshRenderDistance * meshRenderDistance;
            var cameraPosition = camera.transform.position;

            for (var tileIndex = 0; tileIndex < tiles.Count; tileIndex++)
            {
                var tile = tiles[tileIndex];
                if (tile == null || !tile.IsVisible || !tile.HasMesh || tile.Points.Count == 0)
                    continue;

                var cells = tile.PointGrid.Cells;

                for (var cellIndex = 0; cellIndex < cells.Count; cellIndex++)
                {
                    var cell = cells[cellIndex];
                    if (!cell.HasBounds || cell.Occluded)
                        continue;

                    if (!GeometryUtility.TestPlanesAABB(planes, cell.WorldBounds))
                        continue;

                    for (var pointIndex = 0; pointIndex < cell.PointIndices.Count; pointIndex++)
                    {
                        var point = tile.Points[cell.PointIndices[pointIndex]];
                        var definition = point.Definition;
                        if (definition == null || definition.Mesh == null)
                            continue;

                        var batch = GetBatch(definition);
                        var pointDistanceSq = (point.Position - cameraPosition).sqrMagnitude;
                        var useImpostor = pointDistanceSq > impostorDistanceSq &&
                                          definition.HasImpostor &&
                                          _impostorShader != null;
                        var midDistanceSq = definition.MidDistance * definition.MidDistance;
                        var useMid = !useImpostor && definition.MidMesh != null && pointDistanceSq > midDistanceSq;

                        if (useImpostor)
                        {
                            batch.ImpostorMatrices.Add(point.GetMatrix());
                            var bounds = point.GetImpostorBounds();
                            if (!batch.HasImpostor)
                            {
                                batch.ImpostorBounds = bounds;
                                batch.HasImpostor = true;
                            }
                            else
                            {
                                batch.ImpostorBounds.Encapsulate(bounds);
                            }
                        }
                        else if (useMid)
                        {
                            batch.MidMatrices.Add(point.GetMatrix());
                            var bounds = point.GetWorldBounds();
                            if (!batch.HasMid)
                            {
                                batch.MidBounds = bounds;
                                batch.HasMid = true;
                            }
                            else
                            {
                                batch.MidBounds.Encapsulate(bounds);
                            }
                        }
                        else
                        {
                            batch.NearMatrices.Add(point.GetMatrix());
                            var bounds = point.GetWorldBounds();
                            if (!batch.HasNear)
                            {
                                batch.NearBounds = bounds;
                                batch.HasNear = true;
                            }
                            else
                            {
                                batch.NearBounds.Encapsulate(bounds);
                            }

                            if (definition.LightAttachments.Count > 0 &&
                                pointDistanceSq <= _pointLightDistanceSq)
                            {
                                _litPoints.Add(point);
                            }
                        }
                    }
                }
            }

            UpdatePointLights(cameraPosition);

            for (var i = 0; i < _batchList.Count; i++)
            {
                var batch = _batchList[i];
                if (batch.HasNear && batch.NearMatrices.Count > 0)
                {
                    var material = batch.NearMaterial != null ? batch.NearMaterial : EnsureNearMaterial(batch);
                    if (material != null)
                    {
                        var renderParams = new RenderParams(material)
                        {
                            camera = camera,
                            worldBounds = batch.NearBounds,
                            shadowCastingMode = ShadowCastingMode.On,
                            receiveShadows = true,
                            layer = _layer
                        };
                        Graphics.RenderMeshInstanced(
                            renderParams,
                            batch.Definition.Mesh,
                            0,
                            batch.NearMatrices,
                            batch.NearMatrices.Count,
                            0);
                    }
                }

                if (batch.HasMid && batch.MidMatrices.Count > 0)
                {
                    var material = batch.NearMaterial != null ? batch.NearMaterial : EnsureNearMaterial(batch);
                    if (material != null)
                    {
                        var renderParams = new RenderParams(material)
                        {
                            camera = camera,
                            worldBounds = batch.MidBounds,
                            shadowCastingMode = ShadowCastingMode.On,
                            receiveShadows = true,
                            layer = _layer
                        };
                        Graphics.RenderMeshInstanced(
                            renderParams,
                            batch.Definition.MidMesh,
                            0,
                            batch.MidMatrices,
                            batch.MidMatrices.Count,
                            0);
                    }
                }

                if (batch.HasImpostor && batch.ImpostorMatrices.Count > 0 && batch.Definition.HasImpostor)
                {
                    var material = EnsureImpostorMaterial(batch);
                    if (material != null)
                    {
                        var renderParams = new RenderParams(material)
                        {
                            camera = camera,
                            worldBounds = batch.ImpostorBounds,
                            shadowCastingMode = ShadowCastingMode.Off,
                            receiveShadows = false,
                            layer = _layer
                        };
                        Graphics.RenderMeshInstanced(
                            renderParams,
                            _impostorQuad,
                            0,
                            batch.ImpostorMatrices,
                            batch.ImpostorMatrices.Count,
                            0);
                    }
                }
            }
        }

        void UpdatePointLights(Vector3 cameraPosition)
        {
            _lightPool.Begin();

            if (_litPoints.Count > 1)
            {
                _litPoints.Sort((a, b) =>
                {
                    var aDistance = (a.Position - cameraPosition).sqrMagnitude;
                    var bDistance = (b.Position - cameraPosition).sqrMagnitude;
                    return aDistance.CompareTo(bDistance);
                });
            }

            for (var i = 0; i < _litPoints.Count; i++)
            {
                var point = _litPoints[i];
                var attachments = point.Definition.LightAttachments;
                for (var attachmentIndex = 0; attachmentIndex < attachments.Count; attachmentIndex++)
                    _lightPool.Add(point, attachments[attachmentIndex]);
            }

            _lightPool.End();
        }

        DefinitionBatch GetBatch(TerrainPointDefinition definition)
        {
            if (_batches.TryGetValue(definition, out var batch))
                return batch;

            batch = new DefinitionBatch { Definition = definition };
            _batches.Add(definition, batch);
            _batchList.Add(batch);
            return batch;
        }

        void ClearBatches()
        {
            for (var i = 0; i < _batchList.Count; i++)
            {
                var batch = _batchList[i];
                batch.NearMatrices.Clear();
                batch.MidMatrices.Clear();
                batch.ImpostorMatrices.Clear();
                batch.HasNear = false;
                batch.HasMid = false;
                batch.HasImpostor = false;
            }
        }

        Material EnsureNearMaterial(DefinitionBatch batch)
        {
            if (batch.Definition.Material != null)
            {
                batch.NearMaterial = batch.Definition.Material;
                return batch.NearMaterial;
            }

            if (batch.NearMaterial != null)
                return batch.NearMaterial;

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");

            if (shader == null)
                return null;

            var material = new Material(shader)
            {
                name = $"Point {batch.Definition.name}",
                enableInstancing = true,
                hideFlags = HideFlags.DontSave
            };

            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", TerrainPointColors.GetColor(batch.Definition.Type));
            else if (material.HasProperty("_Color"))
                material.SetColor("_Color", TerrainPointColors.GetColor(batch.Definition.Type));

            batch.NearMaterial = material;
            batch.OwnsNearMaterial = true;
            return material;
        }

        Material EnsureImpostorMaterial(DefinitionBatch batch)
        {
            if (batch.ImpostorMaterial != null)
                return batch.ImpostorMaterial;

            if (_impostorShader == null || batch.Definition.ImpostorTexture == null)
                return null;

            var material = new Material(_impostorShader)
            {
                name = $"Impostor {batch.Definition.name}",
                enableInstancing = true,
                hideFlags = HideFlags.DontSave
            };

            material.SetTexture("_BaseMap", batch.Definition.ImpostorTexture);
            material.SetTexture("_EmissionMap", batch.Definition.ImpostorEmissionTexture);
            material.SetVector("_ImpostorSize", batch.Definition.ImpostorSize);
            material.SetColor("_Color", Color.white);
            batch.ImpostorMaterial = material;
            return material;
        }

        static Mesh CreateImpostorQuad()
        {
            var mesh = new Mesh
            {
                name = "Terrain Impostor Quad",
                hideFlags = HideFlags.DontSave
            };

            mesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, 0f),
                new Vector3(0.5f, 0f, 0f),
                new Vector3(0.5f, 1f, 0f),
                new Vector3(-0.5f, 1f, 0f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.bounds = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(1f, 1f, 0.1f));
            return mesh;
        }

        public void Dispose()
        {
            for (var i = 0; i < _batchList.Count; i++)
            {
                var batch = _batchList[i];
                if (batch.OwnsNearMaterial && batch.NearMaterial != null)
                    DestroyObject(batch.NearMaterial);

                if (batch.ImpostorMaterial != null)
                    DestroyObject(batch.ImpostorMaterial);
            }

            if (_impostorQuad != null)
            {
                DestroyObject(_impostorQuad);
                _impostorQuad = null;
            }

            _lightPool?.Dispose();
            _batches.Clear();
            _batchList.Clear();
        }

        static void DestroyObject(Object obj)
        {
            if (obj == null)
                return;

            if (Application.isPlaying)
                Object.Destroy(obj);
            else
                Object.DestroyImmediate(obj);
        }
    }
}
