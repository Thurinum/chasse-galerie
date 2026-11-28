using UnityEngine;
using Zenject;

namespace ChasseGalerie
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class Canoe : MonoBehaviour, ICanoeMotion
    {
        CanoeConfig _config;
        Rigidbody _body;

        public Rigidbody Body => _body;

        [Inject]
        void Construct(CanoeConfig config)
        {
            _config = config;
        }

        void Awake()
        {
            _body = GetComponent<Rigidbody>();
        }

        void Start()
        {
            _body.inertiaTensor = _config.InertiaTensor;
            _body.inertiaTensorRotation = Quaternion.identity;
        }

        public Vector3 GetPointVelocity(Vector3 worldPoint)
        {
            return _body.GetPointVelocity(worldPoint);
        }

        public void ApplyForce(Vector3 force, Vector3 worldPoint)
        {
            _body.AddForceAtPosition(force, worldPoint, ForceMode.Force);
        }

        public void ApplyTorque(Vector3 torque)
        {
            _body.AddTorque(torque, ForceMode.Force);
        }
    }
}
