using UnityEngine;

namespace ChasseGalerie.Rendering
{
    internal struct PrecipitationState
    {
        public float Density;
        public float Radius;
        public float FallSpeed;
        public float Turbulence;
        public float Stretch;
        public float ViewDistance;
        public Vector3 Wind;
        public Color Color;
        public Color NightColor;

        public static PrecipitationState Lerp(in PrecipitationState from, in PrecipitationState to, float t)
        {
            return new PrecipitationState
            {
                Density = Mathf.Lerp(from.Density, to.Density, t),
                Radius = Mathf.Lerp(from.Radius, to.Radius, t),
                FallSpeed = Mathf.Lerp(from.FallSpeed, to.FallSpeed, t),
                Turbulence = Mathf.Lerp(from.Turbulence, to.Turbulence, t),
                Stretch = Mathf.Lerp(from.Stretch, to.Stretch, t),
                ViewDistance = Mathf.Lerp(from.ViewDistance, to.ViewDistance, t),
                Wind = Vector3.Lerp(from.Wind, to.Wind, t),
                Color = Color.Lerp(from.Color, to.Color, t),
                NightColor = Color.Lerp(from.NightColor, to.NightColor, t)
            };
        }
    }
}
