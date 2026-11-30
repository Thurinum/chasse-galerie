using System;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    [Serializable]
    public struct TerrainPointLightAttachment
    {
        public Vector3 localPosition;
        public Vector3 localEulerAngles;
        public Color color;
        [Min(0f)] public float intensity;
        [Min(0f)] public float range;
        public LightType type;
        [Range(1f, 179f)] public float spotAngle;
        public bool castShadows;
    }
}
