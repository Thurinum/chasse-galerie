using UnityEngine;

namespace ChasseGalerie
{
    public sealed class PlayerCharacter : MonoBehaviour, IPlayerCharacter
    {
        private Camera _headCamera;

        public Transform Head => _headCamera.transform;

        private void Awake()
        {
            _headCamera = GetComponentInChildren<Camera>();
        }
    }
}
