using UnityEngine;

namespace ChasseGalerie
{
    public interface ICanoeMotion
    {
        Vector3 GetPointVelocity(Vector3 worldPoint);
        void ApplyForce(Vector3 force, Vector3 worldPoint);
    }
}
