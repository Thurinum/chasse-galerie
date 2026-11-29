using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChasseGalerie.Gameplay
{
    public sealed class ScreenFader : MonoBehaviour
    {
        [SerializeField] Camera targetCamera;
        [SerializeField] Material fadeMaterial;
        [SerializeField] float distance = 0.35f;
        [SerializeField] float overscan = 2f;

        GameObject _quad;
        MeshRenderer _quadRenderer;
        Material _material;
        int _generation;
        float _alpha;

        public float Alpha => _alpha;

        void Awake()
        {
            if (targetCamera == null)
                targetCamera = GetComponent<Camera>();

            if (fadeMaterial == null)
            {
                Debug.LogWarning("[ScreenFader] No fade material assigned, fading is disabled.");
                enabled = false;
                return;
            }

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

        void LateUpdate()
        {
            if (_alpha > 0.001f)
                UpdateQuadSize();
        }

        public IEnumerator FadeTo(float targetAlpha, float duration)
        {
            if (_material == null)
                yield break;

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

        void UpdateQuadSize()
        {
            if (_quad == null)
                return;

            var fov = targetCamera != null ? targetCamera.fieldOfView : 60f;
            var aspect = targetCamera != null ? Mathf.Max(1f, targetCamera.aspect) : 1f;
            var height = 2f * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * distance * overscan;

            _quad.transform.localScale = new Vector3(height * aspect * overscan, height, 1f);
        }

        void Apply(float alpha)
        {
            _alpha = Mathf.Clamp01(alpha);

            if (_quadRenderer == null)
                return;

            var visible = _alpha > 0.001f;
            if (_quadRenderer.enabled != visible)
                _quadRenderer.enabled = visible;

            _material.SetColor("_Color", new Color(0f, 0f, 0f, _alpha));
        }

        static Mesh BuildQuad()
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
