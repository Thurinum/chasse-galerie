using UnityEngine;

namespace ChasseGalerie.Rendering
{
    public static class CloudState
    {
        public static Color LitColor { get; private set; } = Color.white;
        public static Color ShadowColor { get; private set; } = Color.gray;
        public static float Coverage { get; private set; } = 0.7f;
        public static float Density { get; private set; } = 2.5f;
        public static float Opacity { get; private set; } = 1f;
        public static Vector3 LightDirection { get; private set; } = Vector3.up;
        public static Vector2 Drift { get; private set; }
        public static Vector2 SecondaryDrift { get; private set; }
        public static float RotationDegrees { get; private set; }

        public static void Set(Color litColor, Color shadowColor, float coverage, float density, float opacity,
            Vector3 lightDirection, Vector2 drift, Vector2 secondaryDrift, float rotationDegrees)
        {
            LitColor = litColor;
            ShadowColor = shadowColor;
            Coverage = Mathf.Clamp01(coverage);
            Density = Mathf.Max(0.01f, density);
            Opacity = Mathf.Clamp01(opacity);
            LightDirection = lightDirection;
            Drift = drift;
            SecondaryDrift = secondaryDrift;
            RotationDegrees = rotationDegrees;
        }
    }
}
