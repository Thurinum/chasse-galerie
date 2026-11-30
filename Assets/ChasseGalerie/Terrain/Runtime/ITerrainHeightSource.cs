namespace ChasseGalerie.Terrain
{
    public interface ITerrainHeightSource
    {
        float MinHeight { get; }
        float MaxHeight { get; }
        float SampleHeight(float worldX, float worldZ);
    }
}
