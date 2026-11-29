using UnityEngine;

namespace ChasseGalerie
{
    public interface ICanoeMotion
    {
        Rigidbody Body { get; }
        void ApplyForce(Vector3 force, Vector3 worldPoint);
        void ApplyTorque(Vector3 torque);
    }
}
