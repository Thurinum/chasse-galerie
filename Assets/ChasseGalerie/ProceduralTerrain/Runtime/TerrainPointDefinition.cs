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
        [Tooltip("World height range in metres. Points scale uniformly into this range, so proportions are preserved.")]
        [SerializeField, Min(0.01f)] float minHeight = 6f;
        [SerializeField, Min(0.01f)] float maxHeight = 12f;
        [SerializeField, Min(0f)] float spawnWeight = 1f;
        [SerializeField] bool randomSpawn = true;
        [SerializeField] TerrainVillageRole villageRole = TerrainVillageRole.Any;
        [SerializeField] bool useImpostor = true;
        [Tooltip("Fraction of the scaled height the mesh is pushed into the ground.")]
        [SerializeField, Range(0f, 0.5f)] float groundSink;
        [Tooltip("Stops rendering beyond this distance in metres. 0 keeps the point render distance.")]
        [SerializeField, Min(0f)] float maxRenderDistance;
        [Tooltip("Nothing renders within this horizontal radius of the camera, in metres.")]
        [SerializeField, Min(0f)] float viewerClearRadius;
        [Tooltip("Distance where instance thinning starts. 0 disables thinning.")]
        [SerializeField, Min(0f)] float distanceFalloffStart;
        [Tooltip("Distance where instance thinning reaches its minimum.")]
        [SerializeField, Min(0f)] float distanceFalloffEnd;
        [Range(0f, 1f), SerializeField] float distanceFalloffMin = 1f;
        [SerializeField] bool castsShadows = true;
        [Tooltip("Keeps far, tall landmarks visible when the surrounding terrain is occlusion-culled.")]
        [SerializeField] bool ignoreOcclusion;
        [SerializeField] List<TerrainPointLightAttachment> lightAttachments = new List<TerrainPointLightAttachment>();
        [SerializeField] Texture2D impostorTexture;
        [SerializeField] Texture2D impostorEmissionTexture;
        [SerializeField] Texture2D impostorNormalTexture;
        [SerializeField] Vector2 impostorSize = Vector2.one;
        [Tooltip("Looping 3D sound emitted by nearby instances, e.g. a church bell. Empty disables.")]
        [SerializeField] AudioClip ambientClip;
        [SerializeField, Range(0f, 1f)] float ambientVolume = 1f;
        [Tooltip("Keep below the point render distance, or the sound pops out with the tiles.")]
        [SerializeField, Min(1f)] float ambientMaxDistance = 150f;
        [Tooltip("Fraction of the point height where the sound originates (bell chamber).")]
        [SerializeField, Range(0f, 1f)] float ambientHeightRatio = 0.8f;

        public AudioClip AmbientClip => ambientClip;
        public float AmbientVolume => ambientVolume;
        public float AmbientMaxDistance => ambientMaxDistance;
        public float AmbientHeightRatio => ambientHeightRatio;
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
        public float MeshHeight => BaseMesh != null ? Mathf.Max(0.0001f, BaseMesh.bounds.size.y) : 1f;
        public float GroundOffset => BaseMesh != null ? -BaseMesh.bounds.min.y : 0f;
        public Vector3 MeshCenter => BaseMesh != null ? BaseMesh.bounds.center : Vector3.zero;
        public float SpawnWeight => Mathf.Max(0f, spawnWeight);
        public bool RandomSpawn => randomSpawn;
        public TerrainVillageRole VillageRole => villageRole;
        public bool UseImpostor => useImpostor;
        public float GroundSink => groundSink;
        public float MaxRenderDistance => maxRenderDistance;
        public float ViewerClearRadius => viewerClearRadius;
        public float DistanceFalloffStart => distanceFalloffStart;
        public float DistanceFalloffEnd => distanceFalloffEnd;
        public float DistanceFalloffMin => distanceFalloffMin;
        public bool CastsShadows => castsShadows;
        public bool IgnoresOcclusion => ignoreOcclusion;
        public IReadOnlyList<TerrainPointLightAttachment> LightAttachments => lightAttachments;
        public Texture2D ImpostorTexture => impostorTexture;
        public Texture2D ImpostorEmissionTexture => impostorEmissionTexture;
        public Texture2D ImpostorNormalTexture => impostorNormalTexture;
        public Vector2 ImpostorSize => impostorSize;
        public bool HasImpostor => impostorTexture != null;

        public float PickHeight(DeterministicRandom random)
        {
            return random.Range(minHeight, maxHeight);
        }

        public Vector3 GetScale(float height)
        {
            return Vector3.one * (Mathf.Max(0.01f, height) / MeshHeight);
        }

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

        public void SetImpostorNormal(Texture2D texture)
        {
            impostorNormalTexture = texture;
        }

        public void SetHeightRange(float min, float max)
        {
            minHeight = Mathf.Max(0.01f, min);
            maxHeight = Mathf.Max(minHeight, max);
        }

        public Vector2 GetMeshFootprint()
        {
            var source = BaseMesh;
            if (source == null)
                return Vector2.one;

            var size = source.bounds.size;
            return new Vector2(Mathf.Max(size.x, size.z), size.y);
        }

        void OnValidate()
        {
            minHeight = Mathf.Max(0.01f, minHeight);
            maxHeight = Mathf.Max(minHeight, maxHeight);
            groundSink = Mathf.Clamp01(groundSink);
            maxRenderDistance = Mathf.Max(0f, maxRenderDistance);
            viewerClearRadius = Mathf.Max(0f, viewerClearRadius);
            distanceFalloffStart = Mathf.Max(0f, distanceFalloffStart);
            distanceFalloffEnd = Mathf.Max(distanceFalloffStart, distanceFalloffEnd);
            distanceFalloffMin = Mathf.Clamp01(distanceFalloffMin);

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
    }
}
