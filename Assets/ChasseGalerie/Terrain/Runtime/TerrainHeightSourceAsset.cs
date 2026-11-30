using UnityEngine;

namespace ChasseGalerie.Terrain
{
    public abstract class TerrainHeightSourceAsset : ScriptableObject, ITerrainHeightSource
    {
        public abstract float MinHeight { get; }
        public abstract float MaxHeight { get; }
        public abstract float SampleHeight(float worldX, float worldZ);
    }
}
