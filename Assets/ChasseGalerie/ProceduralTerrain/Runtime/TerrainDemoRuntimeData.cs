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
            var treeMaterial = data.CreateMaterial(shader, "Tree", TerrainPointColors.GetColor(TerrainPointType.Tree));
            var rockMaterial = data.CreateMaterial(shader, "Rock", TerrainPointColors.GetColor(TerrainPointType.Rock));
            var buildingMaterial = data.CreateMaterial(shader, "Building", TerrainPointColors.GetColor(TerrainPointType.Building));

            var tree = data.CreateDefinition(
                "Runtime Tree",
                TerrainPointType.Tree,
                treeMesh,
                treeMaterial,
                0.75f,
                1.3f,
                1f);
            var rock = data.CreateDefinition(
                "Runtime Rock",
                TerrainPointType.Rock,
                rockMesh,
                rockMaterial,
                0.7f,
                1.35f,
                1f);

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
                    0.85f,
                    1.12f,
                    1f);
                palette.AddDefinition(definition);
            }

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

        TerrainPointDefinition CreateDefinition(
            string name,
            TerrainPointType type,
            Mesh mesh,
            Material material,
            float minScale,
            float maxScale,
            float weight)
        {
            var definition = ScriptableObject.CreateInstance<TerrainPointDefinition>();
            definition.name = name;
            definition.Configure(type, mesh, material, minScale, maxScale, weight);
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
