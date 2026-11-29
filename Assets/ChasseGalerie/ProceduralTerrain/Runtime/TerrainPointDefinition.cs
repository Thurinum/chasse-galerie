using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    [CreateAssetMenu(menuName = "Chasse Galerie/Procedural Terrain/Point Definition", fileName = "PointDefinition")]
    public sealed class TerrainPointDefinition : ScriptableObject
    {
        [SerializeField] TerrainPointType type;
        [SerializeField] Mesh mesh;
        [SerializeField] Material material;
        [SerializeField] float minUniformScale = 0.85f;
        [SerializeField] float maxUniformScale = 1.15f;
        [SerializeField, Min(0f)] float spawnWeight = 1f;
        [SerializeField] Texture2D impostorTexture;
        [SerializeField] Vector2 impostorSize = Vector2.one;

        public TerrainPointType Type => type;
        public Mesh Mesh => mesh;
        public Material Material => material;
        public float MinUniformScale => minUniformScale;
        public float MaxUniformScale => maxUniformScale;
        public float SpawnWeight => Mathf.Max(0f, spawnWeight);
        public Texture2D ImpostorTexture => impostorTexture;
        public Vector2 ImpostorSize => impostorSize;
        public bool HasImpostor => impostorTexture != null;

        public float PickUniformScale(DeterministicRandom random)
        {
            return random.Range(minUniformScale, maxUniformScale);
        }

        public void SetImpostor(Texture2D texture, Vector2 size)
        {
            impostorTexture = texture;
            impostorSize = size;
        }

        public void Configure(
            TerrainPointType pointType,
            Mesh pointMesh,
            Material pointMaterial,
            float minScale,
            float maxScale,
            float weight)
        {
            type = pointType;
            mesh = pointMesh;
            material = pointMaterial;
            minUniformScale = Mathf.Max(0.01f, minScale);
            maxUniformScale = Mathf.Max(minUniformScale, maxScale);
            spawnWeight = Mathf.Max(0f, weight);
        }

        public Vector2 GetMeshFootprint()
        {
            if (mesh == null)
                return Vector2.one;

            var size = mesh.bounds.size;
            return new Vector2(Mathf.Max(size.x, size.z), size.y);
        }

        void OnValidate()
        {
            minUniformScale = Mathf.Max(0.01f, minUniformScale);
            maxUniformScale = Mathf.Max(minUniformScale, maxUniformScale);

            if (mesh != null && impostorSize == Vector2.one && impostorTexture == null)
            {
                var extent = Mathf.Max(mesh.bounds.size.x, mesh.bounds.size.y, mesh.bounds.size.z);
                impostorSize = Vector2.one * Mathf.Max(0.1f, extent * 1.12f);
            }
        }
    }
}
