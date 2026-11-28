using UnityEngine;

namespace ChasseGalerie
{
    public sealed class FixedHeadPosition : MonoBehaviour
    {
        [SerializeField] Vector3 localPosition = new(0f, 0.82f, 0.13f);

        public Vector3 LocalPosition
        {
            get => localPosition;
            set => localPosition = value;
        }

        void LateUpdate()
        {
            transform.localPosition = localPosition;
        }
    }
}
