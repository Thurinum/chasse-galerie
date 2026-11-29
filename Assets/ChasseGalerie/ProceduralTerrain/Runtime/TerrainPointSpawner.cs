using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    [DefaultExecutionOrder(150)]
    public sealed class TerrainPointSpawner : MonoBehaviour
    {
        public ProceduralTerrainWorld world;
        public TerrainPointDefinition definition;
        public Vector3 offset = new Vector3(0f, 0f, 30f);
        public Vector3 scale = new Vector3(8f, 1200f, 8f);
        public float yaw;
        public bool spawnOnce = true;

        bool _spawned;

        void LateUpdate()
        {
            if (spawnOnce && _spawned)
                return;

            if (world == null)
                world = FindFirstObjectByType<ProceduralTerrainWorld>();
            if (world == null || definition == null)
                return;

            if (!world.SpawnPoint(transform.position + offset, definition, scale, yaw))
                return;

            _spawned = true;
        }
    }
}
