using System.Collections.Generic;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    public sealed class TerrainDemoRuntimeData
    {
        readonly List<Object> _owned = new List<Object>();

        public TerrainPointPalette Palette { get; private set; }

        public static TerrainDemoRuntimeData Create()
        {
            var data = new TerrainDemoRuntimeData();
            var palette = data.CreateOwned<TerrainPointPalette>();
            palette.name = "Runtime Terrain Point Palette";
            palette.EnsureAllTypes();
            palette.NormalizeProbabilities();

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");

            var treeMesh = data.Own(TerrainDemoMeshFactory.CreateTreeMesh());
            var rockMesh = data.Own(TerrainDemoMeshFactory.CreateRockMesh());
            var obstacleMesh = data.Own(TerrainDemoMeshFactory.CreateObstacleMesh());
            var treeMaterial = data.CreateMaterial(shader, "Tree", TerrainPointColors.GetColor(TerrainPointType.Tree));
            var rockMaterial = data.CreateMaterial(shader, "Rock", TerrainPointColors.GetColor(TerrainPointType.Rock));
            var buildingMaterial = data.CreateMaterial(shader, "Building", TerrainPointColors.GetColor(TerrainPointType.Building));
            var obstacleMaterial = data.CreateMaterial(shader, "Obstacle", TerrainPointColors.GetColor(TerrainPointType.Obstacle));

            var tree = data.CreateDefinition(
                "Runtime Tree",
                TerrainPointType.Tree,
                treeMesh,
                treeMaterial,
                new Vector3(0.7f, 0.85f, 0.7f),
                new Vector3(1.25f, 1.4f, 1.25f),
                1f,
                true);
            var rock = data.CreateDefinition(
                "Runtime Rock",
                TerrainPointType.Rock,
                rockMesh,
                rockMaterial,
                new Vector3(0.7f, 0.5f, 0.7f),
                new Vector3(1.4f, 1.0f, 1.4f),
                1f,
                true);

            palette.AddDefinition(tree);
            palette.AddDefinition(rock);

            for (var i = 0; i < 10; i++)
            {
                var mesh = data.Own(TerrainDemoMeshFactory.CreateBuildingMesh(i));
                var definition = data.CreateDefinition(
                    $"Runtime Building {i + 1:00}",
                    TerrainPointType.Building,
                    mesh,
                    buildingMaterial,
                    new Vector3(0.85f, 0.85f, 0.85f),
                    new Vector3(1.15f, 1.15f, 1.15f),
                    1f,
                    true);
                definition.SetLightAttachments(new[] { data.CreateBuildingLight(mesh) });
                palette.AddDefinition(definition);
            }

            var obstacle = data.CreateDefinition(
                "Runtime Obstacle",
                TerrainPointType.Obstacle,
                obstacleMesh,
                obstacleMaterial,
                new Vector3(6f, 1000f, 6f),
                new Vector3(12f, 1300f, 12f),
                1f,
                true);
            palette.AddDefinition(obstacle);

            data.Palette = palette;
            return data;
        }

        T CreateOwned<T>() where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            _owned.Add(asset);
            return asset;
        }

        T Own<T>(T asset) where T : Object
        {
            _owned.Add(asset);
            return asset;
        }

        Material CreateMaterial(Shader shader, string name, Color color)
        {
            if (shader == null)
                return null;

            var material = new Material(shader)
            {
                name = $"Runtime Point {name}",
                enableInstancing = true
            };

            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            else if (material.HasProperty("_Color"))
                material.SetColor("_Color", color);

            _owned.Add(material);
            return material;
        }

        TerrainPointLightAttachment CreateBuildingLight(Mesh mesh)
        {
            var bounds = mesh.bounds;
            var y = Mathf.Clamp(bounds.size.y * 0.35f, 2f, 6f);
            var z = bounds.extents.z + 0.35f;
            return TerrainPointLightAttachment.CreatePoint(
                new Vector3(0f, y, z),
                new Color(1f, 0.72f, 0.32f),
                4f,
                15f);
        }

        TerrainPointDefinition CreateDefinition(
            string name,
            TerrainPointType type,
            Mesh mesh,
            Material material,
            Vector3 minScale,
            Vector3 maxScale,
            float weight,
            bool randomSpawn)
        {
            var definition = ScriptableObject.CreateInstance<TerrainPointDefinition>();
            definition.name = name;
            definition.Configure(type, mesh, material, minScale, maxScale, weight, randomSpawn);
            _owned.Add(definition);
            return definition;
        }

        public void Dispose()
        {
            for (var i = 0; i < _owned.Count; i++)
            {
                if (_owned[i] != null)
                    Object.Destroy(_owned[i]);
            }

            _owned.Clear();
            Palette = null;
        }
    }
}
