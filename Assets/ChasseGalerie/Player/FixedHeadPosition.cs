using UnityEngine;

namespace ChasseGalerie
{
    public sealed class FixedHeadPosition : MonoBehaviour
    {
        [SerializeField] private Vector3 localPosition = new(0f, 1.2f, 0f);

        public Vector3 LocalPosition
        {
            get => localPosition;
            set => localPosition = value;
        }

        public Vector3 TrackedLocalPosition => transform.localPosition;
        public Vector3 BodyOffset => Vector3.zero;
        public bool HasTrackedStart => true;

        private void LateUpdate()
        {
            transform.localPosition = localPosition;
        }
    }
}
