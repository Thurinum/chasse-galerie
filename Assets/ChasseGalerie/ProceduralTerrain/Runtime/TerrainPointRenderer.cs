using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChasseGalerie.ProceduralTerrain
{
    public sealed class TerrainPointRenderer
    {
        public const int MaxFakeLights = 32;

        sealed class DefinitionBatch
        {
            public TerrainPointDefinition Definition;
            public Material[] NearMaterials;
            public bool[] OwnsNearMaterial;
            public Material ImpostorMaterial;
            public List<Matrix4x4>[] LodMatrices;
            public Bounds[] LodBounds;
            public bool[] HasLod;
            public readonly List<Matrix4x4> ImpostorMatrices = new List<Matrix4x4>();
            public Bounds ImpostorBounds;
            public bool HasImpostor;
        }

        static readonly int FakeLightCountId = Shader.PropertyToID("_FakeLightCount");
        static readonly int FakeLightPositionRadiusId = Shader.PropertyToID("_FakeLightPositionRadius");
        static readonly int FakeLightColorId = Shader.PropertyToID("_FakeLightColor");
        static readonly int FakeLightDirectionId = Shader.PropertyToID("_FakeLightDirection");

        readonly Dictionary<TerrainPointDefinition, DefinitionBatch> _batches =
            new Dictionary<TerrainPointDefinition, DefinitionBatch>();

        readonly Shader _impostorShader;
        readonly int _layer;
        readonly List<DefinitionBatch> _batchList = new List<DefinitionBatch>();
        readonly List<TerrainLightPool> _fakeLights = new List<TerrainLightPool>();
        readonly Vector4[] _fakeLightPositionRadius = new Vector4[MaxFakeLights];
        readonly Vector4[] _fakeLightColor = new Vector4[MaxFakeLights];
        readonly Vector4[] _fakeLightDirection = new Vector4[MaxFakeLights];
        readonly Comparison<TerrainLightPool> _distanceComparison;
        readonly float _lightDistanceSq;
        Vector3 _sortCameraPosition;
        Mesh _impostorQuad;

        public TerrainPointRenderer(Shader impostorShader, int layer, float lightDistance)
        {
            _impostorShader = impostorShader;
            _layer = layer;
            _impostorQuad = CreateImpostorQuad();
            _lightDistanceSq = lightDistance * lightDistance;
            _distanceComparison = CompareByDistance;
        }

        public IReadOnlyList<TerrainLightPool> LightPools => _fakeLights;

        public void Render(
            Camera camera,
            Plane[] planes,
            IReadOnlyList<TerrainTile> tiles,
            float meshRenderDistance,
            bool ignoreCulling = false)
        {
            if (camera == null)
            {
                return;
            }

            ClearBatches();
            _fakeLights.Clear();
            var distanceSq = meshRenderDistance * meshRenderDistance;
            var cameraPosition = camera.transform.position;

            for (var tileIndex = 0; tileIndex < tiles.Count; tileIndex++)
            {
                var tile = tiles[tileIndex];
                if (tile == null || !tile.HasMesh || tile.Points.Count == 0)
                    continue;

                if (!ignoreCulling && !tile.FrustumVisible)
                    continue;

                var tileOccluded = !ignoreCulling && tile.Occluded;
                if (tileOccluded && !tile.HasOcclusionExemptPoints)
                    continue;

                var tileDistanceSq = (tile.WorldBounds.center - cameraPosition).sqrMagnitude;
                var useTileImpostors = tileDistanceSq > distanceSq;
                var cells = tile.PointGrid.Cells;

                for (var cellIndex = 0; cellIndex < cells.Count; cellIndex++)
                {
                    var cell = cells[cellIndex];
                    if (!cell.HasBounds)
                        continue;

                    if (!GeometryUtility.TestPlanesAABB(planes, cell.WorldBounds))
                        continue;

                    for (var pointIndex = 0; pointIndex < cell.PointIndices.Count; pointIndex++)
                    {
                        var point = tile.Points[cell.PointIndices[pointIndex]];
                        var definition = point.Definition;
                        if (definition == null || definition.BaseMesh == null)
                            continue;

                        if (!ignoreCulling && !definition.IgnoresOcclusion && (tileOccluded || cell.Occluded))
                            continue;

                        var batch = GetBatch(definition);
                        var pointDistanceSq = (point.Position - cameraPosition).sqrMagnitude;
                        var maxDistance = definition.MaxRenderDistance;
                        if (maxDistance > 0f && pointDistanceSq > maxDistance * maxDistance)
                            continue;

                        var viewerClear = definition.ViewerClearRadius;
                        if (viewerClear > 0f)
                        {
                            var clearX = point.Position.x - cameraPosition.x;
                            var clearZ = point.Position.z - cameraPosition.z;
                            if (clearX * clearX + clearZ * clearZ < viewerClear * viewerClear)
                                continue;
                        }

                        if (definition.DistanceFalloffEnd > definition.DistanceFalloffStart &&
                            pointDistanceSq > definition.DistanceFalloffStart * definition.DistanceFalloffStart)
                        {
                            var distance = Mathf.Sqrt(pointDistanceSq);
                            var falloff = Mathf.InverseLerp(
                                definition.DistanceFalloffStart,
                                definition.DistanceFalloffEnd,
                                distance);
                            var keep = Mathf.Lerp(1f, definition.DistanceFalloffMin, falloff);
                            if (keep < 1f)
                            {
                                var hash = DeterministicRandom.Hash(
                                    Mathf.RoundToInt(point.Position.x * 8f),
                                    Mathf.RoundToInt(point.Position.z * 8f),
                                    0x51ED2701u);
                                if ((hash & 0xFFFFu) * (1f / 65535f) > keep)
                                    continue;
                            }
                        }

                        var useImpostor = useTileImpostors && definition.UseImpostor;
                        var lod = 0;

                        if (definition.LodCount > 1)
                        {
                            lod = -1;
                            for (var lodIndex = 0; lodIndex < definition.LodCount; lodIndex++)
                            {
                                var distance = definition.GetLodDistance(lodIndex);
                                if (distance <= 0f || pointDistanceSq <= distance * distance)
                                {
                                    lod = lodIndex;
                                    break;
                                }
                            }

                            useImpostor = lod < 0 && definition.UseImpostor;
                            if (lod < 0)
                                lod = definition.LodCount - 1;
                        }

                        if (useImpostor && definition.HasImpostor && _impostorShader != null)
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

                            continue;
                        }

                        if (lod >= batch.LodMatrices.Length)
                            lod = batch.LodMatrices.Length - 1;

                        batch.LodMatrices[lod].Add(point.GetMatrix());
                        var pointBounds = point.GetWorldBounds();
                        if (!batch.HasLod[lod])
                        {
                            batch.LodBounds[lod] = pointBounds;
                            batch.HasLod[lod] = true;
                        }
                        else
                        {
                            batch.LodBounds[lod].Encapsulate(pointBounds);
                        }

                        if (definition.LightAttachments.Count > 0 &&
                            pointDistanceSq <= _lightDistanceSq)
                        {
                            AddFakeLights(point, definition);
                        }
                    }
                }
            }

            UploadFakeLights(cameraPosition);

            for (var i = 0; i < _batchList.Count; i++)
                DrawBatch(camera, _batchList[i]);
        }

        void DrawBatch(Camera camera, DefinitionBatch batch)
        {
            var definition = batch.Definition;

            for (var lod = 0; lod < batch.LodMatrices.Length; lod++)
            {
                var matrices = batch.LodMatrices[lod];
                if (!batch.HasLod[lod] || matrices.Count == 0)
                    continue;

                var mesh = definition.GetLodMesh(lod);
                if (mesh == null)
                    continue;

                var subMeshCount = Mathf.Min(mesh.subMeshCount, batch.NearMaterials.Length);
                for (var subMesh = 0; subMesh < subMeshCount; subMesh++)
                {
                    var material = ResolveNearMaterial(batch, lod, subMesh);
                    if (material == null)
                        continue;

                    var renderParams = new RenderParams(material)
                    {
                        camera = camera,
                        worldBounds = batch.LodBounds[lod],
                        shadowCastingMode = definition.CastsShadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
                        receiveShadows = true,
                        layer = _layer
                    };

                    Graphics.RenderMeshInstanced(
                        renderParams,
                        mesh,
                        subMesh,
                        matrices,
                        matrices.Count,
                        0);
                }
            }

            if (batch.HasImpostor && batch.ImpostorMatrices.Count > 0 && definition.HasImpostor)
            {
                var material = EnsureImpostorMaterial(batch);
                if (material == null)
                    return;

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

        void AddFakeLights(in TerrainPoint point, TerrainPointDefinition definition)
        {
            var attachments = definition.LightAttachments;
            var horizontalScale = Mathf.Max(Mathf.Abs(point.Scale.x), Mathf.Abs(point.Scale.z));
            var isBuilding = definition.Type == TerrainPointType.Building;

            for (var i = 0; i < attachments.Count; i++)
            {
                var attachment = attachments[i];
                if (attachment.intensity <= 0f || attachment.range <= 0f)
                    continue;

                var worldPosition = point.Position + point.Rotation * Vector3.Scale(attachment.localPosition, point.Scale);
                var radius = attachment.range * Mathf.Max(0.001f, horizontalScale) * 0.35f;
                var color = attachment.color * (attachment.intensity * 0.08f);
                var direction = isBuilding
                    ? ResolveLightDirection(point, definition, attachment)
                    : Vector2.zero;

                _fakeLights.Add(new TerrainLightPool(worldPosition, radius, color, direction));
            }
        }

        void UploadFakeLights(Vector3 cameraPosition)
        {
            _sortCameraPosition = cameraPosition;
            if (_fakeLights.Count > 1)
                _fakeLights.Sort(_distanceComparison);

            var count = Mathf.Min(_fakeLights.Count, MaxFakeLights);
            for (var i = 0; i < MaxFakeLights; i++)
            {
                if (i < count)
                {
                    var light = _fakeLights[i];
                    _fakeLightPositionRadius[i] = new Vector4(
                        light.Position.x,
                        light.Position.y,
                        light.Position.z,
                        light.Radius);
                    _fakeLightColor[i] = new Vector4(
                        light.Color.r,
                        light.Color.g,
                        light.Color.b,
                        light.Color.a);
                    _fakeLightDirection[i] = new Vector4(
                        light.Direction.x,
                        0f,
                        light.Direction.y,
                        0f);
                }
                else
                {
                    _fakeLightPositionRadius[i] = Vector4.zero;
                    _fakeLightColor[i] = Vector4.zero;
                    _fakeLightDirection[i] = Vector4.zero;
                }
            }

            Shader.SetGlobalFloat(FakeLightCountId, count);
            Shader.SetGlobalVectorArray(FakeLightPositionRadiusId, _fakeLightPositionRadius);
            Shader.SetGlobalVectorArray(FakeLightColorId, _fakeLightColor);
            Shader.SetGlobalVectorArray(FakeLightDirectionId, _fakeLightDirection);
        }

        int CompareByDistance(TerrainLightPool a, TerrainLightPool b)
        {
            var aDistance = (a.Position - _sortCameraPosition).sqrMagnitude;
            var bDistance = (b.Position - _sortCameraPosition).sqrMagnitude;
            return aDistance.CompareTo(bDistance);
        }

        static Vector2 ResolveLightDirection(
            in TerrainPoint point,
            TerrainPointDefinition definition,
            in TerrainPointLightAttachment attachment)
        {
            var mesh = definition.BaseMesh;
            if (mesh == null)
                return Vector2.zero;

            var local = attachment.localPosition;
            var extents = mesh.bounds.extents;
            var sideX = extents.x > 0.001f ? Mathf.Abs(local.x) / extents.x : 0f;
            var sideZ = extents.z > 0.001f ? Mathf.Abs(local.z) / extents.z : 0f;
            var normal = sideX > sideZ
                ? new Vector3(local.x < 0f ? -1f : 1f, 0f, 0f)
                : new Vector3(0f, 0f, local.z < 0f ? -1f : 1f);

            var world = point.Rotation * normal;
            var flat = new Vector2(world.x, world.z);
            return flat.sqrMagnitude > 0.0001f ? flat.normalized : Vector2.zero;
        }

        DefinitionBatch GetBatch(TerrainPointDefinition definition)
        {
            if (_batches.TryGetValue(definition, out var batch))
                return batch;

            var lodCount = Mathf.Max(1, definition.LodCount);
            var subMeshCount = Mathf.Max(1, SubMeshCount(definition));
            batch = new DefinitionBatch
            {
                Definition = definition,
                LodMatrices = new List<Matrix4x4>[lodCount],
                LodBounds = new Bounds[lodCount],
                HasLod = new bool[lodCount],
                NearMaterials = new Material[subMeshCount],
                OwnsNearMaterial = new bool[subMeshCount]
            };

            for (var i = 0; i < lodCount; i++)
                batch.LodMatrices[i] = new List<Matrix4x4>();

            _batches.Add(definition, batch);
            _batchList.Add(batch);
            return batch;
        }

        static int SubMeshCount(TerrainPointDefinition definition)
        {
            var count = 0;
            for (var i = 0; i < definition.LodCount; i++)
            {
                var mesh = definition.GetLodMesh(i);
                if (mesh != null)
                    count = Mathf.Max(count, mesh.subMeshCount);
            }

            if (count == 0 && definition.BaseMesh != null)
                count = definition.BaseMesh.subMeshCount;

            return count;
        }

        void ClearBatches()
        {
            for (var i = 0; i < _batchList.Count; i++)
            {
                var batch = _batchList[i];
                for (var lod = 0; lod < batch.LodMatrices.Length; lod++)
                {
                    batch.LodMatrices[lod].Clear();
                    batch.HasLod[lod] = false;
                }

                batch.ImpostorMatrices.Clear();
                batch.HasImpostor = false;
            }
        }

        Material ResolveNearMaterial(DefinitionBatch batch, int lod, int subMesh)
        {
            var definition = batch.Definition;
            var material = definition.GetMaterial(lod, subMesh);
            if (material != null)
                return material;

            material = definition.GetMaterial(subMesh);
            if (material != null)
                return material;

            if (subMesh >= 0 && subMesh < batch.NearMaterials.Length && batch.NearMaterials[subMesh] != null)
                return batch.NearMaterials[subMesh];

            if (material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null)
                    shader = Shader.Find("Standard");

                if (shader == null)
                    return null;

                material = new Material(shader)
                {
                    name = $"Point {definition.name}",
                    enableInstancing = true,
                    hideFlags = HideFlags.DontSave
                };

                if (material.HasProperty("_BaseColor"))
                    material.SetColor("_BaseColor", TerrainPointColors.GetColor(definition.Type));
                else if (material.HasProperty("_Color"))
                    material.SetColor("_Color", TerrainPointColors.GetColor(definition.Type));

                if (subMesh >= 0 && subMesh < batch.OwnsNearMaterial.Length)
                    batch.OwnsNearMaterial[subMesh] = true;
            }

            if (subMesh >= 0 && subMesh < batch.NearMaterials.Length)
                batch.NearMaterials[subMesh] = material;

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
            var normalMap = batch.Definition.ImpostorNormalTexture;
            if (normalMap != null)
                material.SetTexture("_NormalMap", normalMap);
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
                for (var subMesh = 0; subMesh < batch.NearMaterials.Length; subMesh++)
                {
                    if (batch.OwnsNearMaterial[subMesh] && batch.NearMaterials[subMesh] != null)
                        DestroyObject(batch.NearMaterials[subMesh]);
                }

                if (batch.ImpostorMaterial != null)
                    DestroyObject(batch.ImpostorMaterial);
            }

            if (_impostorQuad != null)
            {
                DestroyObject(_impostorQuad);
                _impostorQuad = null;
            }

            Shader.SetGlobalFloat(FakeLightCountId, 0f);
            _batches.Clear();
            _batchList.Clear();
        }

        static void DestroyObject(UnityEngine.Object obj)
        {
            if (obj == null)
                return;

            if (Application.isPlaying)
                UnityEngine.Object.Destroy(obj);
            else
                UnityEngine.Object.DestroyImmediate(obj);
        }
    }
}
