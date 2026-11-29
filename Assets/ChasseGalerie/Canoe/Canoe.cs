using UnityEngine;
using Zenject;

namespace ChasseGalerie
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class Canoe : MonoBehaviour, ICanoeMotion
    {
        private CanoeConfig _config;

        public Rigidbody Body { get; private set; }

        [Inject]
        private void Construct(CanoeConfig config)
        {
            _config = config;
        }

        private void Awake()
        {
            Body = GetComponent<Rigidbody>();
        }

        private void Start()
        {
            Body.inertiaTensor = _config.InertiaTensor;
            Body.inertiaTensorRotation = Quaternion.identity;
        }

        public Vector3 GetPointVelocity(Vector3 worldPoint)
        {
            return Body.GetPointVelocity(worldPoint);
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
