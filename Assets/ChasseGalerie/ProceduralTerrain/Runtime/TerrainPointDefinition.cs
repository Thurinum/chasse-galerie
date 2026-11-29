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
        [SerializeField, HideInInspector] float minUniformScale = 0.85f;
        [SerializeField, HideInInspector] float maxUniformScale = 1.15f;
        [SerializeField, HideInInspector] bool axisScaleMigrated;
        [SerializeField] Vector3 minScale = Vector3.one;
        [SerializeField] Vector3 maxScale = Vector3.one;
        [SerializeField, Min(0f)] float spawnWeight = 1f;
        [SerializeField] bool randomSpawn = true;
        [SerializeField] List<TerrainPointLightAttachment> lightAttachments = new List<TerrainPointLightAttachment>();
        [SerializeField] Texture2D impostorTexture;
        [SerializeField] Texture2D impostorEmissionTexture;
        [SerializeField] Vector2 impostorSize = Vector2.one;

        public TerrainPointType Type => type;
        public Mesh Mesh => mesh;
        public Material Material => material;
        public Vector3 MinScale => minScale;
        public Vector3 MaxScale => maxScale;
        public float SpawnWeight => Mathf.Max(0f, spawnWeight);
        public bool RandomSpawn => randomSpawn;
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

        public void SetImpostorEmission(Texture2D texture)
        {
            impostorEmissionTexture = texture;
        }

        public void SetLightAttachments(IEnumerable<TerrainPointLightAttachment> attachments)
        {
            lightAttachments.Clear();
            if (attachments == null)
                return;

            foreach (var attachment in attachments)
                lightAttachments.Add(attachment);
        }

        public void AddLightAttachment(TerrainPointLightAttachment attachment)
        {
            lightAttachments.Add(attachment);
        }

        public void Configure(
            TerrainPointType pointType,
            Mesh pointMesh,
            Material pointMaterial,
            float minUniform,
            float maxUniform,
            float weight)
        {
            Configure(
                pointType,
                pointMesh,
                pointMaterial,
                Vector3.one * minUniform,
                Vector3.one * maxUniform,
                weight,
                true);
        }

        public void Configure(
            TerrainPointType pointType,
            Mesh pointMesh,
            Material pointMaterial,
            Vector3 minimumScale,
            Vector3 maximumScale,
            float weight,
            bool allowRandomSpawn)
        {
            type = pointType;
            mesh = pointMesh;
            material = pointMaterial;
            minScale = SanitizeMinimum(minimumScale);
            maxScale = SanitizeMaximum(minScale, maximumScale);
            spawnWeight = Mathf.Max(0f, weight);
            randomSpawn = allowRandomSpawn;
            axisScaleMigrated = true;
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
