using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain.Editor
{
    public static class TerrainDemoAssetBuilder
    {
        public const string Root = "Assets/ChasseGalerie/ProceduralTerrain/Demo";
        public const string Meshes = Root + "/Meshes";
        public const string Points = Root + "/Points";
        public const string Materials = Root + "/Materials";
        public const string Textures = Root + "/Textures";
        public const string PalettePath = Root + "/TerrainPointPalette.asset";
        public const string TerrainMaterialPath = Materials + "/M_Terrain.asset";
        public const string DemoScenePath = Root + "/ProceduralTerrainDemo.unity";

        [MenuItem("Tools/Procedural Terrain/Rebuild Demo Assets")]
        public static void RebuildDemoAssets()
        {
            EnsureFolders();

            TerrainDemoTextureFactory.CreateAll(Textures);
            AssetDatabase.Refresh();

            var terrainMaterial = CreateTerrainMaterial();
            var treeMaterial = CreatePointMaterial("M_Points_Tree", TerrainPointColors.GetColor(TerrainPointType.Tree));
            var rockMaterial = CreatePointMaterial("M_Points_Rock", TerrainPointColors.GetColor(TerrainPointType.Rock));
            var buildingMaterial = CreatePointMaterial("M_Points_Buildings", TerrainPointColors.GetColor(TerrainPointType.Building));
            var obstacleMaterial = CreatePointMaterial("M_Points_Obstacle", TerrainPointColors.GetColor(TerrainPointType.Obstacle));

            var palette = LoadOrCreateAsset<TerrainPointPalette>(PalettePath);
            palette.EnsureAllTypes();
            palette.SetTypeRule(new TerrainPointTypeRule(TerrainPointType.Obstacle, 0.0015f, 0f, 1f, 0f, 0));
            palette.NormalizeProbabilities();
            palette.ClearDefinitions();

            var treeMesh = CreateMeshAsset("SM_Tree_01", TerrainDemoMeshFactory.CreateTreeMesh());
            var rockMesh = CreateMeshAsset("SM_Rock_01", TerrainDemoMeshFactory.CreateRockMesh());
            var obstacleMesh = CreateMeshAsset("SM_Obstacle_01", TerrainDemoMeshFactory.CreateObstacleMesh());
            var tree = CreateDefinition(
                "Tree_01",
                TerrainPointType.Tree,
                treeMesh,
                treeMaterial,
                new Vector3(0.7f, 0.85f, 0.7f),
                new Vector3(1.25f, 1.4f, 1.25f),
                true);
            var rock = CreateDefinition(
                "Rock_01",
                TerrainPointType.Rock,
                rockMesh,
                rockMaterial,
                new Vector3(0.7f, 0.5f, 0.7f),
                new Vector3(1.4f, 1.0f, 1.4f),
                true);
            palette.AddDefinition(tree);
            palette.AddDefinition(rock);

            var definitions = new List<TerrainPointDefinition> { tree, rock };
            for (var i = 0; i < 10; i++)
            {
                var mesh = CreateMeshAsset($"SM_Building_{i + 1:00}", TerrainDemoMeshFactory.CreateBuildingMesh(i));
                var definition = CreateDefinition(
                    $"Building_{i + 1:00}",
                    TerrainPointType.Building,
                    mesh,
                    buildingMaterial,
                    new Vector3(0.85f, 0.85f, 0.85f),
                    new Vector3(1.15f, 1.15f, 1.15f),
                    true);
                definition.SetLightAttachments(new[] { CreateBuildingLight(mesh) });
                definitions.Add(definition);
                palette.AddDefinition(definition);
            }

            var obstacle = CreateDefinition(
                "Obstacle_01",
                TerrainPointType.Obstacle,
                obstacleMesh,
                obstacleMaterial,
                new Vector3(6f, 1000f, 6f),
                new Vector3(12f, 1300f, 12f),
                true);
            definitions.Add(obstacle);
            palette.AddDefinition(obstacle);

            EditorUtility.SetDirty(palette);
            AssetDatabase.SaveAssets();

            for (var i = 0; i < definitions.Count; i++)
            {
                var definition = definitions[i];
                if (TerrainImpostorBaker.BakeAndSave(definition) == null)
                    Debug.LogWarning($"Procedural terrain: failed to bake impostor for {definition.name}.");
            }

            EditorUtility.SetDirty(terrainMaterial);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = palette;
            EditorGUIUtility.PingObject(palette);
            Debug.Log("Procedural terrain demo assets rebuilt.");
        }

        [MenuItem("Tools/Procedural Terrain/Bake All Impostors")]
        public static void BakeAllImpostors()
        {
            var palette = AssetDatabase.LoadAssetAtPath<TerrainPointPalette>(PalettePath);
            if (palette == null)
            {
                Debug.LogWarning("Procedural terrain: demo palette is missing.");
                return;
            }

            for (var i = 0; i < palette.DefinitionCount; i++)
            {
                var definition = palette.GetDefinition(i);
                if (definition != null)
                    TerrainImpostorBaker.BakeAndSave(definition);
            }

            AssetDatabase.SaveAssets();
        }

        public static Material CreateTerrainMaterial()
        {
            var shader = Shader.Find("ChasseGalerie/Procedural/Terrain");
            if (shader == null)
            {
                Debug.LogError("Procedural terrain: terrain shader not found.");
                return null;
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(TerrainMaterialPath);
            if (material == null)
            {
                material = new Material(shader) { name = "M_Terrain" };
                AssetDatabase.CreateAsset(material, TerrainMaterialPath);
            }
            else
            {
                material.shader = shader;
            }

            material.SetTexture("_MainTex", LoadTexture("T_Grass.png"));
            material.SetTexture("_SlopeTex", LoadTexture("T_Rock.png"));
            material.SetTexture("_HighTex", LoadTexture("T_Snow.png"));
            material.SetTexture("_VariationTex", LoadTexture("T_Variation.png"));
            material.SetTexture("_NoiseTex", LoadTexture("T_Noise.png"));
            material.SetTexture("_NormalMap", LoadTexture("T_Normal.png"));

            material.SetVector("_MainTiling", new Vector4(12f, 12f, 0f, 0f));
            material.SetFloat("_MainRoughness", 0.92f);
            material.SetFloat("_MainNormalIntensity", 1f);
            material.SetVector("_SlopeTiling", new Vector4(8f, 8f, 0f, 0f));
            material.SetFloat("_SlopeRoughness", 0.84f);
            material.SetFloat("_SlopeNormalIntensity", 1.2f);
            material.SetVector("_HighTiling", new Vector4(10f, 10f, 0f, 0f));
            material.SetFloat("_HighRoughness", 0.95f);
            material.SetFloat("_HighNormalIntensity", 0.7f);
            material.SetVector("_VariationTiling", new Vector4(14f, 14f, 0f, 0f));
            material.SetFloat("_VariationRoughness", 0.9f);
            material.SetFloat("_VariationNormalIntensity", 1f);
            material.SetVector("_NoiseTiling", new Vector4(2.5f, 2.5f, 0f, 0f));
            material.SetFloat("_NoiseThreshold", 0.5f);
            material.SetFloat("_NoiseSmoothness", 0.12f);
            material.SetFloat("_VariationStrength", 0.8f);
            material.SetVector("_NormalTiling", new Vector4(16f, 16f, 0f, 0f));
            material.SetFloat("_NormalStrength", 0.7f);
            material.SetFloat("_SlopeStart", 0.16f);
            material.SetFloat("_SlopeEnd", 0.55f);
            material.SetFloat("_HighStart", 0.82f);
            material.SetFloat("_HighEnd", 0.96f);
            material.SetColor("_Tint", Color.white);

            EditorUtility.SetDirty(material);
            return material;
        }

        public static TerrainPointPalette LoadPalette()
        {
            return AssetDatabase.LoadAssetAtPath<TerrainPointPalette>(PalettePath);
        }

        public static Material LoadTerrainMaterial()
        {
            return AssetDatabase.LoadAssetAtPath<Material>(TerrainMaterialPath);
        }

        static Material CreatePointMaterial(string assetName, Color color)
        {
            var path = $"{Materials}/{assetName}.mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");

            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = assetName };
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = shader;
            }

            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            else if (material.HasProperty("_Color"))
                material.SetColor("_Color", color);

            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", 0.08f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        static Mesh CreateMeshAsset(string assetName, Mesh mesh)
        {
            var path = $"{Meshes}/{assetName}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
                AssetDatabase.DeleteAsset(path);

            mesh.name = assetName;
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static TerrainPointLightAttachment CreateBuildingLight(Mesh mesh)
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

        static TerrainPointDefinition CreateDefinition(
            string assetName,
            TerrainPointType type,
            Mesh mesh,
            Material material,
            Vector3 minScale,
            Vector3 maxScale,
            bool randomSpawn)
        {
            var path = $"{Points}/{assetName}.asset";
            var definition = AssetDatabase.LoadAssetAtPath<TerrainPointDefinition>(path);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<TerrainPointDefinition>();
                AssetDatabase.CreateAsset(definition, path);
            }

            definition.name = assetName;
            definition.Configure(type, mesh, material, minScale, maxScale, 1f, randomSpawn);
            EditorUtility.SetDirty(definition);
            return definition;
        }

        static Texture2D LoadTexture(string fileName)
        {
            return AssetDatabase.LoadAssetAtPath<Texture2D>($"{Textures}/{fileName}");
        }

        static T LoadOrCreateAsset<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
                return asset;

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        public static void EnsureFolders()
        {
            EnsureFolder("Assets/ChasseGalerie");
            EnsureFolder("Assets/ChasseGalerie/ProceduralTerrain");
            EnsureFolder(Root);
            EnsureFolder(Meshes);
            EnsureFolder(Points);
            EnsureFolder(Materials);
            EnsureFolder(Textures);
        }

        static void EnsureFolder(string path)
        {
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path))
                return;

            var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            var name = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
