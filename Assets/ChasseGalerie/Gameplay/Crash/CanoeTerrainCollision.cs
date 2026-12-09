using ChasseGalerie.ProceduralTerrain;
using UnityEngine;

namespace ChasseGalerie.Gameplay
{
    [RequireComponent(typeof(TerrainCollisionProbe))]
    public sealed class CanoeTerrainCollision : MonoBehaviour, ITerrainContactHandler
    {
        [SerializeField] private TerrainCollisionProbe probe;
        [SerializeField] private Renderer hullRenderer;
        [SerializeField] private float armDelay = 1f;
        [SerializeField] private bool autoFitHull = true;
        [SerializeField, Min(1)] private int hullLengthSamples = 3;
        [SerializeField, Min(1)] private int hullWidthSamples = 2;
        [SerializeField, Range(0f, 0.25f)] private float hullInset = 0.06f;
        [SerializeField] private float hullLift = 0.05f;

        public event System.Action<Vector3, float> Impacted;

        private CanoeCrashSequence _crashSequence;
        private Rigidbody _body;
        private float _armedAt;
        private bool _triggered;

        private void Awake()
        {
            _crashSequence = GetComponent<CanoeCrashSequence>();
            _body = GetComponent<Rigidbody>();
            _armedAt = Time.time + Mathf.Max(0f, armDelay);

            if (probe == null)
                probe = GetComponent<TerrainCollisionProbe>();

            if (probe == null)
                return;

            if (probe.world == null)
                probe.SetWorld(FindFirstObjectByType<ProceduralTerrainWorld>());

            if (autoFitHull && hullRenderer != null)
                probe.SetLocalPoints(BuildHullPoints());

            probe.RefreshHandlers();
        }

        public void OnTerrainContact(in TerrainContact contact)
        {
            if (_triggered || Time.time < _armedAt)
                return;

            if (_crashSequence == null || _crashSequence.IsActive)
                return;

            _triggered = true;

            var speed = _body != null ? _body.linearVelocity.magnitude : 0f;
            Impacted?.Invoke(contact.WorldPosition, speed);
            _crashSequence.Begin();
        }

        private Vector3[] BuildHullPoints()
        {
            if (!TryGetHullBounds(out var min, out var max))
                return new[] { Vector3.zero };

            var insetX = (max.x - min.x) * hullInset;
            var insetZ = (max.z - min.z) * hullInset;
            var bottom = min.y + hullLift;

            var points = new Vector3[hullLengthSamples * hullWidthSamples];
            var index = 0;

            for (var z = 0; z < hullLengthSamples; z++)
            {
                var tz = hullLengthSamples == 1 ? 0.5f : z / (float)(hullLengthSamples - 1);
                var localZ = Mathf.Lerp(min.z + insetZ, max.z - insetZ, tz);

                for (var x = 0; x < hullWidthSamples; x++)
                {
                    var tx = hullWidthSamples == 1 ? 0.5f : x / (float)(hullWidthSamples - 1);
                    var localX = Mathf.Lerp(min.x + insetX, max.x - insetX, tx);
                    points[index++] = new Vector3(localX, bottom, localZ);
                }
            }

            return points;
        }

        private bool TryGetHullBounds(out Vector3 min, out Vector3 max)
        {
            min = Vector3.zero;
            max = Vector3.zero;

            if (hullRenderer == null)
                return false;

            var source = hullRenderer.transform;
            var bounds = hullRenderer.localBounds;
            min = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            max = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);

            for (var i = 0; i < 8; i++)
            {
                var corner = new Vector3(
                    (i & 1) == 0 ? bounds.min.x : bounds.max.x,
                    (i & 2) == 0 ? bounds.min.y : bounds.max.y,
                    (i & 4) == 0 ? bounds.min.z : bounds.max.z);
                var localCorner = transform.InverseTransformPoint(source.TransformPoint(corner));
                min = Vector3.Min(min, localCorner);
                max = Vector3.Max(max, localCorner);
            }

            return true;
        }
    }
}
