using UnityEngine;

namespace ChasseGalerie.Gameplay.Audio
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Chasse Galerie/Audio/Ambience Volume")]
    public sealed class AmbienceVolume : MonoBehaviour
    {
        [Header("Region")]
        [Tooltip("Box size in local space.")]
        [SerializeField] private Vector3 size = new Vector3(30f, 30f, 30f);

        [Tooltip("Distance over which the layer fades in at the box edge.")]
        [Min(0.01f)] [SerializeField] private float blendDistance = 4f;

        [Tooltip("Higher priority volumes win when several overlap.")]
        [SerializeField] private int priority;

        public int Priority => priority;

        public float EvaluateWeight(Vector3 worldPosition)
        {
            var local = transform.InverseTransformPoint(worldPosition);
            var half = size * 0.5f;
            var inside = Mathf.Min(
                half.x - Mathf.Abs(local.x),
                Mathf.Min(half.y - Mathf.Abs(local.y), half.z - Mathf.Abs(local.z)));

            return Mathf.Clamp01(inside / Mathf.Max(0.01f, blendDistance));
        }

        private void OnValidate()
        {
            size = Vector3.Max(size, new Vector3(0.1f, 0.1f, 0.1f));
            blendDistance = Mathf.Max(0.01f, blendDistance);
        }

        private void OnDrawGizmos()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.55f, 0.3f, 0.9f, 0.75f);
            Gizmos.DrawWireCube(Vector3.zero, size);

            var inner = Vector3.Max(size - Vector3.one * (blendDistance * 2f), Vector3.zero);
            Gizmos.color = new Color(1f, 1f, 1f, 0.18f);
            Gizmos.DrawWireCube(Vector3.zero, inner);
        }
    }
}
