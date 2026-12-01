using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ChasseGalerie.Rendering
{
    public static class CloudShadowCookie
    {
        private const int Resolution = 256;
        private const int BakeVersion = 2;

        private static readonly int CloudNoiseId = Shader.PropertyToID("_CloudNoise");
        private static readonly int CoverageId = Shader.PropertyToID("_Coverage");
        private static readonly int SoftnessId = Shader.PropertyToID("_Softness");
        private static readonly int StrengthId = Shader.PropertyToID("_ShadowStrength");

        private static Texture2D _cookie;
        private static int _cookieKey;
        private static Material _bakeMaterial;

        public static Texture2D Resolve(Texture noise, float coverage, float softness, float strength)
        {
            if (noise == null)
                return null;

            var key = noise.GetInstanceID() ^ BakeVersion;
            key = key * 397 ^ Mathf.RoundToInt(coverage * 1000f);
            key = key * 397 ^ Mathf.RoundToInt(softness * 1000f);
            key = key * 397 ^ Mathf.RoundToInt(strength * 1000f);

            if (_cookie != null && _cookieKey == key)
                return _cookie;

            if (!TryBake(noise, coverage, softness, strength, out var baked))
                return _cookie;

            if (_cookie != null)
            {
                if (Application.isPlaying)
                    Object.Destroy(_cookie);
                else
                    Object.DestroyImmediate(_cookie);
            }

            _cookie = baked;
            _cookieKey = key;
            return _cookie;
        }

        public static void Apply(Light light, Texture cookie, float worldSize, Vector3 driftWorld)
        {
            if (light == null || light.type != LightType.Directional)
                return;

            if (light.cookie != cookie)
                light.cookie = cookie;

            if (cookie == null)
                return;

            var data = light.GetUniversalAdditionalLightData();
            var size = new Vector2(Mathf.Max(1f, worldSize), Mathf.Max(1f, worldSize));

            if ((data.lightCookieSize - size).sqrMagnitude > 0.0001f)
                data.lightCookieSize = size;

            var local = light.transform.InverseTransformDirection(driftWorld);
            var offset = new Vector2(local.x, local.y);

            if ((data.lightCookieOffset - offset).sqrMagnitude > 0.0001f)
                data.lightCookieOffset = offset;
        }

        private static bool TryBake(Texture noise, float coverage, float softness, float strength,
            out Texture2D texture)
        {
            texture = null;

            if (_bakeMaterial == null)
            {
                var shader = Resources.Load<Shader>("CloudShadowCookie");

                if (shader == null || !shader.isSupported)
                    return false;

                _bakeMaterial = new Material(shader)
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
            }

            _bakeMaterial.SetTexture(CloudNoiseId, noise);
            _bakeMaterial.SetFloat(CoverageId, Mathf.Clamp01(coverage));
            _bakeMaterial.SetFloat(SoftnessId, Mathf.Max(0.001f, softness));
            _bakeMaterial.SetFloat(StrengthId, Mathf.Clamp01(strength));

            var target = RenderTexture.GetTemporary(Resolution, Resolution, 0, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Linear);
            target.wrapMode = TextureWrapMode.Repeat;

            try
            {
                Graphics.Blit(null, target, _bakeMaterial);

                texture = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, false, true)
                {
                    name = "Cloud Shadow Cookie",
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.DontSave | HideFlags.DontUnloadUnusedAsset
                };

                var previous = RenderTexture.active;
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0f, 0f, Resolution, Resolution), 0, 0, false);
                texture.Apply(false, false);
                RenderTexture.active = previous;
                return true;
            }
            finally
            {
                RenderTexture.ReleaseTemporary(target);
            }
        }
    }
}
