using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChasseGalerie.Gameplay
{
    public sealed class ScreenFader : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;
        [SerializeField] private Material fadeMaterial;
        [SerializeField] private float distance = 0.35f;
        [SerializeField] private float overscan = 2f;

        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private GameObject _quad;
        private MeshRenderer _quadRenderer;
        private Material _material;
        private int _generation;
        private float _alpha;

        private void Awake()
        {
            _quad = new GameObject("Screen Fade");
            _quad.transform.SetParent(transform, false);
            _quad.transform.localPosition = new Vector3(0f, 0f, distance);
            _quad.AddComponent<MeshFilter>().sharedMesh = BuildQuad();

            _material = new Material(fadeMaterial) { name = "Screen Fade (Runtime)" };
            _quadRenderer = _quad.AddComponent<MeshRenderer>();
            _quadRenderer.sharedMaterial = _material;
            _quadRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _quadRenderer.receiveShadows = false;
            _quadRenderer.lightProbeUsage = LightProbeUsage.Off;
            _quadRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

            UpdateQuadSize();
            Apply(0f);
        }

        private void OnDestroy()
        {
            Destroy(_material);
        }

        private void LateUpdate()
        {
            if (_alpha > 0.001f)
                UpdateQuadSize();
        }

        public IEnumerator FadeTo(float targetAlpha, float duration)
        {
            _generation++;
            var generation = _generation;
            var start = _alpha;

            if (duration <= 0f)
            {
                Apply(targetAlpha);
                yield break;
            }

            var elapsed = 0f;

            while (elapsed < duration)
            {
                if (generation != _generation)
                    yield break;

                elapsed += Time.unscaledDeltaTime;
                Apply(Mathf.Lerp(start, targetAlpha, elapsed / duration));
                yield return null;
            }

            Apply(targetAlpha);
        }

        private void UpdateQuadSize()
        {
            var height = 2f * Mathf.Tan(targetCamera.fieldOfView * 0.5f * Mathf.Deg2Rad) * distance * overscan;
            _quad.transform.localScale = new Vector3(height * targetCamera.aspect * overscan, height, 1f);
        }

        private void Apply(float alpha)
        {
            _alpha = Mathf.Clamp01(alpha);

            var visible = _alpha > 0.001f;
            if (_quadRenderer.enabled != visible)
                _quadRenderer.enabled = visible;

            _material.SetColor(ColorId, new Color(0f, 0f, 0f, _alpha));
        }

        private static Mesh BuildQuad()
        {
            var mesh = new Mesh { name = "Screen Fade Quad" };
            mesh.SetVertices(new List<Vector3>
            {
                new(-0.5f, -0.5f, 0f),
                new(0.5f, -0.5f, 0f),
                new(-0.5f, 0.5f, 0f),
                new(0.5f, 0.5f, 0f)
            });
            mesh.SetTriangles(new[] { 0, 1, 2, 2, 1, 3 }, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
