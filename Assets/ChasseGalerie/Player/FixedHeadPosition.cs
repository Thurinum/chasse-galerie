using System.Collections;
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

        IEnumerator Start()
        {
            yield return null;
            yield return null;

            _trackedStart = TrackedLocalPosition;
            HasTrackedStart = true;
        }

        void LateUpdate()
        {
            TrackedLocalPosition = transform.localPosition;

            if (HasTrackedStart)
                BodyOffset = TrackedLocalPosition - _trackedStart;

            transform.localPosition = localPosition;
        }
    }
}
