using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    public sealed class TerrainDemoOrbitViewer : MonoBehaviour
    {
        public ProceduralTerrainWorld world;
        public Vector3 center = Vector3.zero;
        public float radius = 170f;
        public float height = 34f;
        public float angularSpeed = 4.5f;
        public float startAngleDegrees = 20f;

        float _angle;

        void Start()
        {
            _angle = startAngleDegrees * Mathf.Deg2Rad;
            if (world != null)
                world.SetViewer(transform);
        }

        void Update()
        {
            if (world == null)
            {
                world = FindFirstObjectByType<ProceduralTerrainWorld>();
                if (world == null)
                    return;

                world.SetViewer(transform);
            }

            _angle += angularSpeed * Mathf.Deg2Rad * Time.deltaTime;
            var x = center.x + Mathf.Cos(_angle) * radius;
            var z = center.z + Mathf.Sin(_angle) * radius;
            var y = world.SampleHeight(x, z) + height;
            transform.position = new Vector3(x, y, z);
            transform.LookAt(new Vector3(center.x, y - height * 0.5f, center.z), Vector3.up);
        }
    }
}
