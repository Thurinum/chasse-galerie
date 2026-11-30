using UnityEngine;

namespace ChasseGalerie.Terrain
{
    public abstract class TerrainHeightSourceAsset : ScriptableObject, ITerrainHeightSource
    {
        public abstract float MinHeight { get; }
        public abstract float MaxHeight { get; }
        public virtual bool HasData(float x, float z) { return true; }
        public abstract float SampleHeight(float x, float z);
    }
}
