using UnityEngine;

namespace ChasseGalerie
{
    public interface ICanoeMotion
    {
        Rigidbody Body { get; }
        Vector3 GetPointVelocity(Vector3 worldPoint);
        void ApplyForce(Vector3 force, Vector3 worldPoint);
        void ApplyTorque(Vector3 torque);
    }
}
