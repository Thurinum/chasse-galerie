using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    [DefaultExecutionOrder(200)]
    public sealed class TerrainStatsOverlay : MonoBehaviour
    {
        public ProceduralTerrainWorld world;
        public bool visible = true;

        GUIStyle _style;
        float _smoothedDeltaTime = 0.016f;

        void Update()
        {
            _smoothedDeltaTime = Mathf.Lerp(_smoothedDeltaTime, Time.unscaledDeltaTime, 0.08f);
            if (world == null)
                world = FindFirstObjectByType<ProceduralTerrainWorld>();
        }

        void OnGUI()
        {
            if (!visible || world == null)
                return;

            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 13,
                    normal = { textColor = Color.white }
                };
            }

            var fps = _smoothedDeltaTime > 0.0001f ? 1f / _smoothedDeltaTime : 0f;
            var text =
                $"Procedural Terrain\n" +
                $"FPS {fps:0}\n" +
                $"Tiles {world.ActiveTileCount} | visible {world.VisibleTileCount} | occluded {world.OccludedTileCount} | pending {world.PendingTileCount}\n" +
                $"Points {world.PointCount}\n" +
                $"Near instances {world.VisibleNearInstances} | impostors {world.VisibleImpostorInstances}\n" +
                $"Point batches {world.DrawBatches} | mesh builds {world.MeshBuildsInFlight}";

            var rect = new Rect(12f, 12f, 470f, 132f);
            GUI.color = new Color(0f, 0f, 0f, 0.58f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(22f, 18f, 450f, 120f), text, _style);
        }
    }
}
