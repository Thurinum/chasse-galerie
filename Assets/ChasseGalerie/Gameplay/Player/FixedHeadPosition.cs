using UnityEngine;

namespace ChasseGalerie.Gameplay
{
    public sealed class FixedHeadPosition : MonoBehaviour
    {
        [SerializeField] private Vector3 localPosition = new(0f, 1.2f, 0f);

        public Vector3 LocalPosition
        {
            get => localPosition;
            set => localPosition = value;
        }

        private void LateUpdate()
        {
            transform.localPosition = localPosition;
        }
    }
}
