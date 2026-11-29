using UnityEngine;

namespace ChasseGalerie
{
    [DefaultExecutionOrder(250)]
    public sealed class StationaryControls : MonoBehaviour
    {
        [SerializeField] FixedHeadPosition head;
        [SerializeField] Transform leftController;
        [SerializeField] Transform rightController;

        void LateUpdate()
        {
            if (head == null || !head.HasTrackedStart)
                return;

            var offset = head.BodyOffset;

            if (leftController != null)
                leftController.localPosition -= offset;

            if (rightController != null)
                rightController.localPosition -= offset;
        }
    }
}
