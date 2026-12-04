using UnityEngine;
using Zenject;

namespace ChasseGalerie
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class CanoeMotion : MonoBehaviour
    {
        [Inject] private CanoeAttitudeConfig _config;

        public Rigidbody Body { get; private set; }

        private void Awake()
        {
            Body = GetComponent<Rigidbody>();
        }

        private void Start()
        {
            Body.inertiaTensor = _config.InertiaTensor;
            Body.inertiaTensorRotation = Quaternion.identity;
        }

        public void ApplyForce(Vector3 force, Vector3 worldPoint)
        {
            Body.AddForceAtPosition(force, worldPoint, ForceMode.Force);
        }

        public void ApplyTorque(Vector3 torque)
        {
            Body.AddTorque(torque, ForceMode.Force);
        }
    }
}
