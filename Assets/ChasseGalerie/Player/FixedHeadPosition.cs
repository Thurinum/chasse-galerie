using UnityEngine;

namespace ChasseGalerie
{
    public sealed class FixedHeadPosition : MonoBehaviour
    {
        [SerializeField] Vector3 localPosition = new(0f, 1.2f, 0f);

        public Vector3 LocalPosition
        {
            get => localPosition;
            set => localPosition = value;
        }

        public Vector3 TrackedLocalPosition { get; private set; }
        public Vector3 BodyOffset { get; private set; }
        public bool HasTrackedStart { get; private set; }

        Vector3 _trackedStart;

        public void RecenterTracking()
        {
            if (!HasTrackedStart)
                return;

            _trackedStart = TrackedLocalPosition;
            BodyOffset = Vector3.zero;
            transform.localPosition = localPosition;
        }

        void LateUpdate()
        {
            TrackedLocalPosition = transform.localPosition;

            if (!HasTrackedStart && TrackedLocalPosition.sqrMagnitude > 0.01f)
            {
                _trackedStart = TrackedLocalPosition;
                HasTrackedStart = true;
            }

            BodyOffset = HasTrackedStart ? TrackedLocalPosition - _trackedStart : Vector3.zero;

            transform.localPosition = localPosition + BodyOffset;
        }
    }
}
