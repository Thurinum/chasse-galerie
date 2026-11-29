using UnityEngine;

namespace ChasseGalerie
{
    [DefaultExecutionOrder(250)]
    public sealed class StationaryControls : MonoBehaviour
    {
        [SerializeField] Transform player;
        [SerializeField] FixedHeadPosition head;

        Vector3 _basePlayerPosition;

        void Start()
        {
            if (player != null)
                _basePlayerPosition = player.localPosition;
        }

        void LateUpdate()
        {
            if (player == null || head == null || !head.HasTrackedStart)
                return;

            player.localPosition = _basePlayerPosition - head.BodyOffset;
        }
    }
}
