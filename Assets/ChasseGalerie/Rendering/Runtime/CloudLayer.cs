using UnityEngine;

namespace ChasseGalerie.Rendering
{
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class CloudLayer : MonoBehaviour
    {
        [SerializeField] float height = 320f;
        [SerializeField] float scale = 1.1f;
        [SerializeField] [Range(0f, 8f)] float thickness = 1.2f;
        [SerializeField] [Range(0f, 8f)] float depthStrength = 2f;
        [SerializeField] [Range(0.01f, 1f)] float edgeSoftness = 0.35f;
        [SerializeField] float fadeNear = 40f;
        [SerializeField] float fadeFar = 160f;
        [SerializeField] [Range(0.005f, 0.5f)] float horizonFade = 0.12f;
        [SerializeField] float driftScale = 1f;
        [SerializeField] float travelScale = 1f;
        [SerializeField] [Range(0f, 1f)] float opacityMultiplier = 1f;
        [SerializeField] Transform follow;
        [SerializeField] MeshRenderer meshRenderer;

        MaterialPropertyBlock _block;
        float _driftPhase;

        static readonly int CoverageId = Shader.PropertyToID("_Coverage");
        static readonly int DensityId = Shader.PropertyToID("_Density");
        static readonly int OpacityId = Shader.PropertyToID("_Opacity");
        static readonly int LitColorId = Shader.PropertyToID("_LitColor");
        static readonly int ShadowColorId = Shader.PropertyToID("_ShadowColor");
        static readonly int LightDirectionId = Shader.PropertyToID("_LightDirection");
        static readonly int CloudScaleId = Shader.PropertyToID("_CloudScale");
        static readonly int ThicknessId = Shader.PropertyToID("_Thickness");
        static readonly int DepthId = Shader.PropertyToID("_BumpStrength");
        static readonly int SoftnessId = Shader.PropertyToID("_Softness");
        static readonly int HorizonFadeId = Shader.PropertyToID("_HorizonFade");
        static readonly int FadeNearId = Shader.PropertyToID("_FadeNear");
        static readonly int FadeFarId = Shader.PropertyToID("_FadeFar");
        static readonly int EdgeFadeStartId = Shader.PropertyToID("_EdgeFadeStart");
        static readonly int EdgeFadeEndId = Shader.PropertyToID("_EdgeFadeEnd");
        static readonly int EdgeJitterId = Shader.PropertyToID("_EdgeJitter");

        public float Height
        {
            get => height;
            set => height = value;
        }

        public float LayerHeight => height;
        public float LayerScale => scale;
        public float LayerOpacity => opacityMultiplier;
        public Vector2 LayerDrift { get; private set; }
        public Vector2 LayerRotation { get; private set; } = new Vector2(1f, 0f);

        public Texture NoiseTexture =>
            meshRenderer != null && meshRenderer.sharedMaterial != null
                ? meshRenderer.sharedMaterial.GetTexture("_CloudNoise")
                : null;

        public void Configure(float layerHeight, float layerScale, float layerDriftScale, float layerThickness,
            float nearFade, float farFade, float layerOpacity, float layerDepth, float layerHorizonFade)
        {
            height = layerHeight;
            scale = layerScale;
            driftScale = layerDriftScale;
            thickness = layerThickness;
            fadeNear = nearFade;
            fadeFar = farFade;
            opacityMultiplier = layerOpacity;
            depthStrength = layerDepth;
            horizonFade = layerHorizonFade;
        }

        void OnEnable()
        {
            if (meshRenderer == null)
                meshRenderer = GetComponent<MeshRenderer>();

            EnsureMesh();
        }

        public void Tick(float deltaTime)
        {
            if (meshRenderer == null)
                meshRenderer = GetComponent<MeshRenderer>();

            if (meshRenderer == null || meshRenderer.sharedMaterial == null)
                return;

            _block ??= new MaterialPropertyBlock();

            _driftPhase += deltaTime;

            var cameraTransform = follow != null ? follow : ResolveCamera();
            if (cameraTransform != null)
                transform.position = new Vector3(cameraTransform.position.x, height, cameraTransform.position.z);
            else
                transform.position = new Vector3(transform.position.x, height, transform.position.z);

            var cameraHeight = cameraTransform != null ? cameraTransform.position.y : height;
            var altitudeGap = Mathf.Abs(height - cameraHeight);
            var halfSize = Mathf.Max(20000f, altitudeGap * 14f);
            var sizeScale = halfSize / 20000f;
            transform.localScale = new Vector3(sizeScale, 1f, sizeScale);

            var drift = CloudState.Drift * (driftScale * _driftPhase);
            var secondary = CloudState.SecondaryDrift * (driftScale * _driftPhase * 0.6f);
            var rotation = CloudState.RotationDegrees * travelScale * Mathf.Deg2Rad;

            LayerDrift = drift;
            LayerRotation = new Vector2(Mathf.Cos(rotation), Mathf.Sin(rotation));

            var material = meshRenderer.sharedMaterial;
            _block.SetFloat(CoverageId, CloudState.Coverage);
            _block.SetFloat(DensityId, CloudState.Density);
            _block.SetFloat(OpacityId, CloudState.Opacity * opacityMultiplier);
            _block.SetColor(LitColorId, CloudState.LitColor);
            _block.SetColor(ShadowColorId, CloudState.ShadowColor);
            _block.SetVector(LightDirectionId, CloudState.LightDirection);
            _block.SetFloat(CloudScaleId, scale);
            _block.SetFloat(ThicknessId, thickness);
            _block.SetFloat(DepthId, depthStrength);
            _block.SetFloat(SoftnessId, edgeSoftness);
            _block.SetFloat(HorizonFadeId, horizonFade);
            _block.SetFloat(FadeNearId, fadeNear);
            _block.SetFloat(FadeFarId, fadeFar);
            _block.SetFloat(EdgeFadeStartId, halfSize * 0.6f);
            _block.SetFloat(EdgeFadeEndId, halfSize * 0.95f);
            _block.SetFloat(EdgeJitterId, halfSize * 0.12f);
            _block.SetVector("_CloudDrift", new Vector4(drift.x, drift.y, secondary.x, secondary.y));
            _block.SetVector("_CloudRotation", new Vector4(Mathf.Cos(rotation), Mathf.Sin(rotation), 0f, 0f));

            meshRenderer.SetPropertyBlock(_block);
        }

        Transform ResolveCamera()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                var view = UnityEditor.SceneView.lastActiveSceneView;
                if (view != null && view.camera != null)
                    return view.camera.transform;
            }
#endif

            var camera = Camera.main;
            return camera != null ? camera.transform : null;
        }

        void EnsureMesh()
        {
            var filter = GetComponent<MeshFilter>();
            if (filter == null)
                return;

            if (filter.sharedMesh == null)
                filter.sharedMesh = BuildPlane();

            var renderer = GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            }
        }

        static Mesh BuildPlane()
        {
            const float size = 20000f;
            var mesh = new Mesh { name = "Cloud Plane", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(new[]
            {
                new Vector3(-size, 0f, -size),
                new Vector3(size, 0f, -size),
                new Vector3(size, 0f, size),
                new Vector3(-size, 0f, size)
            });
            mesh.SetNormals(new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            mesh.SetUVs(0, new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            });
            mesh.SetIndices(new[] { 0, 2, 1, 0, 3, 2 }, MeshTopology.Triangles, 0, false);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(size * 2f, 1f, size * 2f));
            return mesh;
        }
    }
}
