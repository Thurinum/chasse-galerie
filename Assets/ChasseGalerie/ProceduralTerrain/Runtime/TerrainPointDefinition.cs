using System.Collections.Generic;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    [CreateAssetMenu(menuName = "Chasse Galerie/Procedural Terrain/Point Definition", fileName = "PointDefinition")]
    public sealed class TerrainPointDefinition : ScriptableObject
    {
        [SerializeField] TerrainPointType type;
        [SerializeField] Mesh mesh;
        [SerializeField] Material material;
        [SerializeField] Mesh[] lodMeshes = new Mesh[0];
        [SerializeField] float[] lodDistances = new float[0];
        [SerializeField] Material[] materials = new Material[0];
        [SerializeField] Material[] lod1Materials = new Material[0];
        [SerializeField] Material[] lod2Materials = new Material[0];
        [SerializeField] TerrainTreeSpecies species;
        [SerializeField] float minHeight = 12f;
        [SerializeField] float maxHeight = 22f;
        [SerializeField] float crownRatio = 0.3f;
        [SerializeField, HideInInspector] float minUniformScale = 0.85f;
        [SerializeField, HideInInspector] float maxUniformScale = 1.15f;
        [SerializeField, HideInInspector] bool axisScaleMigrated;
        [SerializeField] Vector3 minScale = Vector3.one;
        [SerializeField] Vector3 maxScale = Vector3.one;
        [SerializeField, Min(0f)] float spawnWeight = 1f;
        [SerializeField] bool randomSpawn = true;
        [SerializeField] TerrainVillageRole villageRole = TerrainVillageRole.Any;
        [SerializeField] bool useImpostor = true;
        [SerializeField] List<TerrainPointLightAttachment> lightAttachments = new List<TerrainPointLightAttachment>();
        [SerializeField] Texture2D impostorTexture;
        [SerializeField] Texture2D impostorEmissionTexture;
        [SerializeField] Vector2 impostorSize = Vector2.one;

        public TerrainPointType Type => type;
        public Mesh Mesh => BaseMesh;
        public Mesh BaseMesh
        {
            get
            {
                if (lodMeshes != null && lodMeshes.Length > 0 && lodMeshes[0] != null)
                    return lodMeshes[0];

                return mesh;
            }
        }

        public int LodCount => lodMeshes != null ? lodMeshes.Length : 0;
        public Material Material => material;
        public TerrainTreeSpecies Species => species;
        public float MinHeight => minHeight;
        public float MaxHeight => maxHeight;
        public float CrownRatio => crownRatio;
        public float MeshHeight => BaseMesh != null ? BaseMesh.bounds.size.y : 1f;
        public float NativeWidth => BaseMesh != null ? BaseMesh.bounds.size.x : 1f;
        public float GroundOffset => BaseMesh != null ? -BaseMesh.bounds.min.y : 0f;
        public Vector3 MeshCenter => BaseMesh != null ? BaseMesh.bounds.center : Vector3.zero;
        public Vector3 MinScale => minScale;
        public Vector3 MaxScale => maxScale;

        public Mesh GetLodMesh(int index)
        {
            if (lodMeshes != null && index >= 0 && index < lodMeshes.Length && lodMeshes[index] != null)
                return lodMeshes[index];

            return mesh;
        }

        public float GetLodDistance(int index)
        {
            return lodDistances != null && index >= 0 && index < lodDistances.Length ? lodDistances[index] : 0f;
        }

        public Material GetMaterial(int submesh)
        {
            if (materials != null && submesh >= 0 && submesh < materials.Length && materials[submesh] != null)
                return materials[submesh];

            return submesh == 0 ? material : null;
        }

        public Material GetMaterial(int lod, int submesh)
        {
            var set = lod == 1 ? lod1Materials : lod == 2 ? lod2Materials : materials;
            if (set != null && submesh >= 0 && submesh < set.Length && set[submesh] != null)
                return set[submesh];

            return GetMaterial(submesh);
        }
        public float SpawnWeight => Mathf.Max(0f, spawnWeight);
        public bool RandomSpawn => randomSpawn;
        public TerrainVillageRole VillageRole => villageRole;
        public bool UseImpostor => useImpostor;
        public IReadOnlyList<TerrainPointLightAttachment> LightAttachments => lightAttachments;
        public Texture2D ImpostorTexture => impostorTexture;
        public Texture2D ImpostorEmissionTexture => impostorEmissionTexture;
        public Vector2 ImpostorSize => impostorSize;
        public bool HasImpostor => impostorTexture != null;

        public Vector3 PickScale(DeterministicRandom random)
        {
            return new Vector3(
                random.Range(minScale.x, maxScale.x),
                random.Range(minScale.y, maxScale.y),
                random.Range(minScale.z, maxScale.z));
        }

        public void SetImpostor(Texture2D texture, Vector2 size)
        {
            impostorTexture = texture;
            impostorSize = size;
        }

        public void SetUseImpostor(bool value)
        {
            useImpostor = value;
        }

        public void SetLods(Mesh[] meshes, float[] distances)
        {
            lodMeshes = meshes ?? new Mesh[0];
            lodDistances = distances ?? new float[0];
        }

        public void SetImpostorEmission(Texture2D texture)
        {
            impostorEmissionTexture = texture;
        }

        public Vector2 GetMeshFootprint()
        {
            if (mesh == null)
                return Vector2.one;

            var size = mesh.bounds.size;
            return new Vector2(Mathf.Max(size.x, size.z), size.y);
        }

        void OnEnable()
        {
            MigrateLegacyScale();
        }

        void OnValidate()
        {
            MigrateLegacyScale();
            minScale = SanitizeMinimum(minScale);
            maxScale = SanitizeMaximum(minScale, maxScale);

            for (var i = 0; i < lightAttachments.Count; i++)
            {
                var attachment = lightAttachments[i];
                attachment.intensity = Mathf.Max(0f, attachment.intensity);
                attachment.range = Mathf.Max(0f, attachment.range);
                attachment.spotAngle = Mathf.Clamp(attachment.spotAngle, 1f, 179f);
                attachment.color.a = 1f;
                lightAttachments[i] = attachment;
            }

            if (mesh != null && impostorSize == Vector2.one && impostorTexture == null)
            {
                var extent = Mathf.Max(mesh.bounds.size.x, mesh.bounds.size.y, mesh.bounds.size.z);
                impostorSize = Vector2.one * Mathf.Max(0.1f, extent * 1.12f);
            }
        }

        void MigrateLegacyScale()
        {
            if (axisScaleMigrated)
                return;

            minScale = Vector3.one * Mathf.Max(0.01f, minUniformScale);
            maxScale = Vector3.one * Mathf.Max(minUniformScale, maxUniformScale);
            axisScaleMigrated = true;
        }

        static Vector3 SanitizeMinimum(Vector3 value)
        {
            return new Vector3(
                Mathf.Max(0.001f, value.x),
                Mathf.Max(0.001f, value.y),
                Mathf.Max(0.001f, value.z));
        }

        static Vector3 SanitizeMaximum(Vector3 minimum, Vector3 value)
        {
            return new Vector3(
                Mathf.Max(minimum.x, value.x),
                Mathf.Max(minimum.y, value.y),
                Mathf.Max(minimum.z, value.z));
        }
    }
}
