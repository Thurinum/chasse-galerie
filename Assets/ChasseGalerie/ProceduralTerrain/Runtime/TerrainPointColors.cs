using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    public static class TerrainPointColors
    {
        public static Color GetColor(TerrainPointType type)
        {
            switch (type)
            {
                case TerrainPointType.Tree:
                    return new Color(0.28f, 0.46f, 0.2f);
                case TerrainPointType.Rock:
                    return new Color(0.46f, 0.44f, 0.4f);
                case TerrainPointType.Obstacle:
                    return new Color(0.72f, 0.24f, 0.08f);
                default:
                    return new Color(0.68f, 0.58f, 0.46f);
            }
        }
    }
}
