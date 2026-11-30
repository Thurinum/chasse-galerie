namespace ChasseGalerie.Terrain
{
    public interface ITerrainHeightSource
    {
        float MinHeight { get; }
        float MaxHeight { get; }
        bool HasData(float x, float z);
        float SampleHeight(float x, float z);
    }
}
