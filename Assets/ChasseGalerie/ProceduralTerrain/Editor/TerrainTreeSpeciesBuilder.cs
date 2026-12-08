using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChasseGalerie.ProceduralTerrain.Editor
{
    public static class TerrainTreeSpeciesBuilder
    {
        const string ArtFolder = "Assets/_ChasseGalerie/Art";
        const string PalettePath = "Assets/ChasseGalerie/ProceduralTerrain/Palette/TerrainPointPalette.asset";
        const string PointsFolder = "Assets/ChasseGalerie/ProceduralTerrain/Palette/Points";
        const string TreesFolder = "Assets/ChasseGalerie/ProceduralTerrain/Palette/Points/Trees";
        const string MaterialsFolder = "Assets/ChasseGalerie/ProceduralTerrain/Palette/Materials";
        const string ForestFolder = "Assets/ChasseGalerie/ProceduralTerrain/Forest";
        const string ResourcesFolder = "Assets/ChasseGalerie/ProceduralTerrain/Resources";
        const string ForestBytesPath = ForestFolder + "/ChasseGalerie Story.forest.bytes";
        const string ForestPackPath = ResourcesFolder + "/ChasseGalerie Forest.asset";
        const string OldTreeDefinition = PointsFolder + "/Tree_01.asset";
        const string OldTreeMesh = "Assets/ChasseGalerie/ProceduralTerrain/Palette/Meshes/SM_Tree_01.asset";
        const string OldTreeImpostor = PointsFolder + "/Impostors/Tree_01_Impostor.png";
        const string OldTreeEmission = PointsFolder + "/Impostors/Tree_01_Emission.png";

        [MenuItem("Tools/Chasse Galerie/Terrain/Rebuild Tree Species")]
        public static void Rebuild()
        {
            EnsureFolder(TreesFolder);
            EnsureFolder(ForestFolder);
            EnsureFolder(ResourcesFolder);

            var lod0 = LoadMesh(ArtFolder + "/simpletree.fbx");
            var lod1 = LoadMesh(ArtFolder + "/simpletree_lod1.fbx");
            var lod2 = LoadMesh(ArtFolder + "/simpletree_lod2.fbx");
            if (lod0 == null || lod1 == null || lod2 == null)
            {
                Debug.LogError("Tree LOD meshes are missing.");
                return;
            }

            var leafSource = AssetDatabase.LoadAssetAtPath<Material>(ArtFolder + "/M_TreeLeavesSimple.mat");
            var barkSource = AssetDatabase.LoadAssetAtPath<Material>(ArtFolder + "/TreeBarkMaterial.mat");
            if (leafSource == null || barkSource == null)
            {
                Debug.LogError("Tree materials are missing.");
                return;
            }

            var bark = CreateMaterial(MaterialsFolder + "/M_Tree_Bark.mat", barkSource, Color.Lerp(Color.white, new Color(0.42f, 0.38f, 0.33f), 0.55f));
            var palette = AssetDatabase.LoadAssetAtPath<TerrainPointPalette>(PalettePath);
            if (palette == null)
            {
                Debug.LogError("Terrain point palette is missing.");
                return;
            }

            var treeDefinitions = new List<TerrainPointDefinition>();
            foreach (var species in TerrainTreeSpeciesCatalog.All)
            {
                var info = TerrainTreeSpeciesCatalog.Get(species);
                if (string.IsNullOrEmpty(info.Code))
                    continue;

                var leaf = CreateMaterial(
                    MaterialsFolder + "/M_Tree_" + species + ".mat",
                    leafSource,
                    info.Color);

                var definition = CreateDefinition(species, info, lod0, lod1, lod2, bark, leaf);
                treeDefinitions.Add(definition);
            }

            UpdatePalette(palette, treeDefinitions);
            DeleteOldTree();
            CreateForestPack();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            for (var i = 0; i < treeDefinitions.Count; i++)
                TerrainImpostorBaker.BakeAndSave(treeDefinitions[i]);

            AssignForestToWorld();
            AssetDatabase.SaveAssets();
            Debug.Log("Rebuilt " + treeDefinitions.Count + " tree species definitions.");
        }

        static Mesh LoadMesh(string path)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath(path);
            for (var i = 0; i < assets.Length; i++)
            {
                if (assets[i] is Mesh mesh)
                    return mesh;
            }

            return null;
        }

        static Material CreateMaterial(string path, Material source, Color color)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(source);
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.CopyPropertiesFromMaterial(source);
            }

            material.enableInstancing = true;
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", color);

            EditorUtility.SetDirty(material);
            return material;
        }

        static TerrainPointDefinition CreateDefinition(
            TerrainTreeSpecies species,
            TerrainTreeSpeciesInfo info,
            Mesh lod0,
            Mesh lod1,
            Mesh lod2,
            Material bark,
            Material leaf)
        {
            var path = TreesFolder + "/Tree_" + species + ".asset";
            var definition = AssetDatabase.LoadAssetAtPath<TerrainPointDefinition>(path);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<TerrainPointDefinition>();
                AssetDatabase.CreateAsset(definition, path);
            }

            var serialized = new SerializedObject(definition);
            serialized.FindProperty("type").enumValueIndex = (int)TerrainPointType.Tree;
            serialized.FindProperty("species").enumValueIndex = (int)species;
            serialized.FindProperty("minHeight").floatValue = info.MinHeight;
            serialized.FindProperty("maxHeight").floatValue = info.MaxHeight;
            serialized.FindProperty("crownRatio").floatValue = info.CrownRatio;
            serialized.FindProperty("mesh").objectReferenceValue = lod0;
            serialized.FindProperty("material").objectReferenceValue = leaf;

            var meshes = serialized.FindProperty("lodMeshes");
            meshes.arraySize = 3;
            meshes.GetArrayElementAtIndex(0).objectReferenceValue = lod0;
            meshes.GetArrayElementAtIndex(1).objectReferenceValue = lod1;
            meshes.GetArrayElementAtIndex(2).objectReferenceValue = lod2;

            var distances = serialized.FindProperty("lodDistances");
            distances.arraySize = 3;
            distances.GetArrayElementAtIndex(0).floatValue = 80f;
            distances.GetArrayElementAtIndex(1).floatValue = 160f;
            distances.GetArrayElementAtIndex(2).floatValue = 300f;

            var materials = serialized.FindProperty("materials");
            materials.arraySize = 2;
            materials.GetArrayElementAtIndex(0).objectReferenceValue = bark;
            materials.GetArrayElementAtIndex(1).objectReferenceValue = leaf;

            var lod1Materials = serialized.FindProperty("lod1Materials");
            lod1Materials.arraySize = 2;
            lod1Materials.GetArrayElementAtIndex(0).objectReferenceValue = leaf;
            lod1Materials.GetArrayElementAtIndex(1).objectReferenceValue = bark;

            var lod2Materials = serialized.FindProperty("lod2Materials");
            lod2Materials.arraySize = 2;
            lod2Materials.GetArrayElementAtIndex(0).objectReferenceValue = leaf;
            lod2Materials.GetArrayElementAtIndex(1).objectReferenceValue = bark;

            serialized.FindProperty("minScale").vector3Value = Vector3.one;
            serialized.FindProperty("maxScale").vector3Value = Vector3.one;
            serialized.FindProperty("spawnWeight").floatValue = 1f;
            serialized.FindProperty("randomSpawn").boolValue = true;
            serialized.FindProperty("impostorTexture").objectReferenceValue = null;
            serialized.FindProperty("impostorEmissionTexture").objectReferenceValue = null;
            serialized.FindProperty("lightAttachments").arraySize = 0;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(definition);
            return definition;
        }

        static void UpdatePalette(TerrainPointPalette palette, List<TerrainPointDefinition> treeDefinitions)
        {
            var serialized = new SerializedObject(palette);
            var definitions = serialized.FindProperty("definitions");
            var kept = new List<TerrainPointDefinition>();

            for (var i = 0; i < definitions.arraySize; i++)
            {
                var entry = definitions.GetArrayElementAtIndex(i).objectReferenceValue as TerrainPointDefinition;
                if (entry == null || entry.Type == TerrainPointType.Tree)
                    continue;

                kept.Add(entry);
            }

            kept.AddRange(treeDefinitions);
            definitions.arraySize = kept.Count;
            for (var i = 0; i < kept.Count; i++)
                definitions.GetArrayElementAtIndex(i).objectReferenceValue = kept[i];

            serialized.ApplyModifiedPropertiesWithoutUndo();
            palette.EnsureAllTypes();
            EditorUtility.SetDirty(palette);
        }

        static void DeleteOldTree()
        {
            AssetDatabase.DeleteAsset(OldTreeDefinition);
            AssetDatabase.DeleteAsset(OldTreeMesh);
            AssetDatabase.DeleteAsset(OldTreeImpostor);
            AssetDatabase.DeleteAsset(OldTreeEmission);
        }

        static void CreateForestPack()
        {
            AssetDatabase.ImportAsset(ForestBytesPath, ImportAssetOptions.ForceUpdate);
            var bytes = AssetDatabase.LoadAssetAtPath<TextAsset>(ForestBytesPath);
            if (bytes == null)
            {
                Debug.LogWarning("Forest bytes are missing: " + ForestBytesPath);
                return;
            }

            var pack = AssetDatabase.LoadAssetAtPath<TerrainForestPack>(ForestPackPath);
            if (pack == null)
            {
                pack = ScriptableObject.CreateInstance<TerrainForestPack>();
                AssetDatabase.CreateAsset(pack, ForestPackPath);
            }

            var serialized = new SerializedObject(pack);
            serialized.FindProperty("pack").objectReferenceValue = bytes;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pack);
        }

        static void AssignForestToWorld()
        {
            var world = Object.FindFirstObjectByType<ProceduralTerrainWorld>();
            var pack = AssetDatabase.LoadAssetAtPath<TerrainForestPack>(ForestPackPath);
            if (world == null || pack == null)
                return;

            var serialized = new SerializedObject(world);
            serialized.FindProperty("forest").objectReferenceValue = pack;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(world);

            var scene = world.gameObject.scene;
            if (scene.IsValid())
                EditorSceneManager.MarkSceneDirty(scene);
        }

        static void EnsureFolder(string path)
        {
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path))
                return;

            var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
