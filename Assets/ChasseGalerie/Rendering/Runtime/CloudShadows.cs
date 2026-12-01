using UnityEngine;

namespace ChasseGalerie.Rendering
{
    public static class CloudShadows
    {
        private static readonly int NoiseId = Shader.PropertyToID("_CloudShadowNoise");
        private static readonly int EnabledId = Shader.PropertyToID("_CloudShadowEnabled");
        private static readonly int ScaleId = Shader.PropertyToID("_CloudShadowScale");
        private static readonly int CoverageId = Shader.PropertyToID("_CloudShadowCoverage");
        private static readonly int DensityId = Shader.PropertyToID("_CloudShadowDensity");
        private static readonly int OpacityId = Shader.PropertyToID("_CloudShadowOpacity");
        private static readonly int StrengthId = Shader.PropertyToID("_CloudShadowStrength");
        private static readonly int DriftId = Shader.PropertyToID("_CloudShadowDrift");
        private static readonly int RotationId = Shader.PropertyToID("_CloudShadowRotation");

        public static void Publish(Texture noise, float scale, Vector2 drift, Vector2 rotation,
            float coverage, float density, float opacity, float strength)
        {
            if (noise == null || strength <= 0f)
            {
                Disable();
                return;
            }

            Shader.SetGlobalTexture(NoiseId, noise);
            Shader.SetGlobalFloat(EnabledId, 1f);
            Shader.SetGlobalFloat(ScaleId, Mathf.Max(0.001f, scale));
            Shader.SetGlobalFloat(CoverageId, Mathf.Clamp01(coverage));
            Shader.SetGlobalFloat(DensityId, Mathf.Max(0.01f, density));
            Shader.SetGlobalFloat(OpacityId, Mathf.Clamp01(opacity));
            Shader.SetGlobalFloat(StrengthId, Mathf.Clamp01(strength));
            Shader.SetGlobalVector(DriftId, new Vector4(drift.x, drift.y, 0f, 0f));
            Shader.SetGlobalVector(RotationId, new Vector4(rotation.x, rotation.y, 0f, 0f));
        }

        public static void Disable()
        {
            Shader.SetGlobalFloat(EnabledId, 0f);
        }
    }
}
